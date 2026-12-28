using System.Text.Json;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Bauen;

/// <summary>Pflichtform Ring: mindestens so viele Blöcke aus dem Material auf dem Boden, rund um eine freie Mitte.</summary>
public sealed record RingRule(string Material, int MinBlocks = 5);

/// <summary>Pflichtform innerhalb des Rings, etwa Brennholz in der Feuerstelle.</summary>
public sealed record InsideRule(string Material, string Name);

/// <summary>Eine Bauregel mit Ergebnis, für die Regelliste im Baumodus (Haken oder Kreuz).</summary>
public readonly record struct RuleResult(string Text, bool Ok);

/// <summary>
/// Ein Gebäudetyp (ADR 0023) als Daten: Größe des Bauraums, Mindest- und Höchstvolumen und Pflichtformen. Ein Bauraum
/// gilt erst als Gebäude dieses Typs, wenn alle Regeln erfüllt und alle Blöcke gebaut sind.
/// </summary>
public sealed record BuildingType(string Id, string Name, int Fields = 1, float MinVolume = 0f, float MaxVolume = 1000f,
    RingRule? Ring = null, InsideRule? Inside = null)
{
    /// <summary>Kleinster Abstand der Ringblöcke von der Mitte in Zellen: sonst ist die Mitte nicht frei.</summary>
    public const float MinRingRadius = 0.75f;
    /// <summary>Größte Lücke im Ring (Grad).</summary>
    public const float MaxRingGap = 135f;

    /// <summary>Prüft alle Regeln am Bauraum, in der Reihenfolge der Regelliste.</summary>
    public List<RuleResult> Check(FormPlot plot)
    {
        var results = new List<RuleResult>();
        var ring = FindRing(plot);
        if (Ring != null)
        {
            var mat = MaterialCatalog.Get(Ring.Material);
            string name = mat?.Name ?? Ring.Material;
            results.Add(new RuleResult($"Ring aus mindestens {Ring.MinBlocks} Blöcken {name} um eine freie Mitte ({ring.Count} da)", ring.Ok));
        }
        if (Inside != null)
        {
            var mat = MaterialCatalog.Get(Inside.Material);
            bool inside = ring.Ok && plot.Shapes.Any(s => s.Material.Id == Inside.Material && Distance(Center(s), ring.Center) < ring.Radius);
            results.Add(new RuleResult($"{Inside.Name} ({mat?.Name ?? Inside.Material}) im Ring", inside));
        }
        float v = plot.Volume;
        results.Add(new RuleResult($"Volumen {MinVolume:0.#} bis {MaxVolume:0.#} m³ (jetzt {v:0.00} m³)", v >= MinVolume - 1e-4f && v <= MaxVolume + 1e-4f));
        results.Add(new RuleResult("Alle Blöcke stehen", plot.Shapes.Count > 0 && plot.AllStand));
        return results;
    }

    public bool Satisfied(FormPlot plot) => Check(plot).All(r => r.Ok);

    private static (float X, float Y) Center(FormBlock s) => ((s.I0 + s.I1 + 1) * 0.5f, (s.J0 + s.J1 + 1) * 0.5f);
    private static float Distance((float X, float Y) a, (float X, float Y) b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>
    /// Der Ring: alle Blöcke aus dem Ringmaterial, die auf dem Boden liegen. Er gilt, wenn es genug sind, ihre Mitte frei
    /// ist (kein Ringblock darüber, alle mindestens <see cref="MinRingRadius"/> entfernt), sie nicht mehr als das
    /// 2,5-Fache auseinanderliegen und keine Lücke größer als <see cref="MaxRingGap"/> klafft.
    /// </summary>
    public (bool Ok, int Count, (float X, float Y) Center, float Radius) FindRing(FormPlot plot)
    {
        if (Ring == null) return (true, 0, default, 0f);
        var stones = plot.Shapes.Where(s => s.Material.Id == Ring.Material && s.K0 == 0).ToList();
        if (stones.Count == 0) return (false, 0, default, 0f);
        var centers = stones.Select(Center).ToList();
        var mid = (centers.Average(c => c.X), centers.Average(c => c.Y));
        var radii = centers.Select(c => Distance(c, mid)).ToList();
        float rMin = radii.Min(), rMax = radii.Max();
        if (stones.Count < Ring.MinBlocks) return (false, stones.Count, mid, rMin);
        bool free = rMin >= MinRingRadius && !stones.Any(s => mid.Item1 > s.I0 && mid.Item1 < s.I1 + 1 && mid.Item2 > s.J0 && mid.Item2 < s.J1 + 1);
        bool round = rMax <= 2.5f * rMin;
        var angles = centers.Select(c => MathF.Atan2(c.Y - mid.Item2, c.X - mid.Item1) * 180f / MathF.PI).OrderBy(a => a).ToList();
        float gap = 360f - (angles[^1] - angles[0]);
        for (int n = 1; n < angles.Count; n++) gap = MathF.Max(gap, angles[n] - angles[n - 1]);
        return (free && round && gap <= MaxRingGap, stones.Count, mid, rMin);
    }
}

/// <summary>Alle Gebäudetypen aus Daten/gebaeudetypen.json.</summary>
public static class BuildingTypeCatalog
{
    private sealed record TypeFile(List<BuildingType> Types);

    private static IReadOnlyList<BuildingType>? _default;

    public static IReadOnlyList<BuildingType> Default => LazyInitializer.EnsureInitialized(ref _default, () => // threadsicher: Tests laufen parallel
        JsonSerializer.Deserialize<TypeFile>(Oekosystem.SpeciesCatalog.ReadEmbedded("gebaeudetypen.json"), GoodsCatalog.Options)?.Types
        ?? throw new InvalidDataException("Keine Gebäudetypen gefunden."))!;

    public static BuildingType? Get(string id) => Default.FirstOrDefault(t => t.Id == id);
}
