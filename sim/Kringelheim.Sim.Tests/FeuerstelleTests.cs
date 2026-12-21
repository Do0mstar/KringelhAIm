using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>M1 Schritt 3: Gebäudetyp Feuerstelle mit Bauregeln, gebaut von Förmlingen mit Material aus der Welt.</summary>
public class FeuerstelleTests
{
    private static BuildMaterial Stone => MaterialCatalog.Get("feldstein")!;
    private static BuildMaterial Branches => MaterialCatalog.Get("aeste")!;
    private static BuildingType Fireplace => BuildingTypeCatalog.Get("feuerstelle")!;

    private static readonly (int I, int J)[] RingCells = { (-2, -1), (-2, 0), (-1, 1), (0, 1), (1, 0), (1, -1), (0, -2), (-1, -2) };

    private static (Simulation Sim, FormPlot Plot) NewFireplace(ulong seed = 1)
    {
        var sim = Lichtung.Create(seed);
        var w = sim.World;
        var plot = w.Building.PlanForms(w, w.Village.StorageFields[0] + 2, Fireplace) ?? throw new InvalidOperationException("Feld taugt nicht");
        return (sim, plot);
    }

    private static void Ring(FormPlot plot, int count = 8)
    {
        foreach (var (i, j) in RingCells.Take(count)) Assert.NotNull(plot.Add(ShapeKind.Box, (i, j), (i, j), 1, Stone));
    }

    [Fact]
    public void Feuerstelle_IstAlsDatenDa()
    {
        Assert.Equal("Feuerstelle", Fireplace.Name);
        Assert.Equal(1, Fireplace.Fields);
        Assert.Equal("feldstein", Fireplace.Ring!.Material);
        Assert.Equal(5, Fireplace.Ring.MinBlocks);
        Assert.True(Fireplace.MaxVolume > Fireplace.MinVolume);
    }

    [Fact]
    public void Regeln_SteinringMitBrennholz_IstErfuellt()
    {
        var (_, plot) = NewFireplace();
        Assert.False(plot.RulesOk);
        Ring(plot);
        var rules = plot.Rules();
        Assert.True(rules[0].Ok, rules[0].Text);    // Ring
        Assert.False(rules[1].Ok);                  // noch kein Brennholz
        Assert.False(plot.FinishPlanning());
        plot.Add(ShapeKind.Cylinder, (-1, -1), (0, 0), 2, Branches);
        Assert.All(plot.Rules(), r => Assert.True(r.Ok, r.Text));
        Assert.True(plot.FinishPlanning());
        Assert.True(plot.Planned);
    }

    [Fact]
    public void Regeln_ZuWenigeSteine_SteinInDerMitte_ZuViel_SindNichtErfuellt()
    {
        var (_, few) = NewFireplace();
        Ring(few, 4);
        Assert.False(few.Rules()[0].Ok);
        Assert.Contains("4 da", few.Rules()[0].Text);

        // Reihe statt Ring: fünf Steine, aber keine freie Mitte
        var (_, half) = NewFireplace(2);
        for (int j = -2; j <= 2; j++) half.Add(ShapeKind.Box, (-2, j), (-2, j), 1, Stone);
        Assert.Equal(5, half.Shapes.Count);
        Assert.False(half.Rules()[0].Ok);

        // Stein mitten im Ring: Die Mitte ist nicht frei
        var (_, full) = NewFireplace(3);
        Ring(full);
        full.Add(ShapeKind.Box, (-1, -1), (0, 0), 1, Stone);
        Assert.False(full.Rules()[0].Ok);

        // Zu viel Volumen: aus der Feuerstelle wird eine Mauer
        var (_, wall) = NewFireplace(4);
        Ring(wall);
        wall.Add(ShapeKind.Cylinder, (-1, -1), (0, 0), 2, Branches);
        foreach (var (i, j) in RingCells) wall.Add(ShapeKind.Box, (i, j), (i, j), 3, Stone);
        Assert.False(wall.Rules()[2].Ok);
        Assert.False(wall.RulesOk);
    }

