using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// M1 Schritt 5: Kochen — Rohware wird am brennenden Feuer 1:1 gegart, das kostet Brennzeit, Gegartes sättigt mehr,
/// und Förmlinge essen es zuerst. Bilanz aus Rohware, Brennstoff und Hunger.
/// </summary>
public class KochenTests
{
    private static Recipe Braten => RecipeCatalog.Get("fisch_braten")!;

    private static float Total(Simulation sim, string good)
    {
        var w = sim.World;
        var g = GoodsCatalog.Get(good);
        return w.Stacks.Total(Enumerable.Range(0, w.Terrain.FieldCount), x => x == g)
            + w.Village.Members.Where(m => m.Carried == g).Sum(m => m.CarriedAmount);
    }

    /// <summary>Lichtung mit fertig gebauter, brennender Feuerstelle; die Förmlinge sind satt.</summary>
    private static (Simulation Sim, FireSystem Fires, FormPlot Plot) BurningFire(ulong seed = 1)
    {
        var sim = Lichtung.Create(seed);
        var plot = Lichtung.PlanFireplace(sim.World)!;
        var fires = sim.Systems.OfType<FireSystem>().First();
        long max = 10L * sim.World.Calendar.TicksPerDay;
        for (long i = 0; i < max && !plot.Complete; i++) sim.Step();
        sim.Step();
        Assert.True(fires.FireOf(plot.Id)!.Lit);
        foreach (var m in sim.World.Village.Members) m.Hunger = 0f;
        return (sim, fires, plot);
    }

    private static void RunHours(Simulation sim, float hours)
    {
        long ticks = (long)(hours / 24f * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++) sim.Step();
    }

    [Fact]
    public void Rezepte_GegartesSaettigtMehr()
    {
        Assert.NotEmpty(RecipeCatalog.Default);
        foreach (var r in RecipeCatalog.Default)
        {
            Assert.True(r.InputGood.IsFood, r.Id);
            Assert.True(r.OutputGood.Cooked, r.Id);
            Assert.False(r.InputGood.Cooked, r.Id);
            Assert.True(r.OutputGood.Nutrition > r.InputGood.Nutrition, $"{r.Id}: Gegartes sättigt nicht mehr");
            Assert.True(r.MinutesPerUnit > 0f);
        }
    }

    [Fact]
    public void Bilanz_ZehnFischWerdenZehnGebrateneUndKostenBrennzeit()
    {
        var (sim, fires, plot) = BurningFire();
        var fire = fires.FireOf(plot.Id)!;
        float fuelBefore = fire.Fuel;
        Assert.Equal(10f, fires.StartCooking(sim.World, plot.Id, Braten, 10f));
        Assert.Equal(0f, Total(sim, "fisch_gegart"));

        RunHours(sim, 1.1f); // 10 × 6 Minuten
        Assert.Equal(0f, fire.Cooking!.Raw, 3);
        Assert.Equal(10f, fire.Cooking.Done, 3);
        Assert.Equal(10f, Total(sim, "fisch_gegart"), 2); // nichts verloren, nichts doppelt (die Förmlinge sind satt)
        Assert.Equal(0f, Total(sim, "fisch"), 3);
        // Brennstoff: Das Feuer musste dafür gut eine Stunde brennen, also etwa 3 Äste
        Assert.InRange(fuelBefore - fire.Fuel, 2.5f, 4f);
        Assert.Contains(sim.World.Village.Chronicle, e => e.Text.Contains("Gebratener Fisch fertig"));
    }

    [Fact]
    public void OhneFlammeGartNichts()
    {
        var (sim, fires, plot) = BurningFire();
        var fire = fires.FireOf(plot.Id)!;
        while (fire.Warm) sim.Step(); // ausgehen lassen
        Assert.Equal(5f, fires.StartCooking(sim.World, plot.Id, Braten, 5f));
        RunHours(sim, 2f);
        Assert.Equal(5f, fire.Cooking!.Raw, 3);
        Assert.Equal(0f, Total(sim, "fisch_gegart"));

        fires.AddFuel(sim.World, plot.Id, 5f);
        RunHours(sim, 1f);
        Assert.Equal(0f, fire.Cooking.Raw, 3);
        Assert.Equal(5f, Total(sim, "fisch_gegart"), 2);
    }

    [Fact]
    public void Topf_HatPlatzFuerZehnUndEinRezeptZurZeit()
    {
        var (sim, fires, plot) = BurningFire();
        Assert.Equal(10f, fires.StartCooking(sim.World, plot.Id, Braten, 25f));
        Assert.Equal(0f, fires.StartCooking(sim.World, plot.Id, Braten, 1f));
        Assert.Equal(0f, fires.StartCooking(sim.World, plot.Id, RecipeCatalog.Get("fladen_backen")!, 3f));
        RunHours(sim, 1.1f);
        Assert.Equal(3f, fires.StartCooking(sim.World, plot.Id, RecipeCatalog.Get("fladen_backen")!, 3f));
    }

    [Fact]
    public void AbrissLaesstRohesRohLiegen()
    {
        var (sim, fires, plot) = BurningFire();
        fires.StartCooking(sim.World, plot.Id, Braten, 10f);
        RunHours(sim, 0.5f); // etwa 5 gebraten
        float roh = fires.FireOf(plot.Id)!.Cooking!.Raw;
        Assert.InRange(roh, 3f, 7f);
        Assert.True(sim.World.Building.RemoveFormPlot(sim.World, plot.Field));
        sim.Step();
        Assert.Equal(roh, Total(sim, "fisch"), 2);
        Assert.Equal(10f, Total(sim, "fisch") + Total(sim, "fisch_gegart"), 2);
    }

    [Fact]
    public void Foermlinge_EssenGegartesZuerst()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int storage = w.Village.StorageFields[0];
        foreach (var id in new[] { "beeren", "korn", "fisch" })
            for (int i = 0; i < w.Terrain.FieldCount; i++) w.Stacks.Take(i, GoodsCatalog.Get(id), 1000);
        w.Stacks.Put(storage, GoodsCatalog.Get("fisch"), 3f);
        w.Stacks.Put(storage, GoodsCatalog.Get("fisch_gegart"), 3f);
        foreach (var m in w.Village.Members) m.Hunger = 0.9f;

        bool ateCooked = false;
        for (long i = 0; i < w.Calendar.TicksPerDay && !ateCooked; i++)
        {
            sim.Step();
            float cooked = Total(sim, "fisch_gegart");
            if (cooked < 2.99f) ateCooked = true;
            if (cooked > 0.01f) Assert.Equal(3f, Total(sim, "fisch"), 3); // Rohes erst, wenn Gegartes weg ist
        }
        Assert.True(ateCooked, "Niemand hat den gebratenen Fisch gegessen");
    }

    [Fact]
    public void GegartesSaettigtJeEinheitMehrAlsRohes()
    {
        // gleiche Menge gegessen: Gebratener Fisch nimmt mehr Hunger als roher
        var raw = GoodsCatalog.Get("fisch");
        var cooked = GoodsCatalog.Get("fisch_gegart");
        Assert.True(cooked.Nutrition / raw.Nutrition >= 1.5f);
    }
}
