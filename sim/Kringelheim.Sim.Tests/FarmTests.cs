using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Tests;

/// <summary>Äcker: Bauplan mit Dringlichkeit, Förmlinge roden, holen Saatgut und säen; das Ökosystem lässt wachsen.</summary>
public class FarmTests
{
    private static Simulation Arrived()
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 1337);
        Run(sim, 2);
        SimulationSetup.Arrive(sim);
        return sim;
    }

    private static void Run(Simulation sim, float days)
    {
        long n = (long)(days * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < n; i++) sim.Step();
    }

    /// <summary>Bekannte Landfelder nahe am Lager, auf denen ein Acker erlaubt ist.</summary>
    private static List<int> FieldsNearStorage(World w, int count)
    {
        var v = w.Village;
        var storage = w.Terrain.CoordOf(v.StorageFields[0]);
        return Enumerable.Range(0, w.Terrain.FieldCount)
            .Where(i => v.Known[i] && !v.Storage[i] && w.Terrain.Layers[i] > 0 && !w.Building.IsBlocked(w.Terrain, i))
            .OrderBy(i => w.Terrain.CoordOf(i).DistanceTo(storage)).ThenBy(i => i)
            .Skip(2).Take(count).ToList();
    }

    [Fact]
    public void Acker_NurImBekanntenGebietUndMitGueltigerArt()
    {
        var sim = Arrived();
        var w = sim.World;
        var v = w.Village;
        int field = FieldsNearStorage(w, 1)[0];
        Assert.Null(v.PlanFarm(w, field, "gibtsnicht"));
        int unknown = Array.FindIndex(v.Known, k => !k);
        Assert.Null(v.PlanFarm(w, unknown, "wildgetreide"));
        Assert.Null(v.PlanFarm(w, v.StorageFields[0], "wildgetreide"));
        var plot = v.PlanFarm(w, field, "wildgetreide", 3);
        Assert.NotNull(plot);
        Assert.Equal(FarmStage.Planned, plot!.Stage);
        v.CycleUrgency(field);
        Assert.Equal(1, plot.Urgency);
        Assert.True(v.RemoveFarm(field));
        Assert.Empty(v.Farms);
    }

    [Fact]
    public void Foermlinge_RodenUndSaeen_UndDerAckerWaechst()
    {
        var sim = Arrived();
        var w = sim.World;
        var v = w.Village;
        var grain = w.Ecology.Plant("wildgetreide")!;
        // Saatgut liegt im Lager, damit der Test nicht von wilden Beständen abhängt
        w.Stacks.Put(v.StorageFields[0], GoodsCatalog.SeedOf(grain.Species), 20f);
        var fields = FieldsNearStorage(w, 3);
        foreach (int f in fields) Assert.NotNull(v.PlanFarm(w, f, "wildgetreide", 3));

        Run(sim, 6);
        Assert.All(fields, f => Assert.Equal(FarmStage.Sown, v.Farms[f].Stage));
        float sown = fields.Average(f => grain.Density[f]);
        // nur die angebaute Art wächst auf dem Acker
        foreach (var pop in w.Ecology.Plants)
            if (pop != grain) Assert.All(fields, f => Assert.True(pop.Density[f] < 0.01f)); // was zwischen zwei Pflegegängen keimt

        Run(sim, 4);
        Assert.True(fields.Average(f => grain.Density[f]) > sown, "Die Saat sollte wachsen.");
    }

    [Fact]
    public void OhneSaatgut_WartetDerAcker()
    {
        var sim = Arrived();
        var w = sim.World;
        var v = w.Village;
        var grain = w.Ecology.Plant("wildgetreide")!;
        Array.Clear(grain.Density); // nirgends wildes Getreide
        int field = FieldsNearStorage(w, 1)[0];
        v.PlanFarm(w, field, "wildgetreide", 3);
        Run(sim, 5);
        var plot = v.Farms[field];
        Assert.Equal(FarmStage.Tilled, plot.Stage);
        Assert.False(plot.NeedsWork(w.Tick) && plot.NoSeedUntil < 0);
        Assert.All(v.Members, m => Assert.True(m.Alive));
    }
}
