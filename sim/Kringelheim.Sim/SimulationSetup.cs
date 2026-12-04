using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Sim;

/// <summary>Stellt die Standard-Simulation zusammen: Welt, Arten und Systeme in fester Reihenfolge.</summary>
public static class SimulationSetup
{
    public static Simulation CreateStandard(int width, int height, ulong seed, double ticksPerSecond = 10,
        IReadOnlyList<PlantSpecies>? plants = null)
    {
        var world = new World(width, height, seed);
        var rng = world.Random;
        // Feste Salz-Werte je System: neue Systeme verschieben die Zufallsfolgen alter Systeme nicht.
        VegetationSystem.Seed(world, plants ?? SpeciesCatalog.DefaultPlants(), rng.Fork(10));
        InitMoisture(world);
        HydrologySystem.PlaceSprings(world, rng.Fork(40), 4);

        var temperature = new TemperatureSystem();
        new WeatherSystem(new SimRandom(0)).Tick(world); // Starttemperatur der Jahreszeit
        temperature.Initialize(world);

        return new Simulation(world, ticksPerSecond)
            .Add(new WeatherSystem(rng.Fork(20)))
            .Add(temperature)
            .Add(new HydrologySystem())
            .Add(new ErosionSystem())
            .Add(new MoistureSystem())
            .Add(new VegetationSystem(rng.Fork(30)));
    }

    private static void InitMoisture(World world)
    {
        var t = world.Terrain;
        for (int i = 0; i < t.FieldCount; i++)
            {
            world.Ecology.Moisture[i] = t.Layers[i] == 0 ? 1f : Math.Clamp(0.7f - 0.5f * t.Elevation(i), 0.1f, 1f);
            if (t.Layers[i] == 0) world.Ecology.WaterDepth[i] = EcologyState.SeaLevel;
        }
    }
}
