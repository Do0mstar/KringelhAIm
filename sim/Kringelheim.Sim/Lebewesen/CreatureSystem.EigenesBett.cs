using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Der eigene Schlafplatz (ADR 0028): Wer in einem freien Bett gut geschlafen hat, nimmt es sich, kommt jeden Abend dorthin
/// zurück und macht es nach jeder guten Nacht ein Stück persönlicher. Ein schlechtes gibt er wieder auf.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>So weit (Felder) geht er für sein eigenes Bett; für ein fremdes nur <see cref="BedRange"/>.</summary>
    public int OwnBedRange { get; set; } = 40;
    /// <summary>So lange (Tage) schmückt er an einem Stück.</summary>
    public float AdornDays { get; set; } = 1f / 48f;
    /// <summary>Unter dieser Erinnerung (-1..1) will er sein Bett nicht mehr.</summary>
    public const float GiveUpBed = -0.3f;
    /// <summary>So viel erholsamer ist das eigene Bett, und noch einmal so viel je Schmuckstück.</summary>
    public const float OwnBedRest = 0.04f;

    /// <summary>Womit er sein Bett schmückt und in welcher Reihenfolge: erst das Kissen, dann, was zu seinen Merkmalen passt.</summary>
    public static IReadOnlyList<Decor> TasteOf(Foermling f)
    {
        var likes = new[] { (Decor.Flowers, f.Sociability), (Decor.Pennant, f.Courage), (Decor.Pebbles, f.Diligence) };
        return likes.OrderByDescending(l => l.Item2).ThenBy(l => l.Item1).Select(l => l.Item1).Prepend(Decor.Pillow).ToList();
    }

    /// <summary>Nach dem Schlafen: nehmen, behalten oder aufgeben.</summary>
    private static void JudgeBed(World world, Foermling f, Spot bed, float comfort)
    {
        if (f.OwnBed == bed.Id)
        {
            if (comfort >= 0f) { f.GoodNights++; return; }
            if (f.Spots.Find(k => k.SpotId == bed.Id) is not { Fun: < GiveUpBed }) return;
            bed.Owner = -1;
            bed.DecorList.Clear();
            f.OwnBed = -1;
            world.Village.Record(world.Tick, $"{f.Name} zieht aus dem Bett aus, dort schläft es sich zu schlecht.");
            return;
        }
        if (f.IsPlayer) return; // die Spielfigur schmückt nicht von selbst und nähme sonst nur anderen das Bett weg
        if (comfort < 0f || f.OwnBed >= 0 || bed.OwnerIn(world) != null) return;
        bed.Owner = f.Id;
        bed.DecorList.Clear();
        f.OwnBed = bed.Id;
        f.GoodNights = 1;
        Enjoy(world, f, FunKind.OwnBed, 0.2f); // wie es sich schläft, hat er sich schon gemerkt
        See(world, f, bed, null);
        world.Village.Record(world.Tick, $"{f.Name} hat jetzt ein eigenes Bett.");
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} nimmt sich Bett {bed.Id} auf Feld {bed.Field}");
    }

    /// <summary>Er vergisst einen Platz, den es nicht mehr gibt; war es sein Bett, ist das traurig.</summary>
    private static void Forget(World world, Foermling f, int spot)
    {
        f.Spots.RemoveAll(k => k.SpotId == spot);
        if (f.OwnBed != spot) return;
        f.OwnBed = -1;
        Enjoy(world, f, FunKind.LostBed, -0.2f);
        world.Village.Record(world.Tick, $"{f.Name} findet das eigene Bett nicht mehr.");
    }

    /// <summary>Schmückt sein Bett: ein Stück je guter Nacht.</summary>
    private void Adorn(World world, Foermling f, float dt)
    {
        if (f.UseSpot < 0) { f.DecisionCooldown = 0; return; }
        if (f.Carried != null) { Deliver(world, f); return; }
        if (ReachSpot(world, f) is not { } bed) return;
        var next = TasteOf(f).Where(d => !bed.DecorList.Contains(d)).Take(1).ToList();
        if (bed.Owner != f.Id || next.Count == 0) { See(world, f, bed, null); f.DecisionCooldown = 0; return; }
        f.WorkProgress += dt;
        if (f.WorkProgress < AdornDays) return;
        f.WorkProgress = 0f;
        bed.DecorList.Add(next[0]);
        See(world, f, bed, null);
        Enjoy(world, f, FunKind.Cozy, 0.2f);
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} schmückt Bett {bed.Id}: {next[0]}");
        f.DecisionCooldown = 0;
    }
}
