namespace Kringelheim.Sim.Bauen;

/// <summary>Etwas, das auf Material aus der Welt wartet (Bauteil, Boot, Sammelziel); findet niemand einen Fundort, ruht es eine Weile.</summary>
public interface IMaterialWait
{
    /// <summary>Bis zu diesem Tick hat niemand Material gefunden; bis dahin wartet der Auftrag.</summary>
    long NoMaterialUntil { get; set; }
}

/// <summary>Etwas, wofür Förmlinge Material heranschaffen: ein Bauteil oder ein Boot (ADR 0015).</summary>
public interface IMaterialOrder : IMaterialWait
{
    BuildMaterial Material { get; }
    /// <summary>Schon herangetragenes Material in Einheiten des Guts.</summary>
    float Delivered { get; set; }
}

/// <summary>
/// Ein geplantes Bauteil (Bauplan): der Architekt legt es mit einer Dringlichkeit an, Förmlinge ebnen ein,
/// bringen Material und bauen es, wenn sich das für sie lohnt. Kein Befehl, nur ein Angebot an Arbeit.
/// </summary>
public sealed class BuildPlan : IMaterialOrder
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
    public float Delivered { get; set; }
    public int Cost => Material.Cost(Key.Kind);
    public bool HasMaterial => Delivered >= Cost - 0.01f;
    /// <summary>Bis zu diesem Tick hat niemand Material gefunden; bis dahin wartet der Bauplan.</summary>
    public long NoMaterialUntil { get; set; } = -1;

    /// <summary>Automatisch geplantes Dach eines geschlossenen Raums.</summary>
    public bool Auto { get; internal set; }

    /// <summary>
    /// Ein automatisches Dach wartet, bis die Wände um seine Bauzelle stehen; sonst baute man das Dach in die Luft.
    /// </summary>
    public bool NeedsWork(long tick) => tick >= NoMaterialUntil && (!Auto || Site.EnclosedCells(false).Contains(Key.Cell));
}
