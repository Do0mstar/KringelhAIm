using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Regeln, die das Ökosystem stabil halten: Teiche, Fettreserven, Zuwanderung, Jagd mit Fehlschlägen.</summary>
public class StabilityTests
{
    [Fact]
    public void Teiche_SindGefuellt_UndAmUferKannManTrinken()
    {
        var world = new World(64, 64, 7);
        var ponds = HydrologySystem.DigPonds(world, new SimRandom(1), 3);
        Assert.NotEmpty(ponds);
        var t = world.Terrain;
        var creatures = new CreatureSystem(new SimRandom(2));
        foreach (int p in ponds)
        {
            Assert.True(world.Ecology.WaterDepth[p] > 0.5f);
            // Ufer: ein Feld drei Schritte von der Mitte entfernt liegt neben Wasser
            var shore = t.CoordOf(p).Spiral(2).Where(h => t.CoordOf(p).DistanceTo(h) == 2).Select(h => h.ToOffset())
                .Select(o => o.Item2 * t.Width + o.Item1).First();
            Assert.True(creatures.CanDrinkAt(world, shore));
        }
    }

    [Fact]
    public void Fettreserve_HaeltDenHungerAuf()
    {
        var sim = SimulationSetup.CreateStandard(32, 32, 3);
        var w = sim.World;
        var hares = w.Creatures.All.Where(c => c.Species.Id == "feldhase").Take(2).ToList();
        Assert.Equal(2, hares.Count);
        foreach (var h in hares) { h.Hunger = 0.6f; h.Action = ActionKind.Wander; h.DecisionCooldown = 1_000_000; }
        hares[0].Reserve = 1f;
        hares[1].Reserve = 0f;
        // Beide wandern nur umher (keine neuen Entscheidungen, kein Fressen): nur der Körper zählt
        for (int i = 0; i < 250; i++) { sim.Creatures!.Tick(w); w.Tick++; }
        Assert.True(hares[0].Reserve < 1f);
        Assert.True(hares[0].Hunger < 0.61f);
        Assert.True(hares[1].Hunger > 0.7f);
    }

    [Fact]
    public void Zuwanderer_KommenWiederWennEineArtVerschwunden_Ist()
    {
        var sim = SimulationSetup.CreateStandard(48, 48, 11);
        var w = sim.World;
        w.Creatures.All.RemoveAll(c => c.Species.Id == "wolf");
        // Bis zum Beginn der nächsten Jahreszeit laufen lassen (Chance je Jahreszeit 50 %: vier Versuche)
        long ticks = 2L * w.Calendar.DaysPerYear * w.Calendar.TicksPerDay; // zwei Jahre: sieben Versuche zu je 50 %
        bool seen = false;
        for (long i = 0; i < ticks && !seen; i++) { sim.Step(); seen = w.Creatures.Count("wolf") > 0; }
        Assert.True(seen);
    }

    [Fact]
    public void Misslungene_Jagd_LaesstDieBeuteEntkommen()
    {
        var eval = new UtilityEvaluator();
        var fox = CreatureCatalog.DefaultAnimals().First(a => a.Id == "fuchs");
        var c = new Creature(1, fox, 0, true, 50) { Hunger = 0.8f, Foraging = true };
        var prey = new Creature(2, CreatureCatalog.DefaultAnimals().First(a => a.Id == "feldhase"), 0, false, 20);
        var p = new Perception { Prey = prey, PreyDistance = 1, Wakefulness = 1f, FoodField = -1, WaterField = -1 };
        Assert.True(eval.Score(c, ActionKind.Hunt, p) > 0);
        c.HuntCooldown = 0.1f; // nach einem Fehlschlag erst erholen
        Assert.Equal(0f, eval.Score(c, ActionKind.Hunt, p));
    }
}
