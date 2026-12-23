using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>Aufmerksamkeit der Beute beim Zugriff (Überraschung, ADR 0022).</summary>
public enum PreyAwareness { Asleep, Unaware, Aware, Fleeing }

/// <summary>
/// Jagd: Zugriff, Erfolgschance nach Geschick und Deckung, Beute als Kadaver.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>Beutetiere vermehren sich nach: ein gesehenes Beutetier zählt so oft als Nahrung.</summary>
    public float PreyRenewal { get; set; } = 3f;

    /// <summary>Tage, die ein Jäger nach einem misslungenen Zugriff braucht, wenn seine Art keinen eigenen Wert hat.</summary>
    public float HuntRecovery { get; set; } = 0.15f;

    /// <summary>So stark senkt volle Deckung (dichtes Gehölz) die Erfolgschance eines Zugriffs.</summary>
    public float CoverHide { get; set; } = 0.6f;

    /// <summary>So stark senkt eine volle Schneedecke die Erfolgschance gegen Tiere, die unter dem Schnee leben.</summary>
    public float SnowHide { get; set; } = 0.8f;
    /// <summary>Schneedeckung gegen Jäger, die Beute unter dem Schnee hören (Gehör ab <see cref="HearUnderSnowFrom"/>).</summary>
    public float SnowHideHeard { get; set; } = 0.3f;
    /// <summary>Ab diesem Gehör ortet ein Jäger Beute unter dem Schnee (Waldkauz, Fuchs beim Mäuseln; ADR 0022).</summary>
    public float HearUnderSnowFrom { get; set; } = 9f;

    /// <summary>Überraschung (ADR 0022): Faktor auf die Erfolgschance, wenn die Beute schläft.</summary>
    public float SurpriseAsleep { get; set; } = 1.8f;
    /// <summary>… wenn sie wach ist, aber keine Gefahr wahrgenommen hat.</summary>
    public float SurpriseUnaware { get; set; } = 1.5f;
    /// <summary>… wenn sie schon flieht.</summary>
    public float SurpriseFleeing { get; set; } = 0.6f;
    /// <summary>Höchste Erfolgschance eines Zugriffs.</summary>
    public float MaxHuntChance { get; set; } = 0.95f;

    /// <summary>
    /// Erfolgschance eines Zugriffs: Geschick des Jägers, gemindert durch Gehölz als Deckung und, bei Tieren,
    /// die unter dem Schnee leben, durch die Schneedecke; dazu die Überraschung (<see cref="Awareness"/>).
    /// Der Zugriff ist Physik, keine Entscheidung: Er darf den Zustand der Beute lesen.
    /// </summary>
    public float HuntChance(World world, Creature hunter, Creature prey)
    {
        float chance = hunter.Species.HuntSkill * (1f - CoverHide * Cover(world, prey.Field));
        if (prey.Species.UnderSnow)
            chance *= 1f - (hunter.Species.Hearing >= HearUnderSnowFrom ? SnowHideHeard : SnowHide) * world.Ecology.Snow[prey.Field];
        chance *= Awareness(world, prey) switch
        {
            PreyAwareness.Asleep => SurpriseAsleep,
            PreyAwareness.Unaware => SurpriseUnaware,
            PreyAwareness.Fleeing => SurpriseFleeing,
            _ => 1f,
        };
        return Math.Min(MaxHuntChance, chance);
    }

    /// <summary>
    /// Wie aufmerksam ist die Beute? Schläft, flieht, oder hat eine Gefahr frisch wahrgenommen (gesehen, gehört oder
    /// gerochen, Kurzzeitgedächtnis); sonst ahnungslos.
    /// </summary>
    public PreyAwareness Awareness(World world, Creature prey)
    {
        if (prey.Action == ActionKind.Sleep) return PreyAwareness.Asleep;
        if (prey.Action == ActionKind.Flee) return PreyAwareness.Fleeing;
        long span = (long)(ShortMemoryHours / 24f * world.Calendar.TicksPerDay);
        return prey.LastThreat.Valid && world.Tick - prey.LastThreat.Tick <= span ? PreyAwareness.Aware : PreyAwareness.Unaware;
    }

    /// <summary>Deckung eines Feldes 0..1: Dichte der Gehölze (Bäume, Sträucher).</summary>
    public static float Cover(World world, int field)
    {
        float sum = 0;
        foreach (var pop in world.Ecology.Plants)
            if (pop.Species.Stratum == Oekosystem.Stratum.Canopy) sum += pop.Density[field];
        return Math.Min(1f, sum);
    }

    /// <summary>Pirsch und Ansitz rennen erst ab dieser Entfernung zur Beute, sonst gehen sie (leiser).</summary>
    public int StalkRunFrom { get; set; } = 2;
    /// <summary>Hetzjäger rennen schon ab dieser Entfernung.</summary>
    public int ChaseRunFrom { get; set; } = 4;

    /// <summary>
    /// Anschleichen (ADR 0022): Der Jäger rennt erst, wenn er nah genug ist oder die Beute davonrennt (das sieht oder
    /// hört er: sie bewegt sich schnell). Gehen ist halb so laut wie Rennen.
    /// </summary>
    private bool RunsAt(World world, Creature c, Creature prey)
    {
        if (prey.Ran) return true;
        var t = world.Terrain;
        int dist = t.CoordOf(c.Field).DistanceTo(t.CoordOf(prey.Field));
        return dist <= (c.Species.HuntStyle == HuntStyle.Chase ? ChaseRunFrom : StalkRunFrom);
    }

    /// <summary>Jagen: Zugriff auf dem Feld der Beute, sonst hinterher; ohne Beute zur vermuteten Stelle oder umherstreifen.</summary>
    internal void ActHunt(World world, Creature c)
    {
        if (c.TargetCreature is { } gone && (gone.Pen != null || gone.LedBy != null)) { c.TargetCreature = null; c.DecisionCooldown = 0; return; }
        if (c.TargetCreature is { } prey)
        {
            if (prey.Field == c.Field)
            {
                // Die Beute steht auf demselben Feld: Zugriff (Physik). Ein totes Ziel ist nicht mehr da.
                if (PerceivesCreature(world, c, prey, world.TimeOfDay))
                {
                    // Ein Zugriff pro Anlauf; Gehölz gibt der Beute Deckung. Misslingt er,
                    // entkommt die Beute und der Jäger muss sich erst erholen.
                    float chance = HuntChance(world, c, prey);
                    bool caught = _rng.NextDouble() < chance;
                    if (world.Log.On(LogTopic.Tiere))
                        world.Log.Write(world, LogTopic.Tiere, $"{c.Species.Name} #{c.Id} greift {prey.Species.Name} #{prey.Id} an " +
                            $"({Awareness(world, prey)}, Chance {EventLog.Num(chance)}): {(caught ? "gefangen" : "entkommen")}");
                    Hunters?.Strike(c, chance, caught);
                    HuntWatch?.Strike(world, c, prey, chance, caught);
                    if (caught)
                    {
                        Kill(world, prey, DeathCause.Eaten, c);
                        RememberCatch(world, c, c.Field);
                        RememberKill(world, prey);
                        // Die Beute bleibt als Kadaver liegen; der Jäger frisst gleich daran (eine Beute reicht für gleich viele Lebenstage)
                        float food = prey.Species.PreyNutrition / world.Calendar.LifeScale;
                        world.Creatures.Carcasses.Add(c.Field, food);
                        Hunters?.Caught(c, food);
                        c.Thirst = Math.Max(0f, c.Thirst - 0.3f);
                    }
                    else
                    {
                        c.HuntCooldown = c.Species.HuntRecovery ?? HuntRecovery;
                        c.Tiredness = Math.Min(1f, c.Tiredness + 0.1f);
                        prey.DecisionCooldown = 0;
                        Remember(world, prey, PlaceKind.Danger, prey.Field, 1f, 1f); // knapp entkommen
                    }
                    c.DecisionCooldown = 0;
                    return;
                }
                LostTarget(world, c, asPrey: true);
            }
            else
            {
                if (c.StepCooldown > 0) return;
                // Regel 1 (ADR 0024): vor jedem Schritt prüfen, ob die Beute noch wahrgenommen wird; sonst zur vermuteten Stelle
                if (PerceivesCreature(world, c, prey, world.TimeOfDay))
                {
                    Step(world, c, prey.Field, RunsAt(world, c, prey));
                    return;
                }
                LostTarget(world, c, asPrey: true);
            }
        }
        if (c.TargetField >= 0 && c.TargetField != c.Field) Step(world, c, c.TargetField, c.Chasing);
        else Wander(world, c);
    }
}
