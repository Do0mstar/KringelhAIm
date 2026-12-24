using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Das Lager zieht um, wenn es unter Wasser steht (ADR 0030), und die Ankunft meidet Flussebenen.</summary>
public class LagerumzugTests
{
    private static int Distance(World w, int a, int b) => w.Terrain.CoordOf(a).DistanceTo(w.Terrain.CoordOf(b));

    /// <summary>Hochwasser rund um das Lager; auf der Lichtung rechnet das Wasser nicht, es bleibt also stehen.</summary>
    private static void Flood(World w, int center, int radius, float depth)
    {
        for (int i = 0; i < w.Terrain.FieldCount; i++)
            if (Distance(w, i, center) <= radius && w.Terrain.Layers[i] >= w.Terrain.Layers[center]) w.Ecology.WaterDepth[i] = depth;
    }

    private static void Run(Simulation sim, float days)
    {
        long ticks = (long)(days * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++) sim.Step();
    }

    private static int Fireplace(World w, int home, int distance)
    {
        int field = Enumerable.Range(0, w.Terrain.FieldCount).First(i => Distance(w, i, home) == distance && w.Building.CanPlanForms(w, i));
        w.Building.CommitCraft(w, field, new[] { field }, SpotFinderTests.Ring(1, 0, 0));
        return field;
    }

    [Fact]
    public void LagerUnterWasser_ZiehtZurFeuerstelle_UndSieHolenDieVorraeteNach()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int home = w.Village.StorageFields[0];
        Flood(w, home, 2, 0.25f);
        int fire = Fireplace(w, home, 5);
        Run(sim, 0.5f);
        int camp = Assert.Single(w.Village.StorageFields);
        Assert.True(Distance(w, camp, fire) is > 0 and <= 2, $"Lager {Distance(w, camp, fire)} Felder vom Feuer");
        Assert.True(w.Ecology.WaterDepth[camp] < 0.02f);
        Assert.Equal(home, Assert.Single(w.Village.LeftCamps).Field);
        Assert.Contains(w.Village.Chronicle, c => c.Text.Contains("unter Wasser"));
        Run(sim, 3f);
        Assert.True(w.Stacks.Total(new[] { camp }, g => g.IsFood) > 30f, "niemand holt das Essen nach");
        Assert.Equal(2, w.Village.Members.Count);
    }

    [Fact]
    public void OhneFeuerstelle_ZiehenSieAufsTrockene_UndSpaeterZumNeuenFeuer()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int home = w.Village.StorageFields[0];
        Flood(w, home, 2, 0.4f); // zu tief zum Waten: Wer darin steht, muss trotzdem herauskommen
        Run(sim, 0.5f);
        int camp = Assert.Single(w.Village.StorageFields);
        Assert.NotEqual(home, camp);
        Assert.True(w.Ecology.WaterDepth[camp] < 0.02f);
        Assert.Equal(camp, w.Village.MakeshiftCamp);
        int fire = Enumerable.Range(0, w.Terrain.FieldCount).First(i => Distance(w, i, camp) == 7 && w.Village.IsKnown(i) && w.Building.CanPlanForms(w, i));
        var site = w.Building.CommitCraft(w, fire, new[] { fire }, SpotFinderTests.Ring(1, 0, 0))!;
        CreatureSystem.Remember(w, w.Village.Player!, site); // wie im Spiel: Der Baumeister kennt sein Feuer
        Run(sim, 0.2f);
        Assert.True(Distance(w, Assert.Single(w.Village.StorageFields), fire) <= 2);
        Assert.Equal(-1, w.Village.MakeshiftCamp);
    }

    [Fact]
    public void TrockenesLager_BleibtAuchMitZweitemFeuer()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int home = w.Village.StorageFields[0];
        Fireplace(w, home, 6);
        Run(sim, 1f);
        Assert.Equal(home, Assert.Single(w.Village.StorageFields));
        Flood(w, home, 0, 0.05f); // Pfütze
        Run(sim, 0.5f);
        Assert.Equal(home, Assert.Single(w.Village.StorageFields));
    }

    [Fact]
    public void AnderesTrockenesLagerInSicht_DasNasseWirdAufgegeben()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int home = w.Village.StorageFields[0];
        int other = Enumerable.Range(0, w.Terrain.FieldCount).First(i => Distance(w, i, home) == 3 && w.Building.CanPlanForms(w, i));
        Assert.True(w.Village.SetStorage(w.Terrain, other, true));
        Flood(w, home, 1, 0.2f);
        Run(sim, 0.5f);
        Assert.Equal(other, Assert.Single(w.Village.StorageFields));
    }

    [Fact]
    public void Ankunft_LiegtUeberDemFluss_AuchWennEsNochNieHochwasserGab()
    {
        var sim = SimulationSetup.CreateStandard(192, 128, 1337, migration: false);
        var w = sim.World;
        Array.Clear(w.Ecology.FloodFrequency);
        for (ulong k = 1; k <= 5; k++)
        {
            int field = Arrival.ChooseField(w, sim.Creatures!, new SimRandom(k));
            Assert.True(Arrival.AboveValley(w, field), $"Ankunft in der Flussebene {field}");
            Assert.Contains(w.Terrain.CoordOf(field).Spiral(6), h => w.Terrain.InBounds(h) && h.ToOffset() is var (c, r)
                && w.Terrain.Layers[r * w.Terrain.Width + c] > TerrainGrid.WaterLayer && w.Ecology.WaterDepth[r * w.Terrain.Width + c] >= Arrival.LastingDepth);
        }
    }
}
