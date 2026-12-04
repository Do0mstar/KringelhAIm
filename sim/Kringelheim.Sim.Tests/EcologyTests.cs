using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

public class EcologyTests
{
    [Fact]
    public void Standardsimulation_IstDeterministisch()
    {
        ulong Run() { var s = SimulationSetup.CreateStandard(40, 40, 99); for (int i = 0; i < 400; i++) s.Step(); return s.World.Checksum(); }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void Kalender_DurchlaeuftDieJahreszeitenInReihenfolge()
    {
        var c = new Calendar(ticksPerDay: 10, daysPerSeason: 5);
        Assert.Equal(Season.Spring, c.DateAt(0).Season);
        Assert.Equal(Season.Summer, c.DateAt(50).Season);
        Assert.Equal(Season.Autumn, c.DateAt(100).Season);
        Assert.Equal(Season.Winter, c.DateAt(150).Season);
        Assert.Equal(1, c.DateAt(200).Year);
        Assert.True(Calendar.SeasonalTemperature(0.3f) > Calendar.SeasonalTemperature(0.8f));
    }

    [Fact]
    public void Insel_IstVonMeerUmgeben_UndHat20Landschichten()
    {
        var t = new World(64, 64, 5).Terrain;
        Assert.Equal(20, t.Layers.Max());
        for (int c = 0; c < t.Width; c++) { Assert.True(t.IsWater(c, 0)); Assert.True(t.IsWater(c, t.Height - 1)); }
        for (int r = 0; r < t.Height; r++) { Assert.True(t.IsWater(0, r)); Assert.True(t.IsWater(t.Width - 1, r)); }
    }

    [Fact]
    public void Wasser_FliesstBergab()
    {
        var world = new World(48, 48, 3);
        var t = world.Terrain;
        // ein Landfeld mit einem deutlich tieferen Landnachbarn suchen
        int src = -1, low = -1;
        for (int i = 0; i < t.FieldCount && src < 0; i++)
        for (int d = 0; d < 6; d++)
        {
            int j = t.NeighborIndices[i * 6 + d];
            if (j >= 0 && t.Layers[j] > 0 && t.Layers[i] - t.Layers[j] >= 2) { src = i; low = j; break; }
        }
        Assert.True(src >= 0);
        world.Ecology.WaterDepth[src] = 1f;
        var hydro = new HydrologySystem { Evaporation = 0 };
        hydro.Tick(world);
        Assert.True(world.Ecology.WaterDepth[src] < 1f);
        Assert.True(world.Ecology.WaterDepth[low] > 0f);
        Assert.All(world.Ecology.WaterDepth, w => Assert.True(w >= 0 && !float.IsNaN(w)));
    }

    [Fact]
    public void Artenkatalog_WirdAusDatenGeladen()
    {
        var plants = SpeciesCatalog.DefaultPlants();
        Assert.True(plants.Count >= 6);
        Assert.Contains(plants, p => p.Stratum == Stratum.Canopy);
        Assert.All(plants, p => Assert.Equal(3, p.Moisture.Length));
    }

    [Fact]
    public void NeueArt_BrauchtNurEinenDateneintrag()
    {
        const string json = """
        { "plants": [ { "id": "testmoos", "name": "Testmoos", "stratum": "Ground", "growth": 1.0,
          "spread": { "mode": "Diffuse", "rate": 0.2 }, "moisture": [0.0, 0.5, 1.0], "minTemp": 0.0,
          "frostDieback": 0, "mortality": 0, "elevation": [0.0, 1.0], "waterUse": 0, "shade": 0,
          "shadeTolerance": 1, "initial": 0.2 } ] }
        """;
        var sim = SimulationSetup.CreateStandard(32, 32, 4, plants: SpeciesCatalog.LoadPlants(json));
        float before = sim.World.Ecology.Plant("testmoos")!.Density.Sum();
        for (int i = 0; i < sim.World.Calendar.TicksPerDay * 10; i++) sim.Step();
        Assert.True(sim.World.Ecology.Plant("testmoos")!.Density.Sum() > before);
    }

    [Fact]
    public void Trockenheit_LaesstPflanzenSterben()
    {
        var sim = SimulationSetup.CreateStandard(32, 32, 8);
        var eco = sim.World.Ecology;
        var veg = new VegetationSystem(new SimRandom(1));
        float before = eco.Plants.Sum(p => p.Density.Sum());
        for (int k = 0; k < sim.World.Calendar.TicksPerDay * 10; k++)
        {
            Array.Clear(eco.Moisture);
            veg.Tick(sim.World);
        }
        Assert.True(eco.Plants.Sum(p => p.Density.Sum()) < before * 0.5f);
    }
}
