using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Regeln, mit denen Pflanzenfresser durch den Winter kommen (Messung in docs/messungen).</summary>
public class WinterFoodTests
{
    /// <summary>Welt ohne Tiere und ohne Bewuchs; ein Tier der Art auf einem Landfeld nahe der Mitte.</summary>
    private static (Simulation Sim, Creature C) Alone(string species, ulong seed = 21)
    {
        var sim = SimulationSetup.CreateStandard(48, 48, seed, migration: false);
        var w = sim.World;
        w.Creatures.All.Clear();
        foreach (var p in w.Ecology.Plants) Array.Clear(p.Density);
        Array.Clear(w.Ecology.WaterDepth);
        var s = CreatureCatalog.DefaultAnimals().First(a => a.Id == species);
        var t = w.Terrain;
        int field = Enumerable.Range(0, t.FieldCount)
            .Where(i => t.Layers[i] > TerrainGrid.WaterLayer && s.LivesAt(t.Elevation(i)))
            .OrderBy(i => t.CoordOf(i).DistanceTo(t.CoordOf(t.Height / 2 * t.Width + t.Width / 2))).First();
        var c = sim.Creatures!.Spawn(w, s, field, s.Maturity + 1f);
        c.Hunger = 0.9f; c.Thirst = 0f; c.Tiredness = 0f; c.Reserve = 0f;
        w.Creatures.All.Add(c);
        return (sim, c);
    }

    private static float TreeLossWhileEating(float browseLoss)
    {
        var (sim, c) = Alone("eichhoernchen");
        var w = sim.World;
        int k = w.Ecology.Plants.FindIndex(p => p.Species.Id == "laubbaum");
        var tree = new PlantPopulation(w.Ecology.Plants[k].Species with { BrowseLoss = browseLoss }, w.Terrain.FieldCount);
        w.Ecology.Plants[k] = tree;
        tree.Density[c.Field] = 0.9f;
        for (int i = 0; i < 300; i++) { sim.Creatures!.Tick(w); w.Tick++; }
        Assert.True(c.Hunger < 0.5f, $"Eichhörnchen hat nicht gefressen (Hunger {c.Hunger})");
        return 0.9f - tree.Density[c.Field];
    }

    [Fact]
    public void Gehoelz_VerliertBeimFressenNurEinenTeilSeinesBestands()
    {
        // Gleich satt, aber der Baum gibt Knospen und Nüsse her, statt selbst gefressen zu werden
        float whole = TreeLossWhileEating(1f);
        float browsed = TreeLossWhileEating(0.25f);
        Assert.True(browsed > 0f);
        Assert.InRange(browsed / whole, 0.15f, 0.4f);
    }

    [Fact]
    public void Duennes_Gras_MachtEineMausSatt_AberKeinReh()
    {
        foreach (var (species, isFood) in new[] { ("feldmaus", true), ("reh", false) })
        {
            var (sim, c) = Alone(species);
            var w = sim.World;
            int grass = c.Field;
            w.Ecology.Plant("wiesengras")!.Density[grass] = 0.12f; // dünnes Wintergras, knapp über der Fraßgrenze
            sim.Creatures!.Tick(w); // Lebensuhr setzen (das Tier kann dabei einen Schritt tun)
            var p = sim.Creatures.Perceive(w, c, 0.5f);
            Assert.Equal(isFood, p.FoodField == grass);
        }
    }

    [Fact]
    public void Hungriges_Tier_OhneFutter_ZiehtWeiter_StattImKreisZuTappen()
    {
        var (sim, c) = Alone("feldhase");
        var w = sim.World;
        var t = w.Terrain;
        int start = c.Field;
        for (int i = 0; i < 300; i++) { c.Tiredness = 0f; c.Thirst = 0f; sim.Creatures!.Tick(w); w.Tick++; }
        Assert.Equal(ActionKind.Eat, c.Action);
        // 300 Ticks sind rund 35 Schritte: wer zufällig umhertappt, kommt kaum 5 Felder weit
        Assert.True(t.CoordOf(c.Field).DistanceTo(t.CoordOf(start)) >= 8,
            $"nur {t.CoordOf(c.Field).DistanceTo(t.CoordOf(start))} Felder weit gekommen");
    }

    [Fact]
    public void Schneedecke_SchuetztMaeuse_VorJaegern()
    {
        var (sim, mouse) = Alone("feldmaus");
        var w = sim.World;
        var owl = sim.Creatures!.Spawn(w, CreatureCatalog.DefaultAnimals().First(a => a.Id == "marder"), mouse.Field, 30f); // hört schlecht: Schnee schützt voll
        var hare = sim.Creatures.Spawn(w, CreatureCatalog.DefaultAnimals().First(a => a.Id == "feldhase"), mouse.Field, 30f);
        float open = sim.Creatures.HuntChance(w, owl, mouse);
        w.Ecology.Snow[mouse.Field] = 1f;
        Assert.True(sim.Creatures.HuntChance(w, owl, mouse) < open * 0.5f);
        // Ein Hase lebt nicht unter dem Schnee
        Assert.Equal(sim.Creatures.HuntChance(w, owl, hare), open, 3);
    }
}
