using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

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
}
