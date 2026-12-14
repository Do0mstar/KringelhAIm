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
        var parts = rooms == 1
            ? BuildSite.RectangleRoom(0, 0, w, d).ToList()
            : BuildSite.RectangleRoom(0, 0, w / 2, d).Concat(BuildSite.RectangleRoom(w / 2, 0, w - w / 2, d, door: false)).ToList();
        // Durchgang in der Trennwand
        if (rooms > 1) parts.Add(new PartKey(PartKind.Door, w / 2, d / 2, false));
        return Place(world, ox, oy, angle, parts, material);
    }

    /// <summary>Grundrisse für die Dachprobe: L, T, U und ein Haus mit Innenhof ('#' = Bauzelle des Raums).</summary>
    public static readonly string[][] Shapes =
    {
        new[] { "####....", "####....", "########", "########" },
        new[] { "########", "########", "..####..", "..####..", "..####.." },
        new[] { "##....##", "##....##", "##....##", "########", "########" },
        new[] { "########", "##....##", "##....##", "########" },
    };

    /// <summary>Probehäuser mit den Grundrissen aus <see cref="Shapes"/>, zum Ansehen der Dächer. Kein Spielinhalt.</summary>
    public static void BuildShapes(World world, SimRandom rng)
    {
        var t = world.Terrain;
        var spots = Enumerable.Range(0, t.FieldCount)
            .Where(i => t.Elevation(i) is > 0.05f and < 0.4f)
            .Select(i => (Index: i, Order: rng.NextDouble())).OrderBy(s => s.Order).Take(400).Select(s => s.Index).ToList();
        int built = 0;
        foreach (int spot in spots)
        {
            if (built >= Shapes.Length) break;
            var (cx, cy) = t.CoordOf(spot).Center();
            float angle = (float)(rng.NextDouble() * Math.PI / 2);
            if (TryShape(world, cx, cy, angle, Shapes[built], built % 2 == 0 ? "holz" : "lehm") != null) built++;
        }
    }

    /// <summary>
    /// Wandprobe: ein Haus mit vier Räumen und einer Mauer, die nach außen absteht. Enthält jeden Wandstoß
    /// (Ecke, T, Kreuz, gerade, freies Ende, Tür). Zum Ansehen der Wandecken, kein Spielinhalt.
    /// </summary>
    public static BuildSite? BuildWallSample(World world, SimRandom rng)
    {
        var parts = new List<PartKey>();
        foreach (var (x, z) in new[] { (0, 0), (4, 0), (0, 3), (4, 3) }) parts.AddRange(BuildSite.RectangleRoom(x, z, 4, 3, door: false));
        parts.Add(new PartKey(PartKind.Door, 1, 6, true));  // Haustür
        parts.Add(new PartKey(PartKind.Door, 4, 4, false)); // Durchgänge
        parts.Add(new PartKey(PartKind.Door, 2, 3, true));
        parts.Add(new PartKey(PartKind.Door, 6, 3, true));
        for (int x = 8; x < 11; x++) parts.Add(new PartKey(PartKind.Wall, x, 3, true)); // Mauer mit freiem Ende

        var t = world.Terrain;
        foreach (int spot in Enumerable.Range(0, t.FieldCount)
                     .Where(i => t.Elevation(i) is > 0.05f and < 0.4f)
                     .Select(i => (Index: i, Order: rng.NextDouble())).OrderBy(s => s.Order).Take(400).Select(s => s.Index).ToList())
        {
            var (cx, cy) = t.CoordOf(spot).Center();
            if (Place(world, cx, cy, 0.35f, parts, "lehm") is { } site) return site;
        }
        return null;
    }

    /// <summary>Ein fertiges Haus mit einem Raum beliebigen Grundrisses und einer Tür in der ersten Außenwand.</summary>
    public static BuildSite? TryShape(World world, float ox, float oy, float angle, string[] rows, string material = "holz")
    {
        var cells = new HashSet<GridCell>();
        for (int z = 0; z < rows.Length; z++)
            for (int x = 0; x < rows[z].Length; x++)
                if (rows[z][x] == '#') cells.Add(new GridCell(x, z));
        var parts = new List<PartKey>();
        bool door = false;
        foreach (var c in cells.OrderBy(c => c.Z).ThenBy(c => c.X))
        {
            parts.Add(PartKey.OfCell(PartKind.Floor, c));
            parts.Add(PartKey.OfCell(PartKind.Roof, c));
            var sides = new[]
            {
                (new GridCell(c.X, c.Z - 1), new GridEdge(c.X, c.Z, true)),
                (new GridCell(c.X, c.Z + 1), new GridEdge(c.X, c.Z + 1, true)),
                (new GridCell(c.X - 1, c.Z), new GridEdge(c.X, c.Z, false)),
                (new GridCell(c.X + 1, c.Z), new GridEdge(c.X + 1, c.Z, false)),
            };
            foreach (var (n, e) in sides)
            {
                if (cells.Contains(n)) continue;
                // Tür in der Mitte der obersten Außenwand
                bool isDoor = !door && e.AlongX && e.Z == 0 && c.X == rows[0].IndexOf('#') + 1;
                door |= isDoor;
                parts.Add(PartKey.OfEdge(isDoor ? PartKind.Door : PartKind.Wall, e));
            }
        }
        return Place(world, ox, oy, angle, parts, material);
    }

    /// <summary>Bauteile als fertiges Haus setzen, wenn der Platz taugt; das Gelände darunter wird sofort eingeebnet.</summary>
    private static BuildSite? Place(World world, float ox, float oy, float angle, List<PartKey> parts, string material)
    {
        var t = world.Terrain;
        var b = world.Building;
        var probe = new BuildSite(0, ox, oy, angle, 0);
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
        foreach (var k in parts) site.Build(k, k.Kind == PartKind.Door ? "holz" : material);
        return site;
    }
}
