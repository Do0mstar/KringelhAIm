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

    /// <summary>
    /// Das Uferfeld am Meer, das die Förmlinge vom Lager aus zu Fuß am schnellsten erreichen (Breitensuche über
    /// begehbares Land; Bäche über 30 cm können sie nicht durchwaten). Das Gebiet drumherum wird bekannt.
    /// </summary>
    private static int ShoreNearStorage(World w)
    {
        var t = w.Terrain;
        int start = w.Village.StorageFields[0];
        var seen = new HashSet<int> { start };
        var queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            if (Boat.IsShore(w, i) && Enumerable.Range(0, 6).Any(d => t.NeighborIndices[i * 6 + d] is var j && j >= 0 && t.Layers[j] <= TerrainGrid.WaterLayer))
            {
                w.Village.Reveal(t, i, 12);
                return i;
            }
            for (int d = 0; d < 6; d++)
            {
                int j = t.NeighborIndices[i * 6 + d];
                if (j < 0 || t.Layers[j] <= TerrainGrid.WaterLayer || w.Ecology.WaterDepth[j] > 0.25f) continue;
                if (Math.Abs(t.Layers[j] - t.Layers[i]) > 2 || !seen.Add(j)) continue;
                queue.Enqueue(j);
            }
        }
        throw new InvalidOperationException("Kein erreichbares Ufer.");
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
        Run(sim, 4); // seit Phase 4 (Geruch) laufen die Zufallsfolgen anders: am 4. Tag fertig statt am 3.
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
        // Lager leer und keine Beeren oder Körner in der Gegend: Nahrung gibt es nur draußen auf dem Wasser
        foreach (var s in w.Stacks.All.Where(s => s.Good.IsFood).ToList()) w.Stacks.Take(s.Field, s.Good, s.Amount);
        foreach (var id in new[] { "beerenstrauch", "wildgetreide" })
            System.Array.Clear(w.Ecology.Plant(id)!.Density);
        // und keine Tiere zum Jagen (sonst hängt der Test davon ab, ob zufällig Wild vorbeikommt)
        w.Creatures.All.RemoveAll(c => c is not Kringelheim.Sim.Dorf.Foermling);
        w.Creatures.RebuildIndex();
        // Fische nur draußen auf dem Wasser, nicht vom Ufer aus zu erreichen
        bool Offshore(int i) => Boat.IsWater(w, i) && Enumerable.Range(0, 6).All(d => t.NeighborIndices[i * 6 + d] is var j && (j < 0 || Boat.IsWater(w, j)));
        foreach (var pop in w.Ecology.Fish)
            for (int i = 0; i < t.FieldCount; i++)
                pop.Density[i] = pop.Species.Id == "hering" && t.Layers[i] <= TerrainGrid.WaterLayer && Offshore(i) ? 0.9f : 0f;

        bool rowedOut = false;
        float caught = 0f;
        // Bis zu 12 Tage Zeit: wann der Hunger groß genug zum Hinausfahren ist, hängt vom Zufall ab (ohne Tagesrhythmus
        // 3–4 Tage; seit ADR 0022 schlafen Förmlinge nachts und verbrauchen dabei weniger). Sobald gefangen, fertig.
        long n = 12 * w.Calendar.TicksPerDay;
        for (long k = 0; k < n; k++)
        {
            sim.Step();
            foreach (var m in w.Village.Members.Where(m => m.Boat != null))
            {
                rowedOut |= t.Layers[m.Field] <= TerrainGrid.WaterLayer;
                if (m.Carried?.Id == "fisch") caught = Math.Max(caught, m.CarriedAmount);
            }
            if (rowedOut && caught > 0.5f) break;
        }
        Assert.True(rowedOut, "niemand ist mit dem Boot hinausgefahren");
        Assert.True(caught > 0.5f, "kein Fisch gefangen");
        Assert.All(w.Village.Members.Where(m => m.Boat == null), m => Assert.True(t.Layers[m.Field] > TerrainGrid.WaterLayer));
    }
}
