using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Fische als Bestand je Feld (ADR 0015).</summary>
public class FishTests
{
    [Fact]
    public void Fischarten_WerdenAusDatenGeladen()
    {
        var fish = FishCatalog.DefaultFish();
        Assert.Contains(fish, f => f.Id == "bachforelle" && (f.Kinds & WaterKind.Stream) != 0);
        Assert.Contains(fish, f => f.Id == "hecht" && f.Hunts && (f.Kinds & WaterKind.Still) != 0);
        Assert.Contains(fish, f => f.Id == "hering" && f.Kinds == WaterKind.Sea);
        Assert.Contains(CreatureCatalog.DefaultAnimals(), a => a.Id == "fischotter" && a.Diet.EatsFish && a.Swims);
    }

    private static FishSpecies Pond(string id = "teichfisch", Dictionary<string, float>? prey = null, float preyRate = 0f) =>
        new(id, id, new[] { WaterKind.Still }, Growth: 0.6f, Spread: 0.2f, Mortality: 0.02f, Elevation: new[] { 0f, 1f },
            MinTemp: 0f, MinDepth: 0.3f, Prey: prey, PreyRate: preyRate);

    /// <summary>Ein Landfeld mit einem Land-Nachbarn, beide mit stehendem Wasser.</summary>
    private static (World World, int Field, int Neighbor) PondWorld()
    {
        var world = new World(40, 40, 7);
        var t = world.Terrain;
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer) continue;
            int j = t.NeighborIndices[i * 6];
            if (j < 0 || t.Layers[j] <= TerrainGrid.WaterLayer) continue;
            world.Ecology.WaterDepth[i] = 0.6f;
            world.Ecology.WaterDepth[j] = 0.6f;
            Array.Fill(world.Ecology.MeanTemperature, 0.6f);
            return (world, i, j);
        }
        throw new InvalidOperationException("Kein Landfeld gefunden.");
    }

    private static FishSystem System() => new(new SimRandom(1)) { Interval = 1, Phase = 0, ArrivalChance = 0, StrayChance = 0 };

    [Fact]
    public void Fische_WachsenImTiefenWasser_UndSchwimmenWegWennEsFlachWird()
    {
        var (w, i, j) = PondWorld();
        var pop = new FishPopulation(Pond(), w.Terrain.FieldCount);
        pop.Density[i] = 0.1f;
        w.Ecology.Fish.Add(pop);
        var sys = System();
        for (int k = 0; k < 4000; k++) { sys.Tick(w); w.Tick++; }
        Assert.True(pop.Density[i] > 0.3f, $"Bestand {pop.Density[i]}");
        Assert.True(pop.Density[j] > 0f, "Nachbarfeld wird besiedelt");

        // Das Feld fällt fast trocken: der größte Teil schwimmt ins tiefe Nachbarfeld, nichts bleibt zurück
        float before = pop.Density[i] + pop.Density[j];
        w.Ecology.WaterDepth[i] = 0.05f;
        for (int k = 0; k < 20; k++) { sys.Tick(w); w.Tick++; }
        Assert.Equal(0f, pop.Density[i]);
        Assert.True(pop.Density[j] > 0.5f * Math.Min(1f, before), $"Nachbar {pop.Density[j]}");
    }

    [Fact]
    public void Fische_LebenNichtImFlachenWasser()
    {
        var (w, i, _) = PondWorld();
        w.Ecology.WaterDepth[i] = 0.1f;
        Assert.False(FishSystem.Habitat(w.Terrain, w.Ecology, Pond(), i));
        w.Ecology.WaterDepth[i] = 0.5f;
        Assert.True(FishSystem.Habitat(w.Terrain, w.Ecology, Pond(), i));
    }

    [Fact]
    public void Raubfisch_FrisstAndereFische()
    {
        float PreyLeft(bool withHunter)
        {
            var (w, i, _) = PondWorld();
            var prey = new FishPopulation(Pond("beute"), w.Terrain.FieldCount);
            prey.Density[i] = 0.8f;
            w.Ecology.Fish.Add(prey);
            if (withHunter)
            {
                var hunter = new FishPopulation(Pond("raeuber", new() { ["beute"] = 1f }, preyRate: 2f), w.Terrain.FieldCount);
                hunter.Density[i] = 0.5f;
                w.Ecology.Fish.Add(hunter);
            }
            var sys = System();
            for (int k = 0; k < 1000; k++) { sys.Tick(w); w.Tick++; }
            return prey.Density[i];
        }
        Assert.True(PreyLeft(true) < PreyLeft(false) - 0.05f);
    }

    [Fact]
    public void Fischotter_FischtVomUferOderImWasser()
    {
        var sim = SimulationSetup.CreateStandard(40, 40, 5);
        var w = sim.World;
        var t = w.Terrain;
        var otter = CreatureCatalog.DefaultAnimals().First(a => a.Id == "fischotter");
        var hecht = w.Ecology.FishOf("hecht")!;
        // ein Landfeld im Tiefland, dessen Nachbar ein tiefer Tümpel mit Hechten ist
        int land = Enumerable.Range(0, t.FieldCount).First(i => t.Layers[i] > TerrainGrid.WaterLayer && t.NeighborIndices[i * 6] is var j
            && j >= 0 && t.Layers[j] > TerrainGrid.WaterLayer);
        int pond = t.NeighborIndices[land * 6];
        w.Creatures.All.Clear();
        w.Ecology.WaterDepth[pond] = 0.6f;
        hecht.Density[pond] = 0.9f;
        var c = sim.Creatures!.Spawn(w, otter, land, 40f);
        c.Hunger = 0.9f; c.Thirst = 0f; c.Tiredness = 0f;
        w.Creatures.All.Add(c);
        for (int k = 0; k < 200; k++) sim.Creatures.Tick(w);
        Assert.True(hecht.Density[pond] < 0.85f, $"Hechte {hecht.Density[pond]}");
        Assert.True(c.Hunger < 0.9f, $"Hunger {c.Hunger}");
    }

    [Fact]
    public void Standardwelt_HatFischeImMeer()
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 3);
        for (int i = 0; i < 2 * sim.World.Calendar.TicksPerDay; i++) sim.Step();
        Assert.True(sim.World.Ecology.FishOf("hering")!.Density.Sum() > 10f);
    }
}
