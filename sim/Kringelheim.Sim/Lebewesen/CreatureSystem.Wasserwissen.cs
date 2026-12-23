using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Durst der Förmlinge (Adrian, 23.12.2026: „haben oft großen Durst“). Trocknen im Sommer alle Trinkstellen aus, die einer
/// kennt, irrte er allein umher und verdurstete, während die anderen am Lager genug hatten. Jetzt fragt er Förmlinge in
/// Rufweite und geht zum Lager zurück, wenn er selbst nichts mehr weiß. Was er hört, ist die Erinnerung des anderen und
/// darf veraltet sein (ADR 0020).
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>Ab diesem Durst fragt ein Förmling, der keine Trinkstelle kennt, die anderen.</summary>
    public float AskWaterThirst { get; set; } = 0.3f;
    /// <summary>So viele Tage glaubt ein Förmling niemandem mehr, dass eine selbst trocken gesehene Stelle Wasser hat.</summary>
    public float DryPlaceDays { get; set; } = 5f;
    /// <summary>So nah am Lager gilt die Frage dort als gestellt; danach sucht er wieder selbst.</summary>
    public int AskAtHomeRange { get; set; } = 2;

    /// <summary>Der nächste Förmling in Hörweite, der eine Trinkstelle kennt, erzählt davon.</summary>
    private void AskForWater(World world, Foermling f)
    {
        if (f.KnownWater >= 0 || f.Thirst < AskWaterThirst) return;
        var t = world.Terrain;
        var here = t.CoordOf(f.Field);
        Foermling? teller = null;
        int nearest = (int)f.Senses.HearingRange + 1;
        foreach (var o in world.Village.Members)
        {
            if (o == f || !o.Alive || o.Action == ActionKind.Sleep || o.KnownWater < 0 || SawDry(world, f, o.KnownWater)) continue;
            int dist = t.CoordOf(o.Field).DistanceTo(here);
            if (dist < nearest) { nearest = dist; teller = o; }
        }
        if (teller == null) return;
        Remember(world, f, PlaceKind.Water, teller.KnownWater, 1f, 1f);
        f.KnownWater = teller.KnownWater;
        if (world.Log.On(LogTopic.Dorf))
            world.Log.Write(world, LogTopic.Dorf, $"{f.Name} erfährt von {teller.Name} eine Trinkstelle (Feld {teller.KnownWater})");
    }

    private bool SawDry(World world, Foermling f, int field) =>
        f.DryWater.TryGetValue(field, out long seen) && world.Tick - seen < DryPlaceDays * world.Calendar.TicksPerDay;

    /// <summary>
    /// Kein Wasser bekannt: erst zum Lager, dort sind am ehesten die anderen. Wahr, solange er dorthin unterwegs ist.
    /// Höchstens einmal am Tag, sonst pendelte er zwischen Lager und Suche.
    /// </summary>
    private bool GoHomeToAsk(World world, Foermling f)
    {
        if (f.IsPlayer && f.MoveOrder >= 0) return false;
        if (f.AskedAtHome >= 0 && world.Tick - f.AskedAtHome < world.Calendar.TicksPerDay) return false;
        var t = world.Terrain;
        int storage = world.Village.NearestStorage(t, f.Field);
        if (storage < 0) return false;
        if (t.CoordOf(f.Field).DistanceTo(t.CoordOf(storage)) <= AskAtHomeRange) { f.AskedAtHome = world.Tick; return false; }
        f.Heading = -1;
        Step(world, f, storage, false);
        return true;
    }
}
