using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Versuch zu ADR 0010: setzt ein paar fertige rechteckige Häuser mit verschiedenen Drehungen ins Tiefland,
/// damit man sieht, wie Bauraster und Sechseck-Gelände zusammen aussehen. Kein Spielinhalt.
/// </summary>
public static class DemoBuildings
{
    private static readonly (int W, int D, int Rooms, string Material)[] Plans =
    {
        (8, 6, 1, "holz"), (10, 6, 2, "lehm"), (6, 6, 1, "stein"), (12, 8, 2, "holz"), (8, 8, 1, "lehm"), (6, 10, 1, "holz"),
    };

    public static void Build(World world, SimRandom rng, int count = 6)
    {
        var t = world.Terrain;
        var b = world.Building;
        // Kandidaten: Feldmitten im Tief- und Hügelland, nicht am Wasser
        var spots = Enumerable.Range(0, t.FieldCount)
            .Where(i => t.Elevation(i) is > 0.05f and < 0.4f)
            .Select(i => (Index: i, Order: rng.NextDouble())).OrderBy(s => s.Order).Take(400).Select(s => s.Index).ToList();

        int built = 0;
        foreach (int spot in spots)
        {
            if (built >= count) break;
            var plan = Plans[built % Plans.Length];
            float angle = (float)(rng.NextDouble() * Math.PI / 2); // jede Drehung ist erlaubt
            var (cx, cy) = t.CoordOf(spot).Center();
            float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
            float hw = plan.W * BuildSite.CellSize / 2, hd = plan.D * BuildSite.CellSize / 2;
            float ox = cx - (hw * cos - hd * sin), oy = cy - (hw * sin + hd * cos);
            if (TryHouse(world, ox, oy, angle, plan.W, plan.D, plan.Rooms, plan.Material) != null) built++;
        }
    }

    /// <summary>Ein fertiges Haus mit einem oder zwei Räumen; das Gelände darunter wird sofort eingeebnet.</summary>
    public static BuildSite? TryHouse(World world, float ox, float oy, float angle, int w, int d, int rooms = 1, string material = "holz")
    {
        var t = world.Terrain;
        var b = world.Building;
        var probe = new BuildSite(0, ox, oy, angle, 0);
        var parts = rooms == 1
            ? BuildSite.RectangleRoom(0, 0, w, d).ToList()
            : BuildSite.RectangleRoom(0, 0, w / 2, d).Concat(BuildSite.RectangleRoom(w / 2, 0, w - w / 2, d, door: false)).ToList();
        foreach (var k in parts) probe.Build(k, material);
        var fields = probe.FieldsUnder(t); // samt der Bauzellen außen an den Wänden
        if (fields.Contains(-1) || fields.Any(i => t.Layers[i] <= TerrainGrid.WaterLayer || world.Ecology.WaterDepth[i] > 0.3f)) return null;
        int layer = fields.GroupBy(i => t.Layers[i]).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
        if (fields.Sum(i => Math.Abs(t.Layers[i] - layer)) > 12) return null; // nur mäßig einebnen
        // Abstand zu anderen Häusern
        if (b.Sites.Any(s => fields.Overlaps(s.FieldsUnder(t)))) return null;
        foreach (int i in fields)
            for (int k = 0; k < 6; k++) { int j = t.NeighborIndices[i * 6 + k]; if (j >= 0 && b.Occupied[j]) return null; }

        BuildingState.Level(world, fields, layer);
        var site = b.CreateSite(ox, oy, angle, layer);
        if (site == null) return null;
        foreach (var k in parts) site.Build(k, material);
        if (rooms > 1)
        {
            // Durchgang in der Trennwand
            site.Build(new PartKey(PartKind.Door, w / 2, d / 2, false), "holz");
        }
        return site;
    }
}
