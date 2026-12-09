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
    public void Wasser_FliesstBergab()
    {
        var world = new World(48, 48, 3);
        var t = world.Terrain;
        var (src, low) = TemperatureAndErosionTests.Step(t, 2);
        world.Ecology.WaterDepth[src] = 1f;
        var hydro = new HydrologySystem { Evaporation = 0 };
        hydro.Tick(world);
        Assert.True(world.Ecology.WaterDepth[src] < 1f);
        Assert.True(world.Ecology.WaterDepth[low] > 0f);
        Assert.All(world.Ecology.WaterDepth, w => Assert.True(w >= 0 && !float.IsNaN(w)));
    }

    [Fact]
    public void Landrand_LaesstWasserAbfliessen_AberNichtSchlagartig()
    {
        var world = new World(48, 48, 3);
        var t = world.Terrain;
        // Ecke im Gebirge: drei Nachbarn liegen außerhalb der Karte
        int corner = 0;
        Assert.True(t.Layers[corner] > TerrainGrid.WaterLayer);
        System.Array.Clear(world.Ecology.WaterDepth);
        world.Ecology.WaterDepth[corner] = 1f;
        // Nachbarn innen auf gleiche Wasseroberfläche anstauen (mit Feinhöhe): Wasser kann nur über den Rand weg
        var tilt = t.Drainage.Tilt;
        foreach (int j in Enumerable.Range(0, 6).Select(d => t.NeighborIndices[corner * 6 + d]).Where(j => j >= 0))
            world.Ecology.WaterDepth[j] = Math.Max(0f, t.Layers[corner] + tilt[corner] + 1f - t.Layers[j] - tilt[j]);
        new HydrologySystem { Evaporation = 0 }.Tick(world);
        Assert.InRange(world.Ecology.WaterDepth[corner], 0.5f, 0.99f);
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

public class TemperatureAndErosionTests
{
    [Fact]
    public void Temperatur_IstNachmittagsWaermerAlsNachts_UndObenKaelterAlsUnten()
    {
        var sim = SimulationSetup.CreateStandard(48, 48, 11);
        var w = sim.World; var t = w.Terrain;
        int tpd = w.Calendar.TicksPerDay;
        for (int i = 0; i < tpd * 15; i++) sim.Step(); // in den Sommer
        // auf 4 Uhr und 15 Uhr vorspulen
        while (w.Calendar.TimeOfDay(w.Tick) < 4f / 24) sim.Step();
        float night = w.Ecology.Temperature.Where((_, i) => t.Layers[i] > 0).Average();
        while (w.Calendar.TimeOfDay(w.Tick) < 15f / 24) sim.Step();
        float day = w.Ecology.Temperature.Where((_, i) => t.Layers[i] > 0).Average();
        Assert.True(day > night);

        int low = Enumerable.Range(0, t.FieldCount).First(i => t.Layers[i] == 1);
        int high = Enumerable.Range(0, t.FieldCount).First(i => t.Layers[i] == t.Layers.Max());
        Assert.True(w.Ecology.MeanTemperature[high] < w.Ecology.MeanTemperature[low]);
    }

    [Fact]
    public void Feuer_WaermtDieUmgebung()
    {
        ulong seed = 12;
        var a = SimulationSetup.CreateStandard(32, 32, seed);
        var b = SimulationSetup.CreateStandard(32, 32, seed);
        int field = Enumerable.Range(0, a.World.Terrain.FieldCount).First(i => a.World.Terrain.Layers[i] == 3);
        b.World.Ecology.HeatSources.Add((field, 1f));
        for (int i = 0; i < 200; i++) { a.Step(); b.Step(); }
        Assert.True(b.World.Ecology.Temperature[field] > a.World.Ecology.Temperature[field] + 0.05f);
    }

    [Fact]
    public void Erosion_TraegtUnterDauerndemAbflussSchichtenAb()
    {
        var world = new World(48, 48, 3);
        var t = world.Terrain;
        var (src, _) = Step(t, 2);
        int before = t.Layers[src];
        var hydro = new HydrologySystem { Evaporation = 0 };
        var erosion = new ErosionSystem();
        int v0 = t.Version;
        for (int k = 0; k < 20000 && t.Layers[src] == before; k++)
        {
            world.Ecology.WaterDepth[src] += 0.05f; // starke Quelle
            hydro.Tick(world);
            erosion.Tick(world);
        }
        Assert.True(t.Layers[src] < before);
        Assert.True(t.Version > v0);
    }

    /// <summary>Ein Landfeld mit einem Landnachbarn, der mindestens <paramref name="drop"/> Schichten tiefer liegt (notfalls aufgeschüttet).</summary>
    internal static (int High, int Low) Step(TerrainGrid t, int drop)
    {
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer || t.Layers[i] + drop > t.LayerCount - 1) continue;
            for (int d = 0; d < 6; d++)
            {
                int j = t.NeighborIndices[i * 6 + d];
                if (j < 0 || t.Layers[j] <= TerrainGrid.WaterLayer || t.Layers[j] > t.Layers[i]) continue;
                t.ChangeLayer(i, t.Layers[j] + drop - t.Layers[i]);
                return (i, j);
            }
        }
        throw new InvalidOperationException("Kein Landfeld mit Landnachbarn.");
    }
}
