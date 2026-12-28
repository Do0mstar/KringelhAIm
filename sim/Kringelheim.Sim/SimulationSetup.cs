using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Sim;

/// <summary>Stellt die Standard-Simulation zusammen: Welt, Arten und Systeme in fester Reihenfolge.</summary>
public static class SimulationSetup
{
    public static Simulation CreateStandard(int width, int height, ulong seed, double ticksPerSecond = 10,
        IReadOnlyList<PlantSpecies>? plants = null, IReadOnlyList<CreatureSpecies>? animals = null,
        bool demoBuildings = false, bool migration = true, IReadOnlyList<FishSpecies>? fish = null,
        float startPopulationScale = 1f)
    {
        var world = new World(width, height, seed);
        var rng = world.Random;
        // Feste Salz-Werte je System: neue Systeme verschieben die Zufallsfolgen alter Systeme nicht.
        HydrologySystem.DigPonds(world, rng.Fork(60), Math.Max(2, world.Terrain.FieldCount / 700));
        if (demoBuildings) DemoBuildings.Build(world, rng.Fork(80)); // Versuch zu ADR 0010
        VegetationSystem.Seed(world, plants ?? SpeciesCatalog.DefaultPlants(), rng.Fork(10));
        InitMoisture(world);
        HydrologySystem.PlaceSprings(world, rng.Fork(40), Math.Max(4, world.Terrain.FieldCount / 512)); // 8 Quellen auf 64x64

        var temperature = new TemperatureSystem();
        new WeatherSystem(new SimRandom(0)).Tick(world); // Starttemperatur der Jahreszeit
        temperature.Initialize(world);

        var creatures = new CreatureSystem(rng.Fork(50)) { Villagers = VillagerData.Default(), StartPopulationScale = startPopulationScale };
        var animalSpecies = animals ?? CreatureCatalog.DefaultAnimals();
        creatures.Populate(world, animalSpecies);
        // Geruchsfeld (Phase 4, ADR 0021): ein Kanal je Tierart, dazu Mensch und Aas
        world.Scent = new ScentField(world.Terrain.FieldCount, animalSpecies.Append(creatures.Villagers!.Species).ToList());

        var stats = new Statistics();
        foreach (var a in animalSpecies)
        {
            string id = a.Id;
            stats.Track(a.Name, "Tiere", w => w.Creatures.Count(id));
        }
        stats.Track("Förmlinge", "Dorf", w => w.Village.Members.Count);
        stats.Track("Beeren im Lager (÷10)", "Dorf", w => w.Village.StorageFood / 10f);
        foreach (var p in world.Ecology.Plants)
        {
            var density = p.Density;
            stats.Track(p.Species.Name, "Bewuchs", _ => density.Sum());
        }

        var village = new VillageSystem();
        var fires = new FireSystem();
        creatures.Fires = fires;
        var pottery = creatures.Pottery = new PotterySystem(seed);
        var sim = new Simulation(world, ticksPerSecond)
            .Add(new WeatherSystem(rng.Fork(20)))
            .Add(new WindSystem())
            .Add(fires)
            .Add(temperature)
            .Add(new HydrologySystem())
            .Add(new ErosionSystem())
            .Add(new MoistureSystem { Phase = 2 })
            .Add(new VegetationSystem(rng.Fork(30)))
            .Add(new ScentSystem())
            .Add(creatures)
            .Add(new SocialSystem(creatures))
            .Add(village)
            .Add(new CampSystem(creatures))
            .Add(new FarmSystem())
            .Add(new CraftSystem())
            .Add(pottery)
            .Add(stats)
            .Add(new Auswertung.LogSystem());
        // Zuwanderung abschaltbar: Langzeitläufe ohne sie zeigen, ob sich das Ökosystem selbst trägt.
        // Der Zufall wird immer abgezweigt, damit Welt und alle anderen Zufallsfolgen in beiden Fällen gleich sind.
        var migrationRng = rng.Fork(70);
        if (migration) sim.InsertBefore(village, new MigrationSystem(migrationRng, creatures, animalSpecies));

        // Fische (ADR 0015). Eigener Zufall aus dem Seed statt rng.Fork: Fork zieht aus dem Weltzufall und würde die
        // Zufallsfolgen aller späteren Abzweigungen (auch der Ankunft) verschieben.
        FishSystem.Seed(world, fish ?? FishCatalog.DefaultFish(), SimRandom.Derive(seed, 0xF15C_0100UL));
        sim.InsertBefore(creatures, new FishSystem(SimRandom.Derive(seed, 0xF15C_0110UL)));
        foreach (var f in world.Ecology.Fish)
        {
            var density = f.Density;
            stats.Track(f.Species.Name, "Fische", _ => density.Sum());
        }
        sim.Statistics = stats;
        sim.Creatures = creatures;
        return sim;
    }

    /// <summary>Ankunft der Förmlinge (Meilenstein 2); vorher sollte die Welt einige Jahre gelaufen sein.</summary>
    public static void Arrive(Simulation sim) => Arrival.Arrive(sim.World, sim.Creatures!, sim.World.Random.Fork(90));

    private static void InitMoisture(World world)
    {
        var t = world.Terrain;
        for (int i = 0; i < t.FieldCount; i++)
        {
            world.Ecology.Moisture[i] = t.Layers[i] == 0 ? 1f : Math.Clamp(0.7f - 0.5f * t.Elevation(i), 0.1f, 1f);
            if (t.Layers[i] == 0) world.Ecology.WaterDepth[i] = EcologyState.SeaLevel;
            else if (world.Ecology.WaterDepth[i] > 0) world.Ecology.Moisture[i] = 1f; // Teich
            else if (t.RiverBed[i])
            {
                // Bachbett: Boden und Grundwasser darunter sind satt, sonst versickert der Bach in den ersten Tagen
                world.Ecology.Moisture[i] = 1f;
                world.Ecology.Groundwater[i] = Math.Min(1f, t.Layers[i] - EcologyState.SeaLevel);
            }
        }
    }
}
