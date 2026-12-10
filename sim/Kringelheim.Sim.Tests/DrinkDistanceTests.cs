using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Entfernung zur nächsten Trinkstelle, wie sie beim Durst-Tod ins Log geschrieben wird.</summary>
public sealed class DrinkDistanceTests
{
    private static CreatureSystem NewSystem() => new(new SimRandom(1));

    // Alles trocknen, damit nur die im Test gesetzten Wasserstellen zählen
    private static void DryOut(World world)
    {
        Array.Clear(world.Ecology.WaterDepth);
        Array.Clear(world.Ecology.Moisture);
    }

    private static int FirstLandField(World world) =>
        Enumerable.Range(0, world.Terrain.FieldCount).First(i => world.Terrain.Layers[i] > TerrainGrid.WaterLayer);

    // Breitensuche über Landfelder: Schrittzahl je erreichtem Feld bis maxSteps
    private static Dictionary<int, int> LandDistances(TerrainGrid t, int start, int maxSteps)
    {
        var result = new Dictionary<int, int> { [start] = 0 };
        var frontier = new List<int> { start };
        for (int step = 1; step <= maxSteps; step++)
        {
            var next = new List<int>();
            foreach (int current in frontier)
                for (int d = 0; d < 6; d++)
                {
                    int j = t.NeighborIndices[current * 6 + d];
                    if (j < 0 || result.ContainsKey(j) || t.Layers[j] <= TerrainGrid.WaterLayer) continue;
                    result[j] = step;
                    next.Add(j);
                }
            frontier = next;
        }
        return result;
    }

    // true, wenn bis maxSteps um das Feld herum weder Meer noch Kartenrand liegt
    private static bool OnlyLandWithin(TerrainGrid t, int start, int maxSteps)
    {
        var frontier = new List<int> { start };
        var seen = new HashSet<int> { start };
        for (int step = 0; step < maxSteps; step++)
        {
            var next = new List<int>();
            foreach (int current in frontier)
                for (int d = 0; d < 6; d++)
                {
                    int j = t.NeighborIndices[current * 6 + d];
                    if (j < 0 || t.Layers[j] <= TerrainGrid.WaterLayer) return false;
                    if (seen.Add(j)) next.Add(j);
                }
            frontier = next;
        }
        return true;
    }

    [Fact]
    public void DrinkDistance_WasserAufDemFeldSelbst_GibtNull()
    {
        var world = new World(32, 32, 5);
        DryOut(world);
        int field = FirstLandField(world);
        world.Ecology.WaterDepth[field] = 0.1f;

        Assert.Equal(0, NewSystem().DrinkDistance(world, field, 40));
    }

    [Fact]
    public void DrinkDistance_NirgendsWasser_GibtMinusEins()
    {
        var world = new World(32, 32, 5);
        DryOut(world);

        Assert.Equal(-1, NewSystem().DrinkDistance(world, FirstLandField(world), 40));
    }

    [Fact]
    public void DrinkDistance_WasserDreiSchritteEntfernt_GibtZwei_MitEinemSchrittSuchweiteMinusEins()
    {
        var world = new World(32, 32, 5);
        DryOut(world);
        int start = Enumerable.Range(0, world.Terrain.FieldCount)
            .First(i => world.Terrain.Layers[i] > TerrainGrid.WaterLayer && OnlyLandWithin(world.Terrain, i, 3));
        int target = LandDistances(world.Terrain, start, 3).First(e => e.Value == 3).Key;
        world.Ecology.WaterDepth[target] = 0.1f;
        var system = NewSystem();

        // Zwei, weil man schon auf dem Feld neben dem Wasser trinken kann
        Assert.Equal(2, system.DrinkDistance(world, start, 40));
        Assert.Equal(-1, system.DrinkDistance(world, start, 1));
    }
}
