using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>Abtastung der Kurven und Ausdünnen bei voller Kapazität.</summary>
public class StatisticsTests
{
    /// <summary>Lässt die Welt um die angegebene Zahl von Ticks laufen und misst dabei mit.</summary>
    private static void Advance(World world, Statistics statistics, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            statistics.Tick(world);
            world.Tick++;
        }
    }

    private static long[] SampledTicks(Statistics statistics) => statistics.Samples.Select(s => s.Tick).ToArray();

    [Fact]
    public void MisstNurAufVielfachenVonSampleTicks()
    {
        var world = new World(32, 32, 5);
        var statistics = new Statistics(sampleTicks: 5, capacity: 512).Track("Tick", "Test", w => w.Tick);
        Advance(world, statistics, 25);
        Assert.Equal(new long[] { 0, 5, 10, 15, 20 }, SampledTicks(statistics));
    }

    [Fact]
    public void LiefertEinenWertProTrackReiheInReihenfolgeDerAnmeldung()
    {
        var world = new World(32, 32, 5);
        var statistics = new Statistics(sampleTicks: 1, capacity: 512)
            .Track("Tick", "Test", w => w.Tick)
            .Track("Haelfte", "Test", w => w.Tick / 2f)
            .Track("Konstante", "Test", w => -1f);
        Advance(world, statistics, 4);
        Assert.Equal(3, statistics.Series.Count);
        Assert.Equal(new[] { "Tick", "Haelfte", "Konstante" }, statistics.Series.Select(s => s.Name).ToArray());
        Assert.Equal(4, statistics.Samples.Count);
        Assert.Equal(new float[] { 2f, 1f, -1f }, statistics.Samples[2].Values);
    }

    [Fact]
    public void BerechnetDenTagAusTickUndTicksPerDay()
    {
        var world = new World(32, 32, 5);
        var statistics = new Statistics(sampleTicks: 1, capacity: 2000).Track("Tick", "Test", w => w.Tick);
        Advance(world, statistics, 1000);
        Assert.Equal(1000, statistics.Samples.Count);
        Assert.Equal(0f, statistics.Samples[0].Day);
        Assert.Equal(1f, statistics.Samples[500].Day);
        Assert.Equal(1.998f, statistics.Samples[999].Day, 3);
    }

    [Fact]
    public void Ausduennen_GeradeKapazitaet_BehaeltTickNull()
    {
        var world = new World(32, 32, 5);
        var statistics = new Statistics(sampleTicks: 1, capacity: 8).Track("Tick", "Test", w => w.Tick);
        Advance(world, statistics, 8);
        Assert.Equal(new long[] { 0, 2, 4, 6 }, SampledTicks(statistics));
        Assert.Equal(2, statistics.SampleTicks);
    }

    [Fact]
    public void Ausduennen_HalbiertDieAnzahlDerSamplesUndVerdoppeltSampleTicks()
    {
        var world = new World(32, 32, 5);
        var statistics = new Statistics(sampleTicks: 1, capacity: 8).Track("Tick", "Test", w => w.Tick);
        Advance(world, statistics, 8);
        Assert.Equal(4, statistics.Samples.Count);
        Assert.Equal(2, statistics.SampleTicks);
        Advance(world, statistics, 8);
        Assert.Equal(new long[] { 0, 4, 8, 12 }, SampledTicks(statistics));
        Assert.Equal(4, statistics.SampleTicks);
    }

    [Fact]
    public void Ausduennen_AlleTicksLiegenImRasterDesAktuellenAbstands()
    {
        var world = new World(32, 32, 5);
        var statistics = new Statistics(sampleTicks: 1, capacity: 8).Track("Tick", "Test", w => w.Tick);
        Advance(world, statistics, 2000);
        // Nach sieben Ausdünnungen ist der Abstand 512; 2048 liegt schon hinter Tick 1999
        Assert.Equal(new long[] { 0, 512, 1024, 1536 }, SampledTicks(statistics));
        Assert.Equal(512, statistics.SampleTicks);
    }

    [Fact]
    public void Ausduennen_UngeradeKapazitaet_BehaeltTickNull()
    {
        var world = new World(32, 32, 5);
        var statistics = new Statistics(sampleTicks: 1, capacity: 9).Track("Tick", "Test", w => w.Tick);
        Advance(world, statistics, 9);
        Assert.Equal(new long[] { 0, 2, 4, 6, 8 }, SampledTicks(statistics));
        Assert.Equal(2, statistics.SampleTicks);
    }

    [Fact]
    public void Ausduennen_SampleAnzahlBleibtImmerUnterDerKapazitaet()
    {
        var world = new World(32, 32, 5);
        var statistics = new Statistics(sampleTicks: 1, capacity: 8).Track("Tick", "Test", w => w.Tick);
        for (int i = 0; i < 2000; i++)
        {
            statistics.Tick(world);
            world.Tick++;
            Assert.True(statistics.Samples.Count < statistics.Capacity, $"Tick {world.Tick}: {statistics.Samples.Count} Samples");
        }
        Assert.True(statistics.SampleTicks > 1);
    }

    [Fact]
    public void Ausduennen_TicksBleibenAufsteigend()
    {
        var world = new World(32, 32, 5);
        var statistics = new Statistics(sampleTicks: 1, capacity: 8).Track("Tick", "Test", w => w.Tick);
        Advance(world, statistics, 2000);
        for (int i = 1; i < statistics.Samples.Count; i++)
            Assert.True(statistics.Samples[i].Tick > statistics.Samples[i - 1].Tick, $"Index {i} nicht aufsteigend");
    }
}
