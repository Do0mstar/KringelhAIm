using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Kringelheim.Sim.Core;

/// <summary>
/// Verteilt Schleifen über alle Felder auf mehrere Kerne. Nur für Schleifen, in denen jedes Feld
/// ausschließlich seine eigenen Werte schreibt und nichts liest, was in derselben Schleife geschrieben wird:
/// dann ist das Ergebnis bitgleich zum Lauf auf einem Kern, egal wie die Arbeit verteilt wird. Kein Zufall darin.
/// </summary>
public static class FieldParallel
{
    private static int _maxThreads = Math.Max(1, Environment.ProcessorCount);

    /// <summary>
    /// Höchstzahl gleichzeitig genutzter Kerne (einschließlich des rufenden); 1 rechnet alles nacheinander.
    /// Gilt für die ganze Anwendung; zum Vergleichen und Messen umstellbar.
    /// </summary>
    public static int MaxThreads
    {
        get => _maxThreads;
        set => _maxThreads = Math.Max(1, value);
    }

    /// <summary>Kleinere Stücke lohnen den Verteilungsaufwand nicht.</summary>
    private const int MinChunk = 2048;

    /// <summary>
    /// Diagnosemodus: zeichnet je Runde auf, welche Threads tatsächlich mitgerechnet haben.
    /// Gilt je aufrufendem Thread (parallele Tests und Läufe verfälschen sich so nicht) und ist im Normalbetrieb aus,
    /// damit kein zusätzlicher Aufwand entsteht.
    /// </summary>
    [ThreadStatic] private static bool _diagnosticMode;
    [ThreadStatic] private static List<DiagnosticRound>? _diagnosticRounds;

    public static bool DiagnosticMode
    {
        get => _diagnosticMode;
        set => _diagnosticMode = value;
    }

    /// <summary>Im Diagnosemodus auf diesem Thread aufgezeichnete Arbeitsrunden in ihrer Reihenfolge.</summary>
    public static DiagnosticRound[] DiagnosticRounds()
    {
        var rounds = _diagnosticRounds;
        return rounds == null ? Array.Empty<DiagnosticRound>() : rounds.ToArray();
    }

    /// <summary>Leert die Diagnoseaufzeichnung dieses Threads.</summary>
    public static void ClearDiagnostics() => _diagnosticRounds?.Clear();

    /// <summary>
    /// Eine Arbeitsrunde im Diagnosemodus: wie viele Threads höchstens mitrechnen durften (einschließlich des
    /// Aufrufers), die IDs der Threads, die tatsächlich mindestens ein Stück gerechnet haben, und wie viele Stücke
    /// jeder davon gerechnet hat. <see cref="SystemName"/> und <see cref="Operation"/> nennen Quelle und Aufrufer.
    /// <see cref="WorkTicks"/> und <see cref="AllocBytes"/> sind je Thread-Id die Rechenzeit (Stopwatch-Ticks) und die
    /// allokierten Bytes; <see cref="WallTicks"/> ist die ganze Runde auf dem aufrufenden Thread (inkl. Wartezeit).
    /// </summary>
    public sealed record DiagnosticRound(
        int RequestedThreads,
        int[] ThreadIds,
        string SystemName = "",
        string Operation = "",
        int Items = 0,
        int CallerThreadId = 0,
        int[]? ItemCounts = null,
        long[]? WorkTicks = null,
        long[]? AllocBytes = null,
        long WallTicks = 0)
    {
        public int ParticipantCount => ThreadIds.Length;
    }

    private static WorkerPool? _pool;
    private static readonly object PoolLock = new();
    [ThreadStatic] private static bool _inside;

    /// <summary>
    /// Beschreibung des Systems und des Arbeitsbereichs für Fehlermeldungen. Wird als Wert übergeben und erst im
    /// Fehlerfall formatiert, damit im normalen Tick keine Zeichenketten dafür entstehen.
    /// </summary>
    private readonly struct AreaInfo
    {
        public AreaInfo(string operation, string sourceFile, int count, int size, int items, bool perItem)
        {
            Operation = operation;
            SourceFile = sourceFile;
            Count = count;
            Size = size;
            Items = items;
            PerItem = perItem;
        }

        public string Operation { get; }
        private string SourceFile { get; }
        private int Count { get; }
        private int Size { get; }
        private int Items { get; }
        private bool PerItem { get; }

        public string SystemName =>
            string.IsNullOrEmpty(SourceFile) ? "Unbekannt" : Path.GetFileNameWithoutExtension(SourceFile);

        public string Describe(int item) => PerItem
            ? $"Index {item} von {Count}"
            : $"Felder {Math.Min(item * Size, Count)}..{Math.Min(Count, (item + 1) * Size)} (Stück {item + 1} von {Items})";
    }

