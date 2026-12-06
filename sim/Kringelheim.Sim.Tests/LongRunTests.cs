using Kringelheim.Sim.Core;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Langzeitlauf ohne Bildschirm: Grundlage für messbares Balancing.</summary>
public class LongRunTests
{
    private static readonly LongRunOptions Small = new(Width: 32, Height: 32, Seed: 5, Years: 1);

    [Fact]
    public void Langzeitlauf_IstDeterministisch()
    {
        var a = LongRun.Run(Small);
        var b = LongRun.Run(Small);
        Assert.Equal(a.Species.Select(s => (s.Min, s.Max, s.End, s.Births)), b.Species.Select(s => (s.Min, s.Max, s.End, s.Births)));
        Assert.Equal(a.Plants.Select(p => p.End), b.Plants.Select(p => p.End));
    }

    [Fact]
    public void Langzeitlauf_ErfasstAlleArtenUndEinJahr()
    {
        var r = LongRun.Run(Small with { Migration = false, MeasureTimings = true });
        Assert.Equal(CreatureCatalog.DefaultAnimals().Count, r.Species.Count);
        Assert.NotEmpty(r.Plants);
        Assert.Equal(r.Options.Years * (long)new Calendar().TicksPerYear, r.Ticks);
        Assert.Equal(0, r.Arrivals); // ohne Zuwanderung kommt niemand vom Festland
        Assert.NotEmpty(r.Timings);
        foreach (var s in r.Species) Assert.InRange(s.Min, 0, s.Max);
    }

    [Fact]
    public void OhneZuwanderung_FehltDasSystem_SonstBleibtAllesGleich()
    {
        var with = SimulationSetup.CreateStandard(24, 24, 9);
        var without = SimulationSetup.CreateStandard(24, 24, 9, migration: false);
        Assert.Contains(with.Systems, s => s is MigrationSystem);
        Assert.DoesNotContain(without.Systems, s => s is MigrationSystem);
        // Gleiche Startwelt: das Abschalten verschiebt keine anderen Zufallsfolgen
        Assert.Equal(with.World.Checksum(), without.World.Checksum());
        Assert.Equal(with.World.Creatures.All.Count, without.World.Creatures.All.Count);
    }
}
