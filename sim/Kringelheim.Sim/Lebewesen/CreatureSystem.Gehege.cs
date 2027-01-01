using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Gehege und Nutztiere (ADR 0026): Kennt ein Förmling ein Gehege mit Platz und sieht er ein Tier, das sich halten lässt,
/// fängt er es und führt es hinein. Tiere im Gehege leben vom Trog und vom Gras darin; wer das Gehege kennt, füllt nach.
/// Ein Wildtier kommt nicht durch den Zaun, ein Förmling quetscht sich hindurch.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>Chance, ein waches Tier beim Zugreifen zu erwischen; Schlafende und Ahnungslose leichter (wie bei der Jagd).</summary>
    public float CatchSkill { get; set; } = 0.45f;
    /// <summary>So lange (Tage) verschnauft er, wenn es ihm entwischt.</summary>
    public float CatchRecovery { get; set; } = 0.02f;
    /// <summary>So weit (Felder) um das Gehege sucht er nach Tieren.</summary>
    public int CatchRange { get; set; } = 14;
    /// <summary>So viele Tage reicht ein voller Trog.</summary>
    public float TroughDays { get; set; } = 2f;
    /// <summary>Unter so vielen Tagen Vorrat füllt jemand den Trog auf.</summary>
    public float TendBelow { get; set; } = 1f;
    /// <summary>So lange (Tage) dauert das Versorgen: Wasser und Grünzeug holen.</summary>
    public float TendWork { get; set; } = 0.03f;

    private static bool CanKeep(Creature c) => c.Species.Livestock && c.Alive && c.Pen == null && c.LedBy == null;

    // ---------- Was er darüber weiß ----------

    private void PerceivePens(World world, Foermling f, ref Perception p)
    {
        p.CatchPen = p.TendSpot = -1;
        if (p.Livestock is { } seen) (f.LivestockField, f.LivestockTick) = (seen.Field, world.Tick);
        var t = world.Terrain;
        var here = t.CoordOf(f.Field);
        // zuletzt gesehenes Tier ist nicht mehr dort: vergessen
        if (p.Livestock == null && f.LivestockField >= 0 && here.DistanceTo(t.CoordOf(f.LivestockField)) <= 1) f.LivestockField = -1;
        float room = f.Leading is { } led ? Spot.RoomFor(led.Species) : p.Livestock is { } wild ? Spot.RoomFor(wild.Species) : Spot.MinRoom;
        int pen = int.MaxValue, tend = int.MaxValue;
        foreach (var k in f.Spots)
        {
            if (k.Kind != SpotKind.Pen || !k.Usable) continue;
            int d = here.DistanceTo(t.CoordOf(k.Field)) - (int)MathF.Round(LikedDetour * k.Fun);
            if (d < pen && k.Free >= room && (f.Leading != null || !Busy(world, f, ActionKind.Catch, k.SpotId))) (pen, p.CatchPen) = (d, k.SpotId);
            if (d < tend && k.Animals > 0 && k.TroughAt(world) < TendBelow && !Busy(world, f, ActionKind.Tend, k.SpotId)) (tend, p.TendSpot, p.TendNeed) = (d, k.SpotId, 1f - k.TroughAt(world) / TendBelow);
        }
    }

    // ---------- Fangen und führen ----------

    private void Catch(World world, Foermling f, float dt)
    {
        if (f.Leading is { } led) { LeadHome(world, f, led); return; }
        if (f.UseSpot < 0 || f.Spots.Find(k => k.SpotId == f.UseSpot) is not { } pen) { f.DecisionCooldown = 0; return; }
        if (f.Carried != null) { Deliver(world, f); return; } // erst die Hände frei
        var t = world.Terrain;
        if (f.TargetCreature is { } prey)
        {
            if (!CanKeep(prey) || !PerceivesCreature(world, f, prey, world.TimeOfDay)) { f.TargetCreature = null; f.DecisionCooldown = 0; return; }
            if (prey.Field != f.Field) { if (f.StepCooldown <= 0) Step(world, f, prey.Field, RunsAt(world, f, prey)); return; }
            float chance = Math.Min(MaxHuntChance, CatchSkill * Awareness(world, prey) switch
            {
                PreyAwareness.Asleep => SurpriseAsleep, PreyAwareness.Unaware => SurpriseUnaware, PreyAwareness.Fleeing => SurpriseFleeing, _ => 1f,
            });
            bool got = _rng.NextDouble() < chance;
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} greift nach {Who(prey)} (Chance {EventLog.Num(chance)}): {(got ? "gefangen" : "entwischt")}");
            if (got)
            {
                f.Leading = prey;
                prey.LedBy = f;
                prey.Action = ActionKind.Wander;
                prey.TargetCreature = null;
                Enjoy(world, f, FunKind.Caught, 0.15f);
            }
            else
            {
                f.HuntCooldown = CatchRecovery;
                f.Tiredness = Math.Min(1f, f.Tiredness + 0.02f);
                prey.DecisionCooldown = 0;
                StepAway(world, prey, f.Field);
            }
            f.DecisionCooldown = 0;
            return;
        }
        // keins in Sicht: dorthin, wo er zuletzt eins gesehen hat, sonst rund ums Gehege suchen
        if (f.LivestockField >= 0) f.TargetField = f.LivestockField;
        else if (f.SearchField < 0 || f.Field == f.SearchField || f.PathGoal < 0 && f.StepCooldown <= 0)
        {
            var home = t.CoordOf(pen.Field);
            var (col, row) = (home + Welt.HexCoord.SpiralOffsets(CatchRange)[_rng.Range(0, Welt.HexCoord.SpiralOffsets(CatchRange).Length)].Offset).ToOffset();
            f.SearchField = t.InBounds(col, row) && t.Layers[row * t.Width + col] > Welt.TerrainGrid.WaterLayer ? row * t.Width + col : -1;
        }
        if (f.LivestockField < 0) f.TargetField = f.SearchField;
        if (f.TargetField >= 0) Step(world, f, f.TargetField, false);
    }

    private void LeadHome(World world, Foermling f, Creature led)
    {
        if (ReachSpot(world, f) is not { } pen) return;
        if (pen.Room >= Spot.RoomFor(led.Species))
        {
            Pen(world, led, pen);
            string text = $"{f.Name} hat {Named(led)} ins Gehege gebracht.";
            world.Village.Record(world.Tick, text);
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{text} ({Who(led)}, Gehege {pen.Id}, {pen.Herd.Count} Tiere)");
            Enjoy(world, f, FunKind.Penned, 0.3f, pen.Id, 1f);
        }
        else LetGo(world, f, "das Gehege ist voll");
        See(world, f, pen, Fires);
        f.DecisionCooldown = 0;
    }

    private static string Named(Creature c) => c.Species.Id == "ente" ? "eine Ente" : c.Species.Id == "wildschwein" ? "ein Wildschwein" : c.Species.Id == "feldhase" ? "einen Hasen" : $"ein Tier ({c.Species.Name})";

    private static void LetGo(World world, Foermling f, string why)
    {
        if (f.Leading is not { } led) return;
        f.Leading = null;
        led.LedBy = null;
        led.DecisionCooldown = 0;
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(led)} läuft {Who(f)} davon: {why}");
    }

    internal static void Pen(World world, Creature c, Spot pen)
    {
        if (c.LedBy is { } by) by.Leading = null;
        c.LedBy = null;
        c.Pen = pen;
        pen.HerdList.Add(c);
        c.Field = c.PreviousField = pen.Field;
        c.MoveProgress = 1f;
        c.StepCooldown = 0;
        c.TargetCreature = null;
        c.TargetField = -1;
        c.Action = ActionKind.Wander;
    }

    /// <summary>Wird ein Zaun um Tiere herum geschlossen, sind sie darin.</summary>
    internal static void PenInside(World world, Spot pen)
    {
        foreach (var c in world.Creatures.All)
        {
            if (!CanKeep(c) || !pen.Encloses(c.Field) || pen.Room < Spot.RoomFor(c.Species)) continue;
            Pen(world, c, pen);
            world.Village.Record(world.Tick, $"Im neuen Gehege steht {Named(c).Replace("einen Hasen", "ein Hase")}.");
        }
    }

    // ---------- Versorgen ----------

    private void Tend(World world, Foermling f, float dt)
    {
        if (f.Carried != null) { Deliver(world, f); return; }
        if (f.UseSpot < 0) { f.DecisionCooldown = 0; return; }
        if (ReachSpot(world, f) is not { } pen) { f.WorkProgress = 0f; return; }
        f.WorkProgress += dt * JoySpeed(f);
        if (f.WorkProgress < TendWork) return;
        f.WorkProgress = 0f;
        pen.Trough = TroughDays;
        See(world, f, pen, Fires);
        Enjoy(world, f, FunKind.Tended, 0.2f, pen.Id, 1f);
        f.DecisionCooldown = 0;
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} versorgt {pen.Herd.Count} Tiere im Gehege {pen.Id}");
    }

    // ---------- Die Tiere ----------

    /// <summary>Ein geführtes Tier trottet hinterher; ein Tier im Gehege frisst, trinkt, döst und bleibt drin.</summary>
    /// <returns>true, wenn das Tier hier erledigt ist und nicht selbst entscheidet.</returns>
    private bool ActKept(World world, Creature c, float dt)
    {
        if (c.LedBy is { } leader)
        {
            if (!leader.Alive || leader.Leading != c) { c.LedBy = null; return false; }
            if (c.Field != leader.Field && c.StepCooldown <= 0)
            {
                MoveTo(c, leader.Field, false);
                c.StepCooldown = c.LastStepTicks = Math.Max(1, leader.LastStepTicks);
            }
            AdvanceStep(c);
            return true;
        }
        if (c.Pen is not { } pen) return false;
        c.Ran = false;
        if (pen.Trough > 0f)
        {
            pen.Trough = MathF.Max(0f, pen.Trough - dt / Math.Max(1, pen.Herd.Count));
            c.Thirst = MathF.Max(0f, c.Thirst - 5f * dt);
            c.Hunger = MathF.Max(0f, c.Hunger - 5f * dt);
        }
        else if (c.Hunger > ForageStart && FoodOn(world, c.Species, c.Field) > MinFoodFor(c))
        {
            var grazeMark = CreatureProbe.Begin();
            Graze(world, c, dt);
            CreatureProbe.End(CreaturePart.Graze, grazeMark);
            CreatureProbe.Count(CreatureCounter.GrazeCalls);
        }
        if (CanDrinkAt(world, c.Field)) c.Thirst = MathF.Max(0f, c.Thirst - 5f * dt);
        bool tired = c.Action == ActionKind.Sleep ? c.Tiredness > 0.05f : c.Tiredness > 0.5f && c.Species.Wakefulness(world.TimeOfDay) < 0.5f || c.Tiredness > 0.9f;
        c.Action = tired ? ActionKind.Sleep : c.Hunger > ForageStart ? ActionKind.Eat : ActionKind.Wander;
        if (tired) c.Tiredness = MathF.Max(0f, c.Tiredness - 3f * dt);
        // Nachwuchs, solange Platz ist
        if (BreedingEnabled && c.Female && c.IsAdult && !c.IsPregnant && c.FatherlessCooldown <= 0f && c.Hunger < 0.6f && c.Thirst < 0.6f
            && Array.IndexOf(c.Species.BreedingSeasons, world.Date.Season) >= 0 && pen.Room >= Spot.RoomFor(c.Species)
            && pen.HerdList.Exists(m => m.Alive && !m.Female && m.IsAdult && m.Species.Id == c.Species.Id)) c.PregnantDays = 0f;
        return true;
    }
}
