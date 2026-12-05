using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>Alle Bauplätze der Welt und welche Felder sie belegen.</summary>
public sealed class BuildingState
{
    public BuildingState(int fieldCount) => Occupied = new bool[fieldCount];

    public List<BuildSite> Sites { get; } = new();
    /// <summary>Felder unter einem Bauplatz: dort wachsen keine Gehölze.</summary>
    public bool[] Occupied { get; }
    public int Version { get; private set; }

    /// <summary>
    /// Legt einen Bauplatz an. Liegen die Felder darunter auf verschiedenen Schichten, werden sie
    /// eingeebnet (auf die häufigste Schicht). Abgelehnt wird ein Platz, der Meer oder den Weltrand berührt.
    /// </summary>
    public BuildSite? TryCreateSite(World world, float originX, float originY, float angle, int width, int depth)
    {
        var t = world.Terrain;
        var probe = new BuildSite(Sites.Count + 1, originX, originY, angle, width, depth, 0);
        var fields = probe.FieldsUnder(t);
        if (fields.Contains(-1) || fields.Any(i => t.Layers[i] <= TerrainGrid.WaterLayer || Occupied[i])) return null;

        int layer = fields.GroupBy(i => t.Layers[i]).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
        Level(world, fields, layer);

        var site = new BuildSite(probe.Id, originX, originY, angle, width, depth, layer);
        foreach (int i in fields) Occupied[i] = true;
        Sites.Add(site);
        Version++;
        return site;
    }

    private bool[] _blocked = Array.Empty<bool>();
    private long _blockedKey = -1;

    /// <summary>
    /// Feld, das ein Haus belegt: liegt die Feldmitte oder ein Punkt nahe der Mitte auf einer Bauzelle mit Boden,
    /// kann kein Tier hinein. Wird neu berechnet, sobald sich ein Bauplatz ändert.
    /// </summary>
    public bool IsBlocked(TerrainGrid t, int field)
    {
        long key = Sites.Count;
        foreach (var s in Sites) key = key * 31 + s.Version;
        if (key != _blockedKey || _blocked.Length != t.FieldCount) RebuildBlocked(t, key);
        return _blocked[field];
    }

    private void RebuildBlocked(TerrainGrid t, long key)
    {
        _blockedKey = key;
        if (_blocked.Length != t.FieldCount) _blocked = new bool[t.FieldCount];
        else Array.Clear(_blocked);
        const float r = 0.3f; // Probepunkte um die Feldmitte: ein Tier dort stünde sonst halb in der Wand
        foreach (var s in Sites)
        foreach (int i in s.FieldsUnder(t))
        {
            if (i < 0) continue;
            var (cx, cy) = t.CoordOf(i).Center();
            for (int k = -1; k < 6 && !_blocked[i]; k++)
            {
                float a = k * MathF.PI / 3f;
                float px = k < 0 ? cx : cx + r * MathF.Cos(a), py = k < 0 ? cy : cy + r * MathF.Sin(a);
                var (x, z) = s.CellAt(px, py);
                if (x >= 0 && s.Floors[s.CellIndex(x, z)]) _blocked[i] = true;
            }
        }
    }

    /// <summary>Einebnen: alle Felder auf eine Schicht bringen; Wasser darauf läuft ab.</summary>
    public static void Level(World world, IEnumerable<int> fields, int layer)
    {
        var t = world.Terrain;
        foreach (int i in fields)
        {
            if (t.Layers[i] != layer) t.ChangeLayer(i, layer - t.Layers[i]);
            world.Ecology.WaterDepth[i] = 0f;
        }
    }

    /// <summary>Wie uneben das Gelände unter einem möglichen Bauplatz ist (Summe der Schichtabweichungen).</summary>
    public static int Unevenness(TerrainGrid t, BuildSite probe)
    {
        var fields = probe.FieldsUnder(t);
        if (fields.Contains(-1) || fields.Any(i => t.Layers[i] <= TerrainGrid.WaterLayer)) return int.MaxValue;
        int layer = fields.GroupBy(i => t.Layers[i]).OrderByDescending(g => g.Count()).First().Key;
        return fields.Sum(i => Math.Abs(t.Layers[i] - layer));
    }
}
