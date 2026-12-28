using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>Welche Felder noch zum Bauen frei sind.</summary>
public sealed partial class BuildingState
{
    /// <summary>Alle Feuer (M1 Schritt 4); das <see cref="FireSystem"/> hält die Liste aktuell. Förmlinge sehen sie nur über ihre Wahrnehmung.</summary>
    public IReadOnlyList<Fire> Fires => FireList;
    internal readonly List<Fire> FireList = new();

    /// <summary>Bekanntes, trockenes Land ohne Lager, Acker, Boot, Haus oder frei Gebautes?</summary>
    public bool IsDryAndFree(World world, int field)
    {
        var t = world.Terrain;
        if (field < 0 || field >= t.FieldCount || t.Layers[field] <= TerrainGrid.WaterLayer) return false;
        return world.Ecology.WaterDepth[field] <= DryDepth && IsFree(world, field);
    }

    /// <summary>Bekannt und noch von nichts anderem belegt.</summary>
    public bool IsFree(World world, int field)
    {
        var t = world.Terrain;
        var v = world.Village;
        if (!v.IsKnown(field)) return false;
        if (v.Storage[field] || v.Farms.ContainsKey(field) || v.BoatAt(field) != null || _craftAt.ContainsKey(field)) return false;
        return !IsBlocked(t, field) && !Occupied[field];
    }
}