    /// <summary>Im Diagnosemodus: eine nacheinander gerechnete Runde (ein Arbeitspaket je Aufruf).</summary>
    private static void RecordSequential(string system, string operation, int requestedThreads, int items, int packages)
    {
        if (!_diagnosticMode || packages <= 0) return;
        int me = Environment.CurrentManagedThreadId;
        (_diagnosticRounds ??= new List<DiagnosticRound>()).Add(new DiagnosticRound(
            Math.Max(1, requestedThreads), new[] { me }, system, operation, items, me, new[] { packages }));
    }

    /// <summary>Ruft <paramref name="body"/> mit Teilbereichen [start, end) von 0..<paramref name="count"/> auf.</summary>
    public static void For(int count, Action<int, int> body,
        [CallerMemberName] string operation = "", [CallerFilePath] string sourceFile = "")
    {
        int threads = Math.Min(MaxThreads, count / MinChunk);
        if (threads <= 1)
        {
            try { body(0, count); }
            catch (Exception ex) { throw Failure(ex, SourceName(sourceFile), operation, $"Felder 0..{count}", 0); }
            RecordSequential(SourceName(sourceFile), operation, 1, items: 1, packages: 1);
            return;
        }
        // Etwas mehr Stücke als Kerne, damit ungleich teure Bereiche (Meer, Land) sich ausgleichen
        int chunks = threads * 3;
        int size = (count + chunks - 1) / chunks;
        Run(threads, chunks, (k) =>
        {
            int start = k * size;
            if (start < count) body(start, Math.Min(count, start + size));
        }, new AreaInfo(operation, sourceFile, count, size, chunks, perItem: false));
    }

    /// <summary>Ruft <paramref name="body"/> für 0..<paramref name="count"/>-1 auf (z. B. je Pflanzenart).</summary>
    public static void ForEach(int count, Action<int> body,
        [CallerMemberName] string operation = "", [CallerFilePath] string sourceFile = "")
    {
        int threads = Math.Min(MaxThreads, count);
        if (threads <= 1)
        {
            for (int i = 0; i < count; i++)
            {
                try { body(i); }
                catch (Exception ex) { throw Failure(ex, SourceName(sourceFile), operation, $"Index {i} von {count}", i); }
            }
            RecordSequential(SourceName(sourceFile), operation, 1, items: count, packages: count);
            return;
        }
        Run(threads, count, body, new AreaInfo(operation, sourceFile, count, 0, count, perItem: true));
    }

    private static string SourceName(string path) =>
        string.IsNullOrEmpty(path) ? "Unbekannt" : Path.GetFileNameWithoutExtension(path);

    /// <summary>Wrappt eine Ausnahme mit System und Arbeitsbereich; eine schon umhüllte bleibt unverändert.</summary>
    private static Exception Failure(Exception ex, string system, string operation, string area, int item) =>
        ex is FieldParallelException ? ex : new FieldParallelException(system, operation, area, item, ex);

    private static Exception Failure(Exception ex, AreaInfo area, int item) =>
        Failure(ex, area.SystemName, area.Operation, area.Describe(item), item);

    /// <summary>Notfall ohne Pool (schon im Pool, Pool belegt): Fehler kommen trotzdem mit Kontext zurück.</summary>
    private static void RunSequential(int threads, int items, Action<int> body, AreaInfo area)
    {
        for (int i = 0; i < items; i++)
        {
            try { body(i); }
            catch (Exception ex) { throw Failure(ex, area, i); }
        }
        RecordSequential(area.SystemName, area.Operation, threads, items, packages: items);
    }

    private static void Run(int threads, int items, Action<int> body, AreaInfo area)
    {
        // Mehrere Simulationen gleichzeitig (z. B. Langzeitläufe im Runner) teilen sich den Pool nicht:
        // wer ihn gerade nicht bekommt, rechnet selbst nacheinander.
        // Ebenso, wer schon mitten in einer verteilten Arbeit steckt (verschachtelter Aufruf).
        if (_inside) { RunSequential(threads, items, body, area); return; }
        bool diagnostic = DiagnosticMode;
        // Im Diagnosemodus wird gewartet statt ausgewichen, damit die Aufzeichnung vollständig ist.
        if (diagnostic) Monitor.Enter(PoolLock);
        else if (!Monitor.TryEnter(PoolLock)) { RunSequential(threads, items, body, area); return; }
        _inside = true;
        try
        {
            var pool = _pool;
            if (pool == null || pool.Workers < threads - 1) _pool = pool = new WorkerPool(threads - 1, pool);
            // Auch ein größerer Pool rechnet nur mit so vielen Teilnehmern, wie diese Runde anfordert.
            pool.Run(threads, items, body, diagnostic, area);
        }
        finally { _inside = false; Monitor.Exit(PoolLock); }
    }

