using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Faustwerte des Windmodells je Feld in m/s (ADR 0011).</summary>
public class WindSystemTests
{
    private const int Size = 48, Row = 24;

    /// <summary>Flache Testwelt: alles Land auf Schicht 1, ohne Bewuchs.</summary>
    private static World FlatWorld()
    {
        var world = new World(Size, Size, 7);
        Array.Fill(world.Terrain.Layers, 1);
        return world;
    }

    private static PlantPopulation AddTrees(World world, float height)
    {
        var species = SpeciesCatalog.DefaultPlants().First(s => s.Id == "laubbaum") with { Height = height };
        var pop = new PlantPopulation(species, world.Terrain.FieldCount);
        world.Ecology.Plants.Add(pop);
        return pop;
    }

    private static int Index(World w, int col, int row) => row * w.Terrain.Width + col;

    [Theory]
    [InlineData(WindProfile.WaterRoughness, 0.96f)]
    [InlineData(WindProfile.GrassRoughness, 0.72f)]
    [InlineData(0.1f, 0.61f)]
    [InlineData(WindProfile.VillageRoughness, 0.38f)]
    public void LogProfil_GibtBekannteFaktorenIn2Metern(float z0, float expected)
    {
        Assert.InRange(WindProfile.RoughnessFactor(z0), expected - 0.02f, expected + 0.02f);
    }

    [Fact]
    public void Hecke_HalbiertDenWindBei5H_UndBei15HIstErFastFrei()
    {
        var world = FlatWorld();
        var trees = AddTrees(world, 3f); // 3 m hohe Hecke = 1 Feld breit
        const int hedge = 8;
        for (int r = 0; r < Size; r++) trees.Density[Index(world, hedge, r)] = 1f;

        var table = new WindSystem().Table(world, 0); // Wind weht nach Osten
        float open = table[Index(world, 3, Row)];
        float at5H = table[Index(world, hedge + 5, Row)];   // 15 m = 5 H
        float at15H = table[Index(world, hedge + 16, Row)]; // 48 m = 16 H

        Assert.InRange(at5H / open, 0.4f, 0.65f);
        Assert.True(at15H / open > 0.9f, $"bei 16 H: {at15H / open}");
    }

    [Fact]
    public void WaldInneres_IstViel_RuhigerAlsOffeneWiese()
    {
        var world = FlatWorld();
        var trees = AddTrees(world, 14f);
        for (int r = 14; r < 34; r++)
        for (int c = 14; c < 34; c++) trees.Density[Index(world, c, r)] = 1f;

        var table = new WindSystem().Table(world, 0);
        float open = table[Index(world, 3, Row)];
        Assert.True(table[Index(world, 24, Row)] < 0.3f * open);
    }

    [Fact]
    public void Kuppe_IstWindiger_AlsEbene_UndIhrLeeRuhiger()
    {
        var world = FlatWorld();
        var t = world.Terrain;
        var top = HexCoord.FromOffset(24, Row);
        foreach (var (o, d) in HexCoord.SpiralOffsets(3))
        {
            var (c, r) = (top + o).ToOffset();
            t.Layers[Index(world, c, r)] = 1 + 2 * (4 - d); // Kegel: Gipfel 8 m über der Ebene
        }

        var table = new WindSystem().Table(world, 0);
        float flat = table[Index(world, 6, Row)];
        Assert.True(table[Index(world, 24, Row)] > 1.2f * flat);
        Assert.True(table[Index(world, 30, Row)] < 0.8f * flat, "direkt hinter dem Hügel");
    }

    [Fact]
    public void WindJeFeld_InMeterProSekunde_UeberWasser()
    {
        var world = new World(Size, Size, 7);
        Array.Fill(world.Terrain.Layers, TerrainGrid.WaterLayer); // nur offenes Meer, unabhängig vom Weltgenerator
        var w = world.Ecology.Weather;
        w.WindStrength = 0.4f;  // 10 m/s in 10 m Höhe
        w.WindDirection = 0f;
        var wind = new WindSystem();
        wind.Update(world);
        float diurnal = WindProfile.Diurnal(world.Calendar.TimeOfDay(world.Tick));
        Assert.InRange(world.Ecology.Wind[Index(world, 1, Row)], 10f * diurnal * 0.9f, 10f * diurnal * 1.0f);
    }

    [Fact]
    public void Richtungen_GehenStetigIneinanderUeber()
    {
        var world = new World(Size, Size, 7);
        var w = world.Ecology.Weather;
        w.WindStrength = 0.5f;
        var sys = new WindSystem();
        int i = Index(world, Size / 2, Row);
        w.WindDirection = MathF.PI / 6f - 0.001f; sys.Update(world); float a = world.Ecology.Wind[i];
        w.WindDirection = MathF.PI / 6f + 0.001f; sys.Update(world); float b = world.Ecology.Wind[i];
        Assert.InRange(b - a, -0.05f, 0.05f);
        w.WindDirection = -0.3f; sys.Update(world); // negative Winkel aus dem Wetter
        Assert.All(world.Ecology.Wind, v => Assert.True(v >= 0 && float.IsFinite(v)));
    }

    [Fact]
    public void Standardsimulation_FuelltDenWindJeFeld()
    {
        var sim = SimulationSetup.CreateStandard(32, 32, 3);
        sim.Step();
        var land = Enumerable.Range(0, sim.World.Terrain.FieldCount).Where(i => sim.World.Terrain.Layers[i] > 0).ToList();
        float u10 = WindProfile.StormSpeed * sim.World.Ecology.Weather.WindStrength;
        float mean = land.Average(i => sim.World.Ecology.Wind[i]);
        Assert.InRange(mean, 0.1f * u10, 1.2f * u10);
    }
}
