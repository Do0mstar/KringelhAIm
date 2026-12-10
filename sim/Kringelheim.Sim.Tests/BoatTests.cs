using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Boote (ADR 0015): am Ufer planen, aus Holz bauen, damit hinausfahren und fischen.</summary>
public class BoatTests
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

    /// <summary>Das Uferfeld (am Meer) am nächsten beim Lager; Gebiet drumherum wird bekannt.</summary>
    private static int ShoreNearStorage(World w)
    {
        var t = w.Terrain;
        var store = t.CoordOf(w.Village.StorageFields[0]);
        int dock = Enumerable.Range(0, t.FieldCount)
            .Where(i => Boat.IsShore(w, i) && Enumerable.Range(0, 6).Any(d => t.NeighborIndices[i * 6 + d] is var j && j >= 0 && t.Layers[j] <= TerrainGrid.WaterLayer))
            .OrderBy(i => t.CoordOf(i).DistanceTo(store)).First();
        w.Village.Reveal(t, dock, 12);
        return dock;
    }

    [Fact]
    public void Boot_NurAmUferMitTiefemWasser()
    {
        var sim = Arrived();
        var w = sim.World;
        int dock = ShoreNearStorage(w);
        Assert.NotNull(w.Village.PlanBoat(w, dock));
        Assert.Null(w.Village.PlanBoat(w, dock)); // dort liegt schon eins
        int inland = w.Village.StorageFields[0];
        Assert.False(Boat.IsShore(w, inland) && w.Village.PlanBoat(w, inland) != null);
        Assert.True(w.Village.RemoveBoat(w, dock));
        Assert.Empty(w.Village.Boats);
    }

    [Fact]
    public void Foermlinge_BauenEinBootAusHolz()
    {
        var sim = Arrived();
        var w = sim.World;
        int dock = ShoreNearStorage(w);
        w.Stacks.Put(dock, GoodsCatalog.Get("holz"), 10);
        var boat = w.Village.PlanBoat(w, dock, 3)!;
        Run(sim, 3);
        Assert.Equal(BoatStage.Built, boat.Stage);
        Assert.True(boat.IsFree || boat.UserId >= 0);
    }

    [Fact]
    public void Foermlinge_FahrenMitDemBootHinausUndFischen()
    {
        var sim = Arrived();
        var w = sim.World;
        var t = w.Terrain;
        int dock = ShoreNearStorage(w);
        var boat = w.Village.PlanBoat(w, dock, 3)!;
        boat.Stage = BoatStage.Built;
        // Lager leer: es lohnt sich, Nahrung zu holen
        foreach (var s in w.Stacks.All.Where(s => s.Good.IsFood).ToList()) w.Stacks.Take(s.Field, s.Good, s.Amount);
        // Fische nur draußen auf dem Wasser, nicht vom Ufer aus zu erreichen
        bool Offshore(int i) => Boat.IsWater(w, i) && Enumerable.Range(0, 6).All(d => t.NeighborIndices[i * 6 + d] is var j && (j < 0 || Boat.IsWater(w, j)));
        foreach (var pop in w.Ecology.Fish)
            for (int i = 0; i < t.FieldCount; i++)
                pop.Density[i] = pop.Species.Id == "hering" && t.Layers[i] <= TerrainGrid.WaterLayer && Offshore(i) ? 0.9f : 0f;

        bool rowedOut = false;
        float caught = 0f;
        long n = 3 * w.Calendar.TicksPerDay;
        for (long k = 0; k < n; k++)
        {
            sim.Step();
            foreach (var m in w.Village.Members.Where(m => m.Boat != null))
            {
                rowedOut |= t.Layers[m.Field] <= TerrainGrid.WaterLayer;
                if (m.Carried?.Id == "fisch") caught = Math.Max(caught, m.CarriedAmount);
            }
        }
        Assert.True(rowedOut, "niemand ist mit dem Boot hinausgefahren");
        Assert.True(caught > 0.5f, "kein Fisch gefangen");
        Assert.All(w.Village.Members.Where(m => m.Boat == null), m => Assert.True(t.Layers[m.Field] > TerrainGrid.WaterLayer));
    }
}
