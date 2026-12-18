using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Jagd: Zugriff, Erfolgschance nach Geschick und Deckung, Beute als Kadaver.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>Beutetiere vermehren sich nach: ein gesehenes Beutetier zählt so oft als Nahrung.</summary>
    public float PreyRenewal { get; set; } = 3f;

    /// <summary>Tage, die ein Jäger nach einem misslungenen Zugriff braucht, bevor er es wieder versucht.</summary>
    public float HuntRecovery { get; set; } = 0.15f;

    /// <summary>So stark senkt volle Deckung (dichtes Gehölz) die Erfolgschance eines Zugriffs.</summary>
    public float CoverHide { get; set; } = 0.6f;

    /// <summary>So stark senkt eine volle Schneedecke die Erfolgschance gegen Tiere, die unter dem Schnee leben.</summary>
    public float SnowHide { get; set; } = 0.8f;

    /// <summary>
    /// Erfolgschance eines Zugriffs: Geschick des Jägers, gemindert durch Gehölz als Deckung und, bei Tieren,
    /// die unter dem Schnee leben, durch die Schneedecke.
    /// </summary>
    public float HuntChance(World world, Creature hunter, Creature prey)
    {
        float chance = hunter.Species.HuntSkill * (1f - CoverHide * Cover(world, prey.Field));
        if (prey.Species.UnderSnow) chance *= 1f - SnowHide * world.Ecology.Snow[prey.Field];
        return chance;
    }

    /// <summary>Deckung eines Feldes 0..1: Dichte der Gehölze (Bäume, Sträucher).</summary>
    public static float Cover(World world, int field)
    {
        float sum = 0;
        foreach (var pop in world.Ecology.Plants)
            if (pop.Species.Stratum == Oekosystem.Stratum.Canopy) sum += pop.Density[field];
        return Math.Min(1f, sum);
    }

    /// <summary>Jagen: Zugriff auf dem Feld der Beute, sonst hinterher; ohne Beute zur vermuteten Stelle oder umherstreifen.</summary>
    private void ActHunt(World world, Creature c)
    {
        if (c.TargetCreature is { Alive: true } prey)
        {
            if (prey.Field == c.Field)
            {
                // Ein Zugriff pro Anlauf; Gehölz gibt der Beute Deckung. Misslingt er,
                // entkommt die Beute und der Jäger muss sich erst erholen.
                float chance = HuntChance(world, c, prey);
                bool caught = _rng.NextDouble() < chance;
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
                    c.HuntCooldown = HuntRecovery;
                    c.Tiredness = Math.Min(1f, c.Tiredness + 0.1f);
                    prey.DecisionCooldown = 0;
                    Remember(world, prey, PlaceKind.Danger, prey.Field, 1f, 1f); // knapp entkommen
                }
                c.DecisionCooldown = 0;
            }
            else Step(world, c, prey.Field, true);
        }
        else if (c.TargetField >= 0 && c.TargetField != c.Field) Step(world, c, c.TargetField, c.Chasing);
        else Wander(world, c);
    }
}
