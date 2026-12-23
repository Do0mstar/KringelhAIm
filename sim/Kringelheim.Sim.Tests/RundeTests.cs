using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Plan Beziehungen, Schritt 1: zusammensitzen, Blick, Tagtraum.</summary>
public class RundeTests
{
    private static List<Foermling> Seated(World w) => w.Village.Members.Where(m => m.Alive && m.Seat >= 0).ToList();

    private static void RunHours(Simulation sim, float hours, Action? each = null)
    {
        for (long i = (long)(hours / 24f * sim.World.Calendar.TicksPerDay); i > 0; i--) { sim.Step(); each?.Invoke(); }
    }

    [Fact]
    public void Abends_SitzenAlleFuenfImKreis_OhneSichZuUeberlappen()
    {
        var (sim, fire) = Runde.Create(1);
        var w = sim.World;
        int most = 0;
        RunHours(sim, 5f, () =>
        {
            var s = Seated(w);
            most = Math.Max(most, s.Count);
            for (int a = 0; a < s.Count; a++)
                for (int b = a + 1; b < s.Count; b++)
                    Assert.True(Vector3.Distance(FireSeats.Position(w, fire, s[a].Seat), FireSeats.Position(w, fire, s[b].Seat)) >= FireSeats.Width);
        });
        Assert.Equal(5, most);
    }

    [Fact]
    public void Plaetze_UeberlappenAuchBeiKleinemRingNicht()
    {
        var (sim, fire) = Runde.Create(1);
        var at = Enumerable.Range(0, FireSeats.Count).Select(i => FireSeats.Position(sim.World, fire, i)).ToList();
        for (int a = 0; a < at.Count; a++)
            for (int b = a + 1; b < at.Count; b++) Assert.True(Vector3.Distance(at[a], at[b]) >= FireSeats.Width, $"{a} und {b}");
    }

    [Fact]
    public void WerSitzt_BehaeltSeinenPlatz_BisErGeht()
    {
        var (sim, _) = Runde.Create(1);
        var last = new Dictionary<int, int>();
        RunHours(sim, 5f, () =>
        {
            foreach (var m in sim.World.Village.Members)
            {
                if (m.Seat >= 0 && last.TryGetValue(m.Id, out int before) && before >= 0) Assert.Equal(before, m.Seat);
                if (m.Seat >= 0) Assert.Equal(ActionKind.Warm, m.Action);
                last[m.Id] = m.Seat;
            }
        });
    }

    [Fact]
    public void SieSchauenZumFeuer_Zueinander_UndTraeumen()
    {
        var (sim, _) = Runde.Create(1);
        var seen = new HashSet<GazeKind>();
        RunHours(sim, 5f, () =>
        {
            foreach (var m in Seated(sim.World))
            {
                seen.Add(m.Gaze.Kind);
                if (m.Gaze.Kind == GazeKind.Person) Assert.NotEqual(m.Id, m.Gaze.Target);
            }
        });
        Assert.Superset(new HashSet<GazeKind> { GazeKind.Fire, GazeKind.Person, GazeKind.Dream }, seen);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WerDazukommt_WirdAngeschaut_AberNichtVonTraeumern(bool dreams)
    {
        var (sim, _) = Runde.Create(1);
        var w = sim.World;
        while (Seated(w).Count == 0) sim.Step();
        var first = Seated(w)[0];
        while (Seated(w).Count == 1)
        {
            // festhalten, was er gerade tut, bis der Nächste kommt
            first.Gaze = new Gaze(dreams ? GazeKind.Dream : GazeKind.Fire);
            first.GazeUntil = w.Tick + 3;
            sim.Step();
        }
        // es können auch zwei im selben Moment kommen
        var came = Seated(w).Where(m => m != first).Select(m => m.Id).ToHashSet();
        if (!dreams) { Assert.Equal(GazeKind.Person, first.Gaze.Kind); Assert.Contains(first.Gaze.Target, came); return; }
        Assert.Equal(GazeKind.Dream, first.Gaze.Kind);
        for (int i = 0; i < 5 && first.Gaze.Kind == GazeKind.Dream; i++) sim.Step();
        Assert.Equal(GazeKind.Person, first.Gaze.Kind);
        Assert.NotEqual(first.Id, first.Gaze.Target);
        Assert.Equal(new Picture(Sign.Question, first.Gaze.Target), first.Picture);
    }

    [Fact]
    public void ImWasser_SitztNiemand()
    {
        var (sim, fire) = Runde.Create(1);
        var w = sim.World;
        for (int i = 0; i < FireSeats.Count; i++) Assert.True(FireSeats.Free(w, fire, i), $"Platz {i}");
        Array.Fill(w.Ecology.WaterDepth, 0.3f);
        Assert.False(FireSeats.Free(w, fire, 0));
    }

    [Fact]
    public void AnFreiGebauterFeuerstelle_StoertDerEigeneRingNicht_AberEinPfahlImWeg()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int field = w.Village.StorageFields[0] - 2 * Lichtung.Size + 1;
        var parts = SpotFinderTests.Ring(1, 0, 0);
        var site = w.Building.CommitCraft(w, field, new[] { field }, parts)!;
        sim.Step();
        var fire = sim.Creatures!.Fires!.FireOfSpot(site.Spots.Single().Id)!;
        Assert.All(Enumerable.Range(0, FireSeats.FirstRow), i => Assert.True(FireSeats.Free(w, fire, i), $"Platz {i}"));

        var at = FireSeats.Position(w, fire, 2);
        parts.Add(CraftPart.Stick(99, at, at + new Vector3(0, 1f, 0)));
        site = w.Building.CommitCraft(w, field, new[] { field }, parts)!;
        sim.Step();
        fire = sim.Creatures.Fires.FireOfSpot(site.Spots.Single().Id)!;
        Assert.False(FireSeats.Free(w, fire, 2));
        Assert.True(FireSeats.Free(w, fire, 5));
    }

    [Fact]
    public void Runde_IstDeterministisch()
    {
        ulong Stand(ulong seed) { var (sim, _) = Runde.Create(seed); RunHours(sim, 4f); return Lichtung.Checksum(sim.World); }
        Assert.Equal(Stand(3), Stand(3));
    }
}
