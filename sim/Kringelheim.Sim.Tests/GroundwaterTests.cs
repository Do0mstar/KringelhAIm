using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Versickerung ins Grundwasser und Hochwasser (ADR 0013).</summary>
public class GroundwaterTests
{
    private static int FlatLand(World world) =>
        Enumerable.Range(0, world.Terrain.FieldCount).First(i => world.Terrain.Layers[i] > TerrainGrid.WaterLayer);

    private static void RunDays(World world, ISimSystem system, float days)
    {
        long ticks = (long)(days * world.Calendar.TicksPerDay);
        for (long k = 0; k < ticks; k++) { system.Tick(world); world.Tick++; }
    }

    [Fact]
    public void GesaettigterBoden_LaesstPfuetzeInsGrundwasserSickern()
    {
        var world = new World(32, 32, 5);
        int i = FlatLand(world);
        world.Ecology.Moisture[i] = 1f;
        world.Ecology.WaterDepth[i] = 0.05f; // 50 mm Pfütze auf nassem Boden
        RunDays(world, new MoistureSystem { Interval = 1, Diffusion = 0 }, 2f);

        Assert.True(world.Ecology.WaterDepth[i] < 0.005f, $"Pfütze steht noch: {world.Ecology.WaterDepth[i]}");
        Assert.True(world.Ecology.Groundwater[i] > 0.03f, $"Grundwasser: {world.Ecology.Groundwater[i]}");
        Assert.InRange(world.Ecology.Moisture[i], 0.55f, 1f);
    }

    [Fact]
    public void VollesGrundwasser_StautDasWasserAnDerOberflaeche()
    {
        var world = new World(32, 32, 5);
        int i = FlatLand(world);
        var system = new MoistureSystem { Interval = 1, Diffusion = 0, Baseflow = 0 };
        world.Ecology.Moisture[i] = 1f;
        world.Ecology.WaterDepth[i] = 0.05f;
        world.Ecology.Groundwater[i] = system.GroundwaterCapacity;
        RunDays(world, system, 2f);

        Assert.True(world.Ecology.WaterDepth[i] > 0.045f, $"Wasser ist versickert: {world.Ecology.WaterDepth[i]}");
    }

    [Fact]
    public void Grundwasser_FliesstLangsamAb()
    {
        var world = new World(32, 32, 5);
        int i = FlatLand(world);
        var system = new MoistureSystem { Interval = 1, Diffusion = 0 };
        world.Ecology.Moisture[i] = system.FieldCapacity;
        world.Ecology.Groundwater[i] = 0.5f;
        RunDays(world, system, 5f);
        // Nach fünf Tagen ist weniger da, aber nicht alles fort: Teiche sollen den Sommer überdauern können
        Assert.InRange(world.Ecology.Groundwater[i], 0.25f, 0.49f);
    }

    [Fact]
    public void Hochwasserhaeufigkeit_SteigtNurAufNassenFeldern()
    {
        var world = new World(32, 32, 5);
        var land = Enumerable.Range(0, world.Terrain.FieldCount).Where(i => world.Terrain.Layers[i] > TerrainGrid.WaterLayer).ToList();
        int wet = land[0], dry = land[^1];
        var hydro = new HydrologySystem { Evaporation = 0, FlowPerTick = 0 };
        for (int day = 0; day < 30; day++)
        {
            world.Ecology.WaterDepth[wet] = 0.5f;
            world.Ecology.WaterDepth[dry] = 0f;
            world.Tick = (long)day * world.Calendar.TicksPerDay;
            hydro.Tick(world);
        }
        Assert.True(world.Ecology.FloodFrequency[wet] > 0.3f, $"nasses Feld: {world.Ecology.FloodFrequency[wet]}");
        Assert.Equal(0f, world.Ecology.FloodFrequency[dry]);
    }

    [Fact]
    public void Ankunft_MeidetOftUeberfluteteFelder()
    {
        var sim = SimulationSetup.CreateStandard(48, 48, 7, migration: false);
        var world = sim.World;
        var t = world.Terrain;
        // Alles Land außer einer kleinen trockenen Insel im Tiefland gilt als oft überflutet
        int dry = Enumerable.Range(0, t.FieldCount).First(i => t.Layers[i] > TerrainGrid.WaterLayer && t.Elevation(i) is > 0.1f and < 0.4f);
        for (int i = 0; i < t.FieldCount; i++)
            world.Ecology.FloodFrequency[i] = t.CoordOf(i).DistanceTo(t.CoordOf(dry)) <= 3 ? 0f : 0.6f;
        for (int k = 0; k < 5; k++)
        {
            int field = Arrival.ChooseField(world, sim.Creatures!, new SimRandom((ulong)(k + 1)));
            Assert.True(world.Ecology.FloodFrequency[field] < Arrival.OftenFlooded, $"Ankunft auf nassem Feld {field}");
        }
    }
}
