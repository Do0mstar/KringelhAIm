using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Versuch zu ADR 0010: setzt ein paar rechteckige Häuser mit verschiedenen Drehungen ins Tiefland,
/// damit man sieht, wie Bauraster und Sechseck-Gelände zusammen aussehen. Kein Spielinhalt.
/// </summary>
public static class DemoBuildings
{
    private static readonly (int W, int D, int Rooms)[] Plans =
    {
        (8, 6, 1), (10, 6, 2), (6, 6, 1), (12, 8, 2), (8, 8, 1), (6, 10, 1),
    };

    public static void Build(World world, SimRandom rng, int count = 6)
    {
        var t = world.Terrain;
        var b = world.Building;
        // Kandidaten: Feldmitten im Tief- und Hügelland, nicht am Wasser; die ebensten zuerst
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
            // Bauplatz eine Bauzelle größer als das Haus, damit rundherum Platz bleibt
            int w = plan.W + 2, d = plan.D + 2;
            float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
            float hw = w * BuildSite.CellSize / 2, hd = d * BuildSite.CellSize / 2;
            float ox = cx - (hw * cos - hd * sin), oy = cy - (hw * sin + hd * cos);

            var probe = new BuildSite(0, ox, oy, angle, w, d, 0);
            if (BuildingState.Unevenness(t, probe) > 12) continue; // nur mäßig einebnen
            if (probe.FieldsUnder(t).Any(i => b.Occupied[i] || NearOccupied(t, b, i))) continue;
            if (probe.FieldsUnder(t).Any(i => world.Ecology.WaterDepth[i] > 0.3f)) continue;

            var site = b.TryCreateSite(world, ox, oy, angle, w, d);
            if (site == null) continue;
            if (plan.Rooms == 1) site.AddRectangleRoom(1, 1, plan.W, plan.D);
            else
            {
                // zwei Räume nebeneinander, gemeinsame Wand mit Durchgang
                int half = plan.W / 2;
                site.AddRectangleRoom(1, 1, half, plan.D);
                site.AddRectangleRoom(1 + half, 1, plan.W - half, plan.D, door: false);
                site.SetWall(new GridEdge(1 + half, 1 + plan.D / 2, false), false);
                site.Doors.Add(new GridEdge(1 + half, 1 + plan.D / 2, false));
            }
            built++;
        }
    }

    private static bool NearOccupied(TerrainGrid t, BuildingState b, int field)
    {
        for (int d = 0; d < 6; d++) { int j = t.NeighborIndices[field * 6 + d]; if (j >= 0 && b.Occupied[j]) return true; }
        return false;
    }
}
