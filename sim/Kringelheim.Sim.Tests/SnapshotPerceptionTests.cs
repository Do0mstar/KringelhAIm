using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Snapshot-Wahrnehmung (P1a, Option A): Die parallele Vorausberechnung der Wahrnehmung zu Tickbeginn muss
/// unabhängig von der Threadzahl bitgleich sein. Jede Tierwahrnehmung ist RNG-frei und je Tier unabhängig
/// (CreatureSystem); Decide und Act bleiben seriell in alter Reihenfolge. Förmlinge und im Tick aufgewachte
/// Tiere nehmen live wahr (serieller Pfad), was die Reihenfolge nicht ändert. Der Vergleich ist gegen sich
/// selbst (Snapshot bei Limit A gegen Snapshot bei Limit B), nicht gegen den seriellen Pfad — dessen
/// Wahrnehmungszeitpunkt ist bewusst anders (Entscheidung Adrian, Option A).
/// </summary>
[Collection("FieldParallel")]
public class SnapshotPerceptionTests
{
    private static int FirstDiff(byte[] a, byte[] b)
    {
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++) if (a[i] != b[i]) return i;
        return a.Length == b.Length ? -1 : n;
    }

    /// <summary>
    /// Snapshot-Pfad bei Threadlimit <paramref name="threadsA"/> und <paramref name="threadsB"/>:
    /// World.Checksum regelmäßig und am Ende der vollständige Schnappschuss (WorldSnapshot.Dump), der auch die
    /// von der Checksumme nicht erfassten Arrays abdeckt. Bei Abweichung wird der erste Tick und das erste Byte
    /// gemeldet.
    /// </summary>
    private static void RunBothBitgleich(int width, int depth, ulong seed, int ticks, int threadsA, int threadsB)
    {
        int before = FieldParallel.MaxThreads;
        try
        {
            Simulation Make(int threads)
            {
                FieldParallel.MaxThreads = threads;
                var sim = Kringelheim.Sim.SimulationSetup.CreateStandard(width, depth, seed, demoBuildings: true);
                sim.Creatures!.SnapshotPerception = true;
                return sim;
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
                            $"Snapshot-Prüfsumme weicht ab Tick {i} (Welt {width}×{depth}, Seed {seed}, Limits {threadsA}/{threadsB}): " +
                            $"{ca:X16} != {cb:X16}; erster Unterschied im Schnappschuss bei Byte {FirstDiff(da, db)} " +
                            $"({da.Length}/{db.Length} Bytes)");
                    }
                }
            }
            var dumpA = WorldSnapshot.Dump(a);
            var dumpB = WorldSnapshot.Dump(b);
            int diff = FirstDiff(dumpA, dumpB);
            Assert.True(diff < 0,
                $"Snapshot-Schnappschuss weicht ab Tick {ticks} (Welt {width}×{depth}, Seed {seed}, Limits {threadsA}/{threadsB}): " +
                $"Byte {diff} von {dumpA.Length}/{dumpB.Length}");
        }
        finally { FieldParallel.MaxThreads = before; }
    }

    [Theory]
    [InlineData(128, 128, 1337UL, 400, 1, 8)]
    [InlineData(128, 128, 42UL, 400, 1, 8)]
    [InlineData(129, 97, 7UL, 400, 1, 8)]
    [InlineData(192, 128, 99UL, 250, 1, 8)]
    public void Snapshot_UnabhaengigVonThreadzahl(int width, int depth, ulong seed, int ticks, int threadsA, int threadsB) =>
        RunBothBitgleich(width, depth, seed, ticks, threadsA, threadsB);

    /// <summary>
    /// Der Snapshot-Pfad hält das Ökosystem am Leben: über mehrere Seeds bleibt die Tierpopulation bestehen
    /// (kein Kollaps, keine Explosion). Gleicher Seed, Snapshot gegen seriellen Pfad — die Population darf durch
    /// den anderen Wahrnehmungszeitpunkt abweichen, muss aber in derselben Größenordnung bleiben. Nur Tiere
    /// (ohne demoBuildings), damit die Zahl nicht vom Dorf dominiert wird.
    /// </summary>
    [Theory]
    [InlineData(1337UL)]
    [InlineData(42UL)]
    [InlineData(99UL)]
    public void Snapshot_Oekosystem_BleibtAmLeben(ulong seed)
    {
        int before = FieldParallel.MaxThreads;
        try
        {
            FieldParallel.MaxThreads = 8;
            int Run(bool snapshot)
            {
                var sim = Kringelheim.Sim.SimulationSetup.CreateStandard(128, 128, seed);
                sim.Creatures!.SnapshotPerception = snapshot;
                for (int i = 0; i < 500; i++) sim.Step();
                return sim.World.Creatures.All.Count;
            }
            int serial = Run(false);
            int snapshot = Run(true);
            Assert.True(serial > 0, $"Seed {seed}: Serieller Pfad lässt die Tierpopulation extinct ({serial}).");
            Assert.True(snapshot > 0, $"Seed {seed}: Snapshot-Pfad lässt die Tierpopulation extinct ({snapshot}).");
            // Anderer Wahrnehmungszeitpunkt → andere Population, aber gleiche Größenordnung (Faktor 10 Toleranz).
            Assert.InRange(snapshot, Math.Max(1, serial / 10), serial * 10);
        }
        finally { FieldParallel.MaxThreads = before; }
    }
}