using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

public class CreatureTests
{
    [Fact]
    public void Tierarten_WerdenAusDatenGeladen()
    {
        var animals = CreatureCatalog.DefaultAnimals();
        Assert.True(animals.Count >= 5);
        Assert.Contains(animals, a => a.Diet.Hunts);
        Assert.Contains(animals, a => a.Diet.EatsPlants);
    }

    [Fact]
    public void Hungriges_Tier_WaehltFressen_BedrohtesTier_Flieht()
    {
        var hare = CreatureCatalog.DefaultAnimals().First(a => a.Id == "feldhase");
        var fox = CreatureCatalog.DefaultAnimals().First(a => a.Id == "fuchs");
        var eval = new UtilityEvaluator();
        var c = new Creature(1, hare, 0, true, 20) { Hunger = 0.9f };
        var food = new Perception { FoodField = 3, FoodScore = 0.8f, WaterField = -1, Wakefulness = 1 };
        Assert.True(eval.Score(c, ActionKind.Eat, food) > eval.Score(c, ActionKind.Wander, food));
        Assert.True(eval.Score(c, ActionKind.Eat, food) > eval.Score(c, ActionKind.Sleep, food));

        // Ein Räuber auf Abstand 1 kommt näher: Flucht schlägt Fressen (ADR 0024, Punkt 3)
        var danger = food with { Threat = new Creature(2, fox, 1, false, 30), ThreatDistance = 1, ThreatApproaching = true };
        Assert.True(eval.Score(c, ActionKind.Flee, danger) > eval.Score(c, ActionKind.Eat, danger));
    }

    [Fact]
    public void Pflanzenfresser_FressenBewuchs()
    {
        var sim = SimulationSetup.CreateStandard(40, 40, 21);
        var w = sim.World;
        foreach (var c in w.Creatures.All) c.Hunger = 0.9f;
        var grass = w.Ecology.Plant("wiesengras")!.Density;
        var fields = w.Creatures.All.Where(c => c.Species.Diet.EatsPlants).Select(c => c.Field).Distinct().ToList();
        var creatures = sim.Creatures!;
        float before = grass.Sum();
        for (int i = 0; i < 300; i++) { creatures.Tick(w); w.Tick++; }
        Assert.True(grass.Sum() < before); // ohne Pflanzenwachstum nur Fraß
    }

    [Fact]
    public void Tiere_LebenUndVermehrenSichImErstenJahr()
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 1337);
        int start = sim.World.Creatures.All.Count;
        for (int i = 0; i < sim.World.Calendar.TicksPerDay * 20; i++) sim.Step();
        Assert.NotEmpty(sim.World.Creatures.All);
        Assert.True(sim.World.Creatures.BirthCounts.Values.Sum() > 0);
        Assert.True(sim.Statistics!.Samples.Count > 10);
        Assert.True(start > 0);
    }
}
