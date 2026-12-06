namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Ein geplantes Bauteil (Bauplan): der Architekt legt es mit einer Dringlichkeit an, Förmlinge ebnen ein,
/// bringen Material und bauen es, wenn sich das für sie lohnt. Kein Befehl, nur ein Angebot an Arbeit.
/// </summary>
public sealed class BuildPlan
{
    internal BuildPlan(int id, BuildSite site, PartKey key, BuildMaterial material, int urgency)
    {
        Id = id;
        Site = site;
        Key = key;
        Material = material;
        Urgency = urgency;
    }

    public int Id { get; }
    public BuildSite Site { get; }
    public PartKey Key { get; }
    public BuildMaterial Material { get; }
    /// <summary>Dringlichkeit 1 (niedrig) bis 3 (hoch).</summary>
    public int Urgency { get; internal set; }
    /// <summary>Schon herangetragenes Material in Einheiten des Guts.</summary>
    public float Delivered { get; internal set; }
    public int Cost => Material.Cost(Key.Kind);
    public bool HasMaterial => Delivered >= Cost - 0.01f;
    /// <summary>Bis zu diesem Tick hat niemand Material gefunden; bis dahin wartet der Bauplan.</summary>
    public long NoMaterialUntil { get; internal set; } = -1;

    public bool NeedsWork(long tick) => tick >= NoMaterialUntil;
}
