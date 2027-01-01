using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>Abschnitte der Lebewesen-Schleife, die die Diagnose (P0d) einzeln misst.</summary>
public enum CreaturePart
{
    /// <summary>Gesamter <see cref="CreatureSystem.Tick"/> (einschließlichAufräumen und Index).</summary>
    Tick,
    RebuildIndex,
    CarcassSpoil,
    UpdateDrinkable,
    UpdateBody,
    ActKept,
    Decide,
    /// <summary>Nur der Aufruf <see cref="CreatureSystem.Perceive"/> (einschließlich Karten und Riechen).</summary>
    Perceive,
    PerceiveCoverMap,
    PerceiveFoodMap,
    PerceiveSpiral,
    PerceiveSmell,
    /// <summary>In <see cref="CreatureSystem.CoverMap"/> nur der Neuaufbau (Cache-Fehlschlag).</summary>
    CoverMapCompute,
    /// <summary>In <see cref="CreatureSystem.FoodMap"/> nur der Neuaufbau (Cache-Fehlschlag).</summary>
    FoodMapCompute,
    MemoryUpdate,
    ScoreLoop,
    BestPlace,
    Act,
    Graze,
    Step,
    Converse,
    Look,
    Mark,
    AdvanceStep,
    DeathCleanup,
    BirthAdd,
    Count,
}

/// <summary>Zusätzliche Zähler für die Analyse der Lebewesen-Schleife (P0d).</summary>
public enum CreatureCounter
{
    PerceiveCalls,
    PerceiveCells,
    PerceiveCreaturesChecked,
    CoverMapCalls,
    CoverMapRebuilds,
    FoodMapCalls,
    FoodMapRebuilds,
    ScoreCalls,
    GrazeCalls,
    GrazePlantChecks,
    BestFishChecks,
    BestPlaceCalls,
    BestPlacePlacesScanned,
    UpdateDrinkableRuns,
    UpdateDrinkableCells,
    RebuildIndexAll,
    RebuildIndexTouched,
    TickCreatures,
    ActKeptCalls,
    ConverseCalls,
    LookCalls,
    MarkCalls,
    AdvanceStepCalls,
    DeathsRemoved,
    BirthsAdded,
    Count,
}

/// <summary>
/// Diagnose der Lebewesen-Schleife (P0d): misst je Abschnitt Aufrufzahl, Rechenzeit (Summe, Maximum,
/// grobes Histogramm für Perzentile) und auf dem aufrufenden Thread allokierte Bytes. Im Normalbetrieb aus
/// (<see cref="Enabled"/> = false), dann kostet ein Aufruf von <see cref="Begin"/> nur eine Abfrage des Schalters.
/// Der Schalter gilt für alle Threads und die Zähler sind threadsicher (Sperre bzw. Interlocked): die
/// Snapshot-Wahrnehmung (P1a) rechnet auf Helfer-Threads, deren Abschnitte zählen sonst nichts oder
/// verfälschten sich. Keine Ausgabe in inneren Schleifen, keine Zeichenketten, keine Allokation in der Aufzeichnung.
/// </summary>
public static class CreatureProbe
{
    private static volatile bool _enabled;
    private static readonly object Sync = new();

    /// <summary>Schalter der Diagnose; aus = keine Kosten außer der Abfrage. Gilt für alle Threads.</summary>
    public static bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    private const int Parts = (int)CreaturePart.Count;
    private const int Counters = (int)CreatureCounter.Count;
    private const int HistBuckets = 128;

    private static readonly long[] Calls = new long[Parts];
    private static readonly long[] Ticks = new long[Parts];
    private static readonly long[] MaxTicks = new long[Parts];
    private static readonly long[] Alloc = new long[Parts];
    private static readonly int[] Hist = new int[Parts * HistBuckets];
    private static readonly long[] Counter = new long[Counters];

