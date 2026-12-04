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
