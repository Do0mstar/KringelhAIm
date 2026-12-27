using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

[Collection("FieldParallel")]
public class FieldParallelTests
{
    /// <summary>
    /// Wechselnde Stückzahlen wie im Spiel (Felder, dann Pflanzenarten): Ein verspäteter Helfer der letzten Runde darf
    /// kein Stück der nächsten holen, sonst rechnet es doppelt und die Welt ist nicht mehr wiederholbar.
    /// </summary>
    [Fact]
    public void JedesStueck_WirdGenauEinmalGerechnet()
    {
        int[] sizes = { 7, 48, 3, 48, 7, 36 };
        var counts = new int[48];
        int wrong = 0;
        for (int round = 0; round < 300_000; round++)
        {
            int n = sizes[round % sizes.Length];
            Array.Clear(counts);
            FieldParallel.ForEach(n, k => Interlocked.Increment(ref counts[k]));
            for (int k = 0; k < counts.Length; k++) if (Volatile.Read(ref counts[k]) != (k < n ? 1 : 0)) { wrong++; break; }
        }
        Assert.Equal(0, wrong);
    }

    /// <summary>
    /// Ein einmal vergrößerter Pool darf spätere, kleinere Runden nicht mit mehr Helfern besetzen, als das Threadlimit
    /// erlaubt (Reihenfolge 16 → 4 → 2 → 8). Die Diagnose hält fest, welche Threads tatsächlich Stücke gerechnet haben.
    /// </summary>
    [Fact]
    public void KleinereRunde_NachGrossemPool_BleibtUnterThreadlimit()
    {
        int before = FieldParallel.MaxThreads;
        try
        {
            FieldParallel.DiagnosticMode = true;
            FieldParallel.ClearDiagnostics();
            int[] limits = { 16, 4, 2, 8 };
            foreach (int limit in limits)
            {
                FieldParallel.MaxThreads = limit;
                // Etwas Arbeit je Stück, damit die Helfer der Runde tatsächlich mitrechnen können.
                FieldParallel.ForEach(128, _ => Thread.SpinWait(20_000));
            }

            var rounds = FieldParallel.DiagnosticRounds();
            Assert.Equal(limits.Length, rounds.Length);
            for (int i = 0; i < limits.Length; i++)
            {
                Assert.True(rounds[i].RequestedThreads <= limits[i],
                    $"Runde {limits[i]}: {rounds[i].RequestedThreads} Threads angefordert");
                Assert.InRange(rounds[i].ParticipantCount, 1, rounds[i].RequestedThreads);
                Assert.Equal(rounds[i].ParticipantCount, rounds[i].ThreadIds.Distinct().Count());
            }
        }
        finally
        {
            FieldParallel.DiagnosticMode = false;
            FieldParallel.ClearDiagnostics();
            FieldParallel.MaxThreads = before;
        }
    }
}