    /// <summary>Zeitstempel und Allokationsstand am Anfang eines Abschnitts; <c>default</c> = nicht gemessen.</summary>
    public readonly struct Mark
    {
        public readonly long Time;
        public readonly long Alloc;
        public Mark(long time, long alloc) { Time = time; Alloc = alloc; }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Mark Begin()
    {
        if (!_enabled) return default;
        return new Mark(Stopwatch.GetTimestamp(), GC.GetAllocatedBytesForCurrentThread());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void End(CreaturePart part, Mark mark)
    {
        if (mark.Time == 0) return;
        long now = Stopwatch.GetTimestamp();
        long d = now - mark.Time;
        long a = GC.GetAllocatedBytesForCurrentThread() - mark.Alloc;
        lock (Sync)
        {
            int p = (int)part;
            Calls[p]++;
            Ticks[p] += d;
            if (d > MaxTicks[p]) MaxTicks[p] = d;
            Alloc[p] += a;
            Hist[p * HistBuckets + Bucket(d)]++;
        }
    }

    /// <summary>Zählt ein Ereignis; nur wirksam, wenn die Diagnose läuft. Threadsicher (auch Helfer-Threads).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Count(CreatureCounter counter, long n = 1)
    {
        if (_enabled) Interlocked.Add(ref Counter[(int)counter], n);
    }

    private static int Bucket(long ticks)
    {
        if (ticks <= 0) return 0;
        // Nanosekunden, damit die Histogrammgrenzen unabhängig von der Stopwatch-Frequenz sind
        double ns = ticks * (1e9 / Stopwatch.Frequency);
        if (ns < 1) return 0;
        ulong v = (ulong)ns;
        if (v == 1) return 1;
        int msb = 63 - BitOperations.LeadingZeroCount(v);
        // zwei Unterstufen je Oktave (Faktor 2 Genauigkeit)
        int sub = msb >= 2 ? (int)((v >> (msb - 2)) & 3) : (int)(v - 2);
        int b = 1 + msb * 4 + sub;
        return b < HistBuckets ? b : HistBuckets - 1;
    }

    /// <summary>Obergrenze (ns) eines Histogrammbereichs; 0 für den Bereich „unter 1 ns“.</summary>
    public static double HistogramUpperNs(int bucket)
    {
        if (bucket <= 0) return 0;
        if (bucket == 1) return 1;
        int idx = bucket - 1;
        int msb = idx / 4;
        int sub = idx % 4;
        if (msb <= 1) return msb == 1 ? 2 + sub : 1;
        ulong lo = 1UL << msb;
        ulong step = 1UL << (msb - 2);
        return (double)(lo + (ulong)(sub + 1) * step - 1);
    }

    /// <summary>Perzentil aus dem Histogramm als Obergrenze des Treffers in ms (Genauigkeit Faktor 2).</summary>
    public static double HistogramPercentileMs(CreaturePart part, double p)
    {
        long total = Calls[(int)part];
        if (total <= 0) return 0;
        long target = (long)Math.Ceiling(p * total);
        long seen = 0;
        int baseIndex = (int)part * HistBuckets;
        for (int b = 0; b < HistBuckets; b++)
        {
            seen += Hist[baseIndex + b];
            if (seen >= target) return HistogramUpperNs(b) / 1e6;
        }
        return HistogramUpperNs(HistBuckets - 1) / 1e6;
    }

    public static void Reset()
    {
        Array.Clear(Calls);
        Array.Clear(Ticks);
        Array.Clear(MaxTicks);
        Array.Clear(Alloc);
        Array.Clear(Hist);
        Array.Clear(Counter);
    }

    public static long CallsOf(CreaturePart part) => Calls[(int)part];
    public static long TicksOf(CreaturePart part) => Ticks[(int)part];
    public static long MaxTicksOf(CreaturePart part) => MaxTicks[(int)part];
    public static long AllocOf(CreaturePart part) => Alloc[(int)part];
    public static long CounterOf(CreatureCounter counter) => Counter[(int)counter];

    /// <summary>Millisekunden je Stopwatch-Tick (für Umrechnung der Summen).</summary>
    public static double MsPerTickStamp => 1000.0 / Stopwatch.Frequency;
}