    /// <summary>
    /// Eigene Hintergrund-Threads statt <c>Parallel.For</c>: Die Simulation verteilt mehrmals je Tick kleine Arbeiten,
    /// da kostet das Aufwecken des Thread-Pools mehr als die Arbeit selbst. Die Helfer warten nach jeder Arbeit
    /// kurz aktiv auf die nächste und legen sich erst dann schlafen.
    /// </summary>
    private sealed class WorkerPool
    {
        /// <summary>So lange warten Helfer aktiv auf neue Arbeit, bevor sie schlafen gehen.</summary>
        private static readonly long SpinTicks = Stopwatch.Frequency / 4000; // 0,25 ms

        private readonly object _sleepLock = new();
        private int _generation, _sleeping;
        private Round? _round;

        /// <summary>
        /// Eine verteilte Arbeit mit eigenen Zählern. Ein verspäteter Helfer hält noch die alte Runde und findet dort
        /// nichts mehr; mit gemeinsamen Zählern konnte er ein Stück der neuen Runde doppelt rechnen.
        /// </summary>
        private sealed class Round
        {
            private readonly int _items;
            private readonly Action<int> _body;
            private readonly int _maxParticipants;
            private readonly Dictionary<int, int>? _worked;
            private readonly Dictionary<int, long>? _workTicks;
            private readonly Dictionary<int, long>? _allocBytes;
            private readonly AreaInfo _area;
            private int _next, _pending, _working;
            private Exception? _error;

            public Round(int items, Action<int> body, int maxParticipants, bool diagnostic, AreaInfo area)
            {
                _items = _pending = items;
                _body = body;
                _maxParticipants = maxParticipants;
                _area = area;
                if (diagnostic)
                {
                    _worked = new Dictionary<int, int>();
                    _workTicks = new Dictionary<int, long>();
                    _allocBytes = new Dictionary<int, long>();
                }
            }

            /// <summary>Erste im Lauf aufgetretene Ausnahme, schon mit System und Arbeitsbereich versehen.</summary>
            public Exception? Error => Volatile.Read(ref _error);

            public bool Failed => Error != null;

            /// <summary>
            /// Fertig, wenn kein Worker mehr rechnet und entweder alle Stücke erledigt sind oder ein Fehler abgebrochen hat.
            /// Die Barriere über <c>_working</c> stellt sicher, dass vor der Rückgabe kein Helfer mehr in dieser Runde läuft.
            /// </summary>
            public bool Done
            {
                get
                {
                    if (Volatile.Read(ref _working) != 0) return false;
                    return Volatile.Read(ref _error) != null || Volatile.Read(ref _pending) == 0;
                }
            }

            /// <summary>Darf dieser Helfer (0-basiert) in dieser Runde mitrechnen? Der Aufrufer zählt mit.</summary>
            public bool Allows(int workerIndex) => workerIndex < _maxParticipants - 1;

            /// <summary>Im Diagnosemodus: Thread-IDs mit gearbeiteten Stücken (nach ID sortiert), sonst leer.</summary>
            public (int[] Ids, int[] Counts) Participation()
            {
                if (_worked == null) return (Array.Empty<int>(), Array.Empty<int>());
                lock (_worked)
                {
                    var ids = _worked.Keys.ToArray();
                    Array.Sort(ids);
                    var counts = new int[ids.Length];
                    for (int i = 0; i < ids.Length; i++) counts[i] = _worked[ids[i]];
                    return (ids, counts);
                }
            }

            /// <summary>Im Diagnosemodus: je Thread-Id aus <see cref="Participation"/> die Rechenzeit (Stopwatch-Ticks)
            /// und die allokierten Bytes, sonst leer.</summary>
            public (long[] WorkTicks, long[] AllocBytes) WorkStats()
            {
                if (_workTicks == null || _allocBytes == null) return (Array.Empty<long>(), Array.Empty<long>());
                lock (_worked!)
                {
                    var ids = _worked!.Keys.ToArray();
                    Array.Sort(ids);
                    var work = new long[ids.Length];
                    var alloc = new long[ids.Length];
                    for (int i = 0; i < ids.Length; i++)
                    {
                        work[i] = _workTicks.TryGetValue(ids[i], out long w) ? w : 0;
                        alloc[i] = _allocBytes.TryGetValue(ids[i], out long a) ? a : 0;
                    }
                    return (work, alloc);
                }
            }

