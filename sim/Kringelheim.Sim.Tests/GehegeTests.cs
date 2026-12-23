using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Gehege und Nutztiere (ADR 0026): der Zaun hält, Förmlinge fangen, führen und versorgen.</summary>
public class GehegeTests
{
    private static int Near(World w, int distance = 2) => Enumerable.Range(0, w.Terrain.FieldCount)
        .Where(i => w.Terrain.CoordOf(i).DistanceTo(w.Terrain.CoordOf(w.Village.StorageFields[0])) == distance && w.Building.CanPlanForms(w, i)).First();

    private static Spot BuildPen(World w, int field, float radius = 1.35f) =>
        Assert.Single(w.Building.CommitCraft(w, field, new[] { field }, SpotFinderTests.Fence(1, 0, 0, radius))!.Spots);

    private static Creature Put(Simulation sim, string species, int field, bool? female = null)
    {
        var s = CreatureCatalog.DefaultAnimals().First(a => a.Id == species);
        Creature c;
        do c = sim.Creatures!.Spawn(sim.World, s, field, s.Maturity + 5f); while (female != null && c.Female != female);
        sim.World.Creatures.All.Add(c);
        return c;
    }

    private static bool RunUntil(Simulation sim, float maxHours, Func<bool> done)
    {
        long ticks = (long)(maxHours / 24f * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++) { sim.Step(); if (done()) return true; }
        return false;
    }

    private static Foermling Bero(World w) => w.Village.Members.First(m => !m.IsPlayer);

    [Fact]
    public void GeschlossenerZaun_FaengtTiereDarin_UndSieBleiben()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int field = Near(w);
        var hare = Put(sim, "feldhase", field);
        var pen = BuildPen(w, field);
        Assert.Same(pen, hare.Pen);
        Assert.False(RunUntil(sim, 48f, () => hare.Field != field || !hare.Alive), "der Hase ist weg");
    }

    [Fact]
    public void ZaunSperrtTiereAus_AberNichtFoermlinge()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int field = Near(w);
        int outside = Enumerable.Range(0, 6).Select(d => w.Terrain.NeighborIndices[field * 6 + d]).First(j => j >= 0);
        var wolf = Put(sim, "wolf", outside);
        Assert.True(sim.Creatures!.CanEnter(w, wolf, outside, field));
        BuildPen(w, field);
        Assert.False(sim.Creatures.CanEnter(w, wolf, outside, field));
        Assert.True(sim.Creatures.CanEnter(w, Bero(w), outside, field));
    }

    [Fact]
    public void Foermling_FaengtSchwein_BringtEsHinein_UndVersorgtEs()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        foreach (var g in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, g.Good.Id, 0);
        int field = Near(w);
        var pen = BuildPen(w, field);
        var pig = Put(sim, "wildschwein", Near(w, 4));
        Assert.True(RunUntil(sim, 72f, () => pig.Pen == pen), $"nach drei Tagen kein Schwein im Gehege: {Bero(w).Action}, Schwein lebt {pig.Alive}");
        Assert.True(Bero(w).Joy > 0.2f);
        Assert.Equal(FunKind.Penned, Bero(w).LastFun);
        Assert.True(RunUntil(sim, 24f, () => pen.Trough > 1f), "niemand versorgt es");
        Assert.False(RunUntil(sim, 24f * 6f, () => !pig.Alive), "das Schwein ist verhungert");
        Assert.Equal(field, pig.Field);
    }

    [Fact]
    public void OhneGehege_OderWennEsVollIst_FaengtNiemand()
    {
        void Never(Action<Simulation> setup)
        {
            var sim = Lichtung.Create(1);
            var w = sim.World;
            foreach (var g in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, g.Good.Id, 0);
            setup(sim);
            Put(sim, "wildschwein", Near(w, 4));
            Assert.False(RunUntil(sim, 24f, () => Bero(w).Action == ActionKind.Catch));
        }
        Never(_ => { });
        Never(sim =>
        {
            Put(sim, "wildschwein", Near(sim.World));
            Put(sim, "feldhase", Near(sim.World));
            Put(sim, "ente", Near(sim.World));
            var pen = BuildPen(sim.World, Near(sim.World));
            Assert.Equal(2, pen.Herd.Count); // für die Ente ist kein Platz mehr
            Assert.True(pen.Room < Spot.MinRoom);
            pen.Trough = 99f;
        });
    }

    [Fact]
    public void WirdDerZaunGeoeffnet_LaufenSieDavon_WirdErNurGroesser_BleibenSie()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int field = Near(w);
        var hare = Put(sim, "feldhase", field);
        var pen = BuildPen(w, field);
        Assert.Same(pen, BuildPen(w, field, 1.45f));
        Assert.Same(pen, hare.Pen);
        w.Building.CommitCraft(w, field, new[] { field }, SpotFinderTests.Fence(1, 0, 0, 1.45f, open: 2));
        Assert.Null(hare.Pen);
        Assert.True(sim.Creatures!.CanEnter(w, hare, Enumerable.Range(0, 6).Select(d => w.Terrain.NeighborIndices[field * 6 + d]).First(j => j >= 0), field));
    }

    [Fact]
    public void Paar_BekommtNachwuchs_ImGehege_AberNurBisEsVollIst()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int field = Near(w);
        sim.Creatures!.BreedingEnabled = true; // die Lichtung hält sie sonst aus
        Put(sim, "feldhase", field, true);
        Put(sim, "feldhase", field, false);
        var pen = BuildPen(w, field);
        Assert.Equal(2, pen.Herd.Count);
        Assert.True(RunUntil(sim, 24f * 40f, () => { pen.Trough = 1f; return pen.Herd.Count > 2; }), $"kein Nachwuchs: {string.Join(", ", pen.Herd.Select(c => $"{c.Female} {c.IsAdult} {c.PregnantDays} {c.Hunger} {c.Thirst} {c.FatherlessCooldown}"))}, Platz {pen.Room}");
        Assert.All(pen.Herd, c => Assert.Equal(field, c.Field));
    }
}