    /// <summary>Lichtung ohne Fundorte: Feldsteine und Äste gibt es nur aus dem Lager, so lässt sich jede Einheit zählen.</summary>
    private static (Simulation Sim, FormPlot Plot) CountableFireplace(ulong seed)
    {
        var (sim, plot) = NewFireplace(seed);
        var w = sim.World;
        foreach (var goal in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, goal.Good.Id, 0);
        Array.Fill(w.Ecology.Moisture, 0.9f);
        Array.Clear(w.Ecology.WaterDepth);
        foreach (var pop in w.Ecology.Plants)
            if (pop.Species.Stratum == Oekosystem.Stratum.Canopy) Array.Clear(pop.Density);
        // lose Stapel aus dem Teststand weg, dafür genau das Nötige ins Lager
        foreach (var id in new[] { "aeste", "feldstein" })
            for (int i = 0; i < w.Terrain.FieldCount; i++) w.Stacks.Take(i, GoodsCatalog.Get(id), 1000);
        Ring(plot);
        plot.Add(ShapeKind.Cylinder, (-1, -1), (0, 0), 2, Branches);
        int storage = w.Village.StorageFields[0];
        w.Stacks.Put(storage, GoodsCatalog.Get("feldstein"), plot.Shapes.Where(s => s.Material == Stone).Sum(s => s.Cost));
        w.Stacks.Put(storage, GoodsCatalog.Get("aeste"), plot.Shapes.Where(s => s.Material == Branches).Sum(s => s.Cost));
        return (sim, plot);
    }

    /// <summary>Alles von einem Gut in der Welt: Stapel, Hände der Förmlinge und was schon an den Blöcken liegt.</summary>
    private static float Count(World w, FormPlot plot, string good)
    {
        var g = GoodsCatalog.Get(good);
        float total = w.Stacks.Total(Enumerable.Range(0, w.Terrain.FieldCount), x => x == g);
        total += w.Village.Members.Where(m => m.Carried == g).Sum(m => m.CarriedAmount);
        total += plot.Shapes.Where(s => s.Material.Good == good).Sum(s => s.Delivered);
        return total;
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    public void Foermlinge_BauenDieFeuerstelle_MitMaterialAusDemLager_OhneDoppeltenVerbrauch(ulong seed)
    {
        var (sim, plot) = CountableFireplace(seed);
        var w = sim.World;
        float stones = Count(w, plot, "feldstein"), branches = Count(w, plot, "aeste");
        Assert.Equal(8f, stones);
        Assert.Equal(19f, branches);

        // Ohne „Fertig planen“ rührt niemand den Bauraum an
        for (int i = 0; i < w.Calendar.TicksPerDay / 4; i++) sim.Step();
        Assert.All(plot.Shapes, s => Assert.Equal(0f, s.Delivered));

        Assert.True(plot.FinishPlanning());
        long day = w.Calendar.TicksPerDay;
        bool interrupted = false;
        for (long i = 0; i < 4 * day && !plot.Complete; i++)
        {
            sim.Step();
            // mitten im Bau unterbrechen: wieder öffnen, eine Weile ruhen lassen, dann weiter
            if (!interrupted && plot.Shapes.Count(s => s.Built) >= 3)
            {
                interrupted = true;
                plot.Reopen();
                for (long k = 0; k < day / 3; k++) sim.Step();
                Assert.True(plot.FinishPlanning());
            }
            if (i % 20 == 0)
            {
                Assert.Equal(stones, Count(w, plot, "feldstein"), 3);
                Assert.Equal(branches, Count(w, plot, "aeste"), 3);
                Assert.All(plot.Shapes, s => Assert.True(s.Delivered <= s.Cost + 0.01f));
            }
        }
        Assert.True(interrupted);
        Assert.True(plot.Complete, $"nach 4 Tagen erst {plot.Shapes.Count(s => s.Built)} von {plot.Shapes.Count} Blöcken gebaut");
        Assert.Equal(stones, Count(w, plot, "feldstein"), 3);
        Assert.Equal(branches, Count(w, plot, "aeste"), 3);
        Assert.All(plot.Shapes, s => Assert.Equal(s.Cost, s.Delivered, 3));
        Assert.Single(w.Building.Completed("feuerstelle"));
        Assert.Contains(w.Village.Chronicle, e => e.Text.Contains("Feuerstelle ist fertig"));
    }

    [Fact]
    public void Feuerstelle_GiltErstNachErfuelltenRegeln()
    {
        var (sim, plot) = NewFireplace();
        Ring(plot); // ohne Brennholz
        Assert.False(plot.FinishPlanning());
        for (int i = 0; i < sim.World.Calendar.TicksPerDay; i++) sim.Step();
        Assert.Empty(sim.World.Building.Completed("feuerstelle"));
        Assert.All(plot.Shapes, s => Assert.False(s.Built));
    }

    [Fact]
    public void BlockZuruecknehmen_LegtSeinMaterialAlsStapelHin()
    {
        var (sim, plot) = NewFireplace();
        var w = sim.World;
        Ring(plot);
        var stone = plot.Shapes[0];
        stone.Delivered = 1f;
        float before = w.Stacks.Total(new[] { plot.Field }, g => g.Id == "feldstein");
        Assert.True(w.Building.RemoveForm(w, plot, stone.Id));
        Assert.Equal(before + 1f, w.Stacks.Total(new[] { plot.Field }, g => g.Id == "feldstein"), 3);
    }
}
