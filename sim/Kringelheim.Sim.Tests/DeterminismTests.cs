using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

[Collection("FieldParallel")]
public class DeterminismTests
{
    private static ulong Run(ulong seed, int ticks)
    {
        var sim = new Simulation(new World(48, 48, seed));
        for (int i = 0; i < ticks; i++) sim.Step();
        return sim.World.Checksum();
    }

    [Fact]
    public void MehrereKerne_RechnenBitgleichZuEinemKern()
    {
        // Groß genug, dass die Feldschleifen tatsächlich verteilt werden (FieldParallel)
        ulong RunWith(int threads)
        {
            int before = FieldParallel.MaxThreads;
            FieldParallel.MaxThreads = threads;
            try
            {
                var sim = Kringelheim.Sim.SimulationSetup.CreateStandard(96, 64, 7, demoBuildings: true);
                for (int i = 0; i < 1200; i++) sim.Step();
                return sim.World.Checksum();
            }
            finally { FieldParallel.MaxThreads = before; }
        }
        Assert.Equal(RunWith(1), RunWith(4));
    }

    private static int FirstDiff(byte[] a, byte[] b)
    {
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++) if (a[i] != b[i]) return i;
        return a.Length == b.Length ? -1 : n;
    }

    /// <summary>
    /// Bitgleicher Weltzustand zwischen Threadlimit <paramref name="threadsA"/> und <paramref name="threadsB"/>:
    /// World.Checksum alle 100 Ticks und am Ende zusätzlich der vollständige Schnappschuss (WorldSnapshot.Dump),
    /// der auch die Arrays erfasst, die World.Checksum nicht abdeckt (z. B. MeanTemperature, Groundwater, Wind,
    /// WindExposure, Flussziele, Sediment, Bauzustand). Bei Abweichung wird der erste Tick und das erste Byte gemeldet.
    /// </summary>
    private static void RunBothBitgleich(int width, int depth, ulong seed, int ticks, int threadsA, int threadsB)
    {
        int before = FieldParallel.MaxThreads;
        try
        {
            Simulation Make(int threads)
            {
                FieldParallel.MaxThreads = threads;
                return SimulationSetup.CreateStandard(width, depth, seed, demoBuildings: true);
            }

            var a = Make(threadsA);
            var b = Make(threadsB);
            for (int i = 0; i <= ticks; i++)
            {
                if (i > 0)
                {
                    FieldParallel.MaxThreads = threadsA; a.Step();
                    FieldParallel.MaxThreads = threadsB; b.Step();
                }
                if (i % 100 == 0 || i == ticks)
                {
                    ulong ca = a.World.Checksum(), cb = b.World.Checksum();
                    if (ca != cb)
                    {
                        var da = WorldSnapshot.Dump(a);
                        var db = WorldSnapshot.Dump(b);
                        Assert.Fail(
                            $"Prüfsumme weicht ab Tick {i} (Welt {width}×{depth}, Seed {seed}, Limits {threadsA}/{threadsB}): " +
                            $"{ca:X16} != {cb:X16}; erster Unterschied im Schnappschuss bei Byte {FirstDiff(da, db)} " +
                            $"({da.Length}/{db.Length} Bytes)");
                    }
                }
            }
            var dumpA = WorldSnapshot.Dump(a);
            var dumpB = WorldSnapshot.Dump(b);
            int diff = FirstDiff(dumpA, dumpB);
            Assert.True(diff < 0,
                $"Schnappschuss weicht ab Tick {ticks} (Welt {width}×{depth}, Seed {seed}, Limits {threadsA}/{threadsB}): " +
                $"Byte {diff} von {dumpA.Length}/{dumpB.Length}");
        }
        finally { FieldParallel.MaxThreads = before; }
    }

    [Theory]
    [InlineData(128, 128, 1337UL, 500, 1, 4)]
    [InlineData(128, 128, 1337UL, 500, 1, 16)]
    [InlineData(129, 97, 42UL, 500, 1, 4)]
    [InlineData(192, 128, 42UL, 250, 1, 4)]
    public void MehrereKerne_RechnenBitgleich_VollstaendigerZustand(int width, int depth, ulong seed, int ticks, int threadsA, int threadsB) =>
        RunBothBitgleich(width, depth, seed, ticks, threadsA, threadsB);

    [Fact]
    public void GleicherSeed_ErgibtGleicheWelt() => Assert.Equal(Run(42, 200), Run(42, 200));

    [Fact]
    public void AndererSeed_ErgibtAndereWelt() => Assert.NotEqual(Run(42, 0), Run(43, 0));

    [Fact]
    public void FesterZeitschritt_TicktUnabhaengigVonFrameRate()
    {
        var a = new Simulation(new World(8, 8, 1), ticksPerSecond: 10);
        var b = new Simulation(new World(8, 8, 1), ticksPerSecond: 10);
        for (int i = 0; i < 60; i++) a.Advance(1.0 / 60);   // 60 FPS, 1 s
        for (int i = 0; i < 144; i++) b.Advance(1.0 / 144); // 144 FPS, 1 s
        Assert.InRange(a.World.Tick, 9, 10);
        Assert.InRange(b.World.Tick, 9, 10);
    }
}
