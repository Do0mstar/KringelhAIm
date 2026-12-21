using System.Text.Json;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Bauen;

/// <summary>Bauteile: Wände und Türen sitzen auf Kanten, Böden und Decken auf Bauzellen.</summary>
public enum PartKind { Wall, Door, Floor, Roof }

/// <summary>Woher Förmlinge ein Baumaterial in der Natur holen.</summary>
/// <remarks>Field: ebenes, trockenes Feld (höchstens <see cref="MaterialSource.MaxMoisture"/>) oder ein Feld am Bach oder Teich (Feldsteine).</remarks>
public enum SourceKind { Tree, Wet, Rock, Field }

/// <param name="DensityPerUnit">Tree: so viel Gehölz-Dichte kostet eine Einheit (Äste brauchen kaum welche, Holz fällt Bäume).</param>
/// <param name="MaxMoisture">Field: höchste Bodenfeuchte eines trockenen Felds.</param>
public sealed record MaterialSource(SourceKind Kind, float MinDensity = 0.3f, float DensityPerUnit = 0.03f,
    float MinMoisture = 0.5f, float MinElevation = 0.45f, float Days = 0.05f, float MaxMoisture = 0.45f);

public sealed record MaterialLook(string Color = "#b0a090");

/// <summary>Ein Baumaterial (Holz, Lehm, Stein …) mit Kosten und Arbeit je Bauteil.</summary>
public sealed record BuildMaterial(
    string Id, string Name, string Good,
    Dictionary<string, int> Costs, Dictionary<string, float> Days,
    MaterialSource Source, float Warmth = 0.5f, float Durability = 0.5f, float Fire = 0.5f, MaterialLook? Look = null,
    float Weight = 100f, float PerCell = 1f)
{
    /// <summary>Taugt das Material für Bauteile des alten Bauens (Wände, Türen, Böden)? Sonst nur für Formen (ADR 0025).</summary>
    public bool HasParts => Costs.Count > 0;

    private static string Key(PartKind k) => k.ToString().ToLowerInvariant();
    public bool Allows(PartKind k) => Costs.ContainsKey(Key(k));
    public int Cost(PartKind k) => Costs.TryGetValue(Key(k), out var c) ? c : 0;
    public float WorkDays(PartKind k) => Days.TryGetValue(Key(k), out var d) ? d : 0.1f;
}

public static class MaterialCatalog
{
    private sealed record MaterialFile(List<BuildMaterial> Materials);

    private static IReadOnlyList<BuildMaterial>? _default;

    /// <summary>Alle Baumaterialien aus Daten/materialien.json.</summary>
    public static IReadOnlyList<BuildMaterial> Default => LazyInitializer.EnsureInitialized(ref _default, () => // threadsicher: Tests laufen parallel
        JsonSerializer.Deserialize<MaterialFile>(Oekosystem.SpeciesCatalog.ReadEmbedded("materialien.json"), GoodsCatalog.Options)?.Materials
        ?? throw new InvalidDataException("Keine Baumaterialien gefunden."))!;

    public static BuildMaterial? Get(string id) => Default.FirstOrDefault(m => m.Id == id);
}