            public void Work(int threadId)
            {
                Interlocked.Increment(ref _working);
                try
                {
                    while (Volatile.Read(ref _error) == null)
                    {
                        int k = Interlocked.Increment(ref _next) - 1;
                        if (k >= _items) return;
                        try
                        {
                            // Ein schon abgebrochenes Stück nicht mehr starten; die Schleife holt danach keins mehr.
                            if (Volatile.Read(ref _error) != null) return;
                            if (_worked == null) { _body(k); continue; }
                            long t0 = Stopwatch.GetTimestamp();
                            long a0 = GC.GetAllocatedBytesForCurrentThread();
                            _body(k);
                            long work = Stopwatch.GetTimestamp() - t0;
                            long alloc = GC.GetAllocatedBytesForCurrentThread() - a0;
                            lock (_worked)
                            {
                                _worked.TryGetValue(threadId, out int done);
                                _worked[threadId] = done + 1;
                                _workTicks!.TryGetValue(threadId, out long w);
                                _workTicks[threadId] = w + work;
                                _allocBytes!.TryGetValue(threadId, out long a);
                                _allocBytes[threadId] = a + alloc;
                            }
                        }
                        catch (Exception ex)
                        {
                            // Die erste Ausnahme gewinnt; alle Threads brechen danach kontrolliert ab.
                            Interlocked.CompareExchange(ref _error, Failure(ex, _area, k), null);
                        }
                        finally
                        {
                            // Abschlusszähler auch im Fehlerfall zurückgeben, sonst wartet der Aufrufer ewig.
                            Interlocked.Decrement(ref _pending);
                        }
                    }
                }
                finally
                {
                    Interlocked.Decrement(ref _working);
                }
            }

            /// <summary>Nach der Worker-Barriere: die nie geholten Stücke als abgebrochen verbuchen.</summary>
            public void FinishFailed() => Volatile.Write(ref _pending, 0);
        }

        public WorkerPool(int workers, WorkerPool? previous)
        {
            previous?.Retire();
            Workers = workers;
            for (int w = 0; w < workers; w++)
            {
                int worker = w;
                new Thread(() => Loop(worker)) { IsBackground = true, Name = $"Kringelheim-Sim-{w + 1}" }.Start();
            }
        }

        public int Workers { get; }
        private volatile bool _retired;

        private void Retire()
        {
            _retired = true;
            Interlocked.Increment(ref _generation);
            lock (_sleepLock) Monitor.PulseAll(_sleepLock);
        }

        public void Run(int threads, int items, Action<int> body, bool diagnostic, AreaInfo area)
        {
            var round = new Round(items, body, threads, diagnostic, area);
            Volatile.Write(ref _round, round);
            Interlocked.Increment(ref _generation);
            if (Volatile.Read(ref _sleeping) > 0) lock (_sleepLock) Monitor.PulseAll(_sleepLock);

            long wallStart = Stopwatch.GetTimestamp();
            round.Work(Environment.CurrentManagedThreadId); // der Aufrufer rechnet mit
            var spin = new SpinWait();
            while (!round.Done) spin.SpinOnce(-1);
            long wall = Stopwatch.GetTimestamp() - wallStart;

            // Alle Helfer sind jetzt aus der Runde heraus; offene, nie geholte Stücke als abgebrochen zählen.
            if (round.Failed) round.FinishFailed();

            if (diagnostic)
            {
                var (ids, counts) = round.Participation();
                var (work, alloc) = round.WorkStats();
                (_diagnosticRounds ??= new List<DiagnosticRound>()).Add(new DiagnosticRound(
                    threads, ids, area.SystemName, area.Operation, items, Environment.CurrentManagedThreadId, counts,
                    work, alloc, wall));
            }

            if (round.Error is { } error) throw error;
        }

        private void Loop(int index)
        {
            int seen = Volatile.Read(ref _generation);
            while (!_retired)
            {
                long until = Stopwatch.GetTimestamp() + SpinTicks;
                while (Volatile.Read(ref _generation) == seen && Stopwatch.GetTimestamp() < until) Thread.SpinWait(20);
                if (Volatile.Read(ref _generation) == seen)
                {
                    lock (_sleepLock)
                    {
                        Interlocked.Increment(ref _sleeping);
                        while (Volatile.Read(ref _generation) == seen) Monitor.Wait(_sleepLock);
                        Interlocked.Decrement(ref _sleeping);
                    }
                }
                seen = Volatile.Read(ref _generation);
                if (_retired) return;
                var round = Volatile.Read(ref _round);
                if (round != null && round.Allows(index)) round.Work(Environment.CurrentManagedThreadId);
            }
        }
    }
}
