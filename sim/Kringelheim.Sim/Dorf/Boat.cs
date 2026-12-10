using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Dorf;

/// <summary>Stand eines Boots: geplant (Holz fehlt oder es wird gebaut) oder fertig.</summary>
public enum BoatStage { Planned, Built }

/// <summary>
/// Ein Boot (ADR 0015): der Architekt plant es auf einem Uferfeld (Liegeplatz) mit Dringlichkeit, Förmlinge tragen
/// Holz heran und bauen es. Fertig liegt es am Liegeplatz; ein Förmling steigt ein, fährt über tiefes Wasser zu
/// den Fischen, fischt mit dem Netz und bringt den Fang zurück.
/// </summary>
public sealed class Boat : IMaterialOrder
{
    internal Boat(int id, int dock, int urgency, BuildMaterial material)
    {
        Id = id;
        Dock = dock;
        Field = dock;
        Urgency = urgency;
        Material = material;
    }

    /// <summary>Holz für ein Boot (Einbaum oder Floß).</summary>
    public const int WoodCost = 8;
    /// <summary>So viele Tage Arbeit braucht ein Boot, wenn das Holz da ist.</summary>
    public const float WorkDays = 1f;
    /// <summary>Ab dieser Wassertiefe (m) kann ein Boot fahren; das Meer immer.</summary>
    public const float MinDepth = 0.3f;

    public int Id { get; }
    /// <summary>Liegeplatz: das Uferfeld, an dem das Boot gebaut wurde und festmacht.</summary>
    public int Dock { get; }
    /// <summary>Wo das Boot gerade ist: am Liegeplatz oder unter dem Förmling, der damit fährt.</summary>
    public int Field { get; internal set; }
    public int Urgency { get; internal set; }
    public BoatStage Stage { get; internal set; }
    public BuildMaterial Material { get; }
    public float Delivered { get; set; }
    public long NoMaterialUntil { get; set; } = -1;
    /// <summary>Geleistete Arbeit in Tagen; alle Förmlinge, die mitbauen, zählen zusammen.</summary>
    public float Progress { get; internal set; }
    public int Cost => WoodCost;
    public bool HasMaterial => Delivered >= Cost - 0.01f;
    /// <summary>Id des Förmlings im Boot, sonst -1.</summary>
    public int UserId { get; internal set; } = -1;
    public bool IsFree => Stage == BoatStage.Built && UserId < 0;

    public bool NeedsWork(long tick) => Stage == BoatStage.Planned && tick >= NoMaterialUntil;

    /// <summary>Kann ein Boot auf diesem Feld fahren? Meer oder Süßwasser ab <see cref="MinDepth"/>.</summary>
    public static bool IsWater(World world, int field) =>
        field >= 0 && (world.Terrain.Layers[field] <= TerrainGrid.WaterLayer || world.Ecology.WaterDepth[field] >= MinDepth);

    /// <summary>Taugt ein Feld als Liegeplatz? Land, nicht zu tief, mit mindestens einem befahrbaren Nachbarn.</summary>
    public static bool IsShore(World world, int field)
    {
        var t = world.Terrain;
        if (field < 0 || t.Layers[field] <= TerrainGrid.WaterLayer || world.Ecology.WaterDepth[field] > EcologyState.FloodDepth) return false;
        for (int d = 0; d < 6; d++)
            if (IsWater(world, t.NeighborIndices[field * 6 + d])) return true;
        return false;
    }
}
