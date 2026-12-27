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
                Assert.Equal("FieldParallelTests", rounds[i].SystemName);
                Assert.Equal(nameof(KleinereRunde_NachGrossemPool_BleibtUnterThreadlimit), rounds[i].Operation);
                Assert.NotNull(rounds[i].ItemCounts);
                Assert.Equal(rounds[i].Items, rounds[i].ItemCounts!.Sum());
            }
        }
        finally
        {
            FieldParallel.DiagnosticMode = false;
            FieldParallel.ClearDiagnostics();
            FieldParallel.MaxThreads = before;
        }
    }

    /// <summary>
    /// Ein Fehler in einem Helfer darf weder den Prozess abbrechen noch den Aufrufer hängen lassen; er kommt mit
    /// Systemname und Arbeitsbereich an, und der Pool bleibt für den nächsten Aufruf nutzbar.
    /// </summary>
    [Fact]
    public void FehlerImHelfer_KommtMitSystemUndBereichAn_UndPoolBleibtNutzbar()
    {
        int before = FieldParallel.MaxThreads;
        try
        {
            FieldParallel.MaxThreads = 4;
            FieldParallel.DiagnosticMode = true;
            FieldParallel.ClearDiagnostics();
            int caller = Environment.CurrentManagedThreadId;

            var error = Assert.Throws<FieldParallelException>(() =>
                FieldParallel.For(64 * 2048, (start, end) =>
                {
                    // Der Aufrufer gönnt den Helfern Zeit, damit der Fehler wirklich aus einem Worker kommt.
                    if (Environment.CurrentManagedThreadId == caller) Thread.Sleep(1);
                    else throw new InvalidOperationException("Testfehler im Helfer");
                }));

            var cause = Assert.IsType<InvalidOperationException>(error.InnerException);
            Assert.Equal("Testfehler im Helfer", cause.Message);
            Assert.Equal("FieldParallelTests", error.SystemName);
            Assert.Equal(nameof(FehlerImHelfer_KommtMitSystemUndBereichAn_UndPoolBleibtNutzbar), error.Operation);
            Assert.Contains("Felder ", error.Area);
            Assert.Contains("Stück ", error.Area);
            Assert.InRange(error.ItemIndex, 0, 4 * 3 - 1);

            var rounds = FieldParallel.DiagnosticRounds();
            Assert.Single(rounds);
            Assert.InRange(rounds[0].ParticipantCount, 1, 4);

            // Nach dem Fehler bleibt der Pool benutzbar.
            int sum = 0;
            FieldParallel.ForEach(64, k => Interlocked.Add(ref sum, k));
            Assert.Equal(64 * 63 / 2, sum);
        }
        finally
        {
            FieldParallel.DiagnosticMode = false;
            FieldParallel.ClearDiagnostics();
            FieldParallel.MaxThreads = before;
        }
    }

    /// <summary>Im Diagnosemodus werden auch Runden ohne Helfer erfasst; alles zählt als Arbeitspaket des Aufrufers.</summary>
    [Fact]
    public void Diagnose_ErfasstAuchNacheinanderGerechneteRunden()
    {
        int before = FieldParallel.MaxThreads;
        try
        {
            FieldParallel.MaxThreads = 1;
            FieldParallel.DiagnosticMode = true;
            FieldParallel.ClearDiagnostics();
            FieldParallel.ForEach(3, _ => { });
            FieldParallel.For(100, (_, _) => { });

            var rounds = FieldParallel.DiagnosticRounds();
            Assert.Equal(2, rounds.Length);
            Assert.All(rounds, r =>
            {
                Assert.Equal(1, r.ParticipantCount);
                Assert.Equal(Environment.CurrentManagedThreadId, r.CallerThreadId);
                Assert.Equal(r.CallerThreadId, r.ThreadIds[0]);
                Assert.Equal("FieldParallelTests", r.SystemName);
                Assert.Equal(r.Items, r.ItemCounts!.Sum());
            });
            Assert.Equal(3, rounds[0].Items);
            Assert.Equal(nameof(Diagnose_ErfasstAuchNacheinanderGerechneteRunden), rounds[0].Operation);
            Assert.Equal(1, rounds[1].Items);
        }
        finally
        {
            FieldParallel.DiagnosticMode = false;
            FieldParallel.ClearDiagnostics();
            FieldParallel.MaxThreads = before;
        }
    }

    /// <summary>Auch ein Fehler im Stück des Aufrufers bricht die Helfer ab und kommt als FieldParallelException zurück.</summary>
    [Fact]
    public void FehlerImAufrufer_BrichtHelferAb()
    {
        int before = FieldParallel.MaxThreads;
        try
        {
            FieldParallel.MaxThreads = 4;
            // Diagnosemodus wartet auf den Pool, damit der Aufruf nicht neben anderen Tests sequenziell ausweicht.
            FieldParallel.DiagnosticMode = true;
            FieldParallel.ClearDiagnostics();
            var error = Assert.Throws<FieldParallelException>(() =>
                FieldParallel.For(64 * 2048, (start, end) => throw new InvalidOperationException("Sofortiger Testfehler")));
            Assert.Equal("Sofortiger Testfehler", error.InnerException!.Message);

            int sum = 0;
            FieldParallel.ForEach(64, k => Interlocked.Add(ref sum, k));
            Assert.Equal(64 * 63 / 2, sum);
        }
        finally
        {
            FieldParallel.DiagnosticMode = false;
            FieldParallel.ClearDiagnostics();
            FieldParallel.MaxThreads = before;
        }
    }
}
