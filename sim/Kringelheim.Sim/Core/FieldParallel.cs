using System.Diagnostics;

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

    private static WorkerPool? _pool;
    private static readonly object PoolLock = new();
    [ThreadStatic] private static bool _inside;

    /// <summary>Ruft <paramref name="body"/> mit Teilbereichen [start, end) von 0..<paramref name="count"/> auf.</summary>
    public static void For(int count, Action<int, int> body)
    {
        int threads = Math.Min(MaxThreads, count / MinChunk);
        if (threads <= 1) { body(0, count); return; }
        // Etwas mehr Stücke als Kerne, damit ungleich teure Bereiche (Meer, Land) sich ausgleichen
        int chunks = threads * 3;
        int size = (count + chunks - 1) / chunks;
        Run(threads, chunks, (k) =>
        {
            int start = k * size;
            if (start < count) body(start, Math.Min(count, start + size));
        });
    }

    /// <summary>Ruft <paramref name="body"/> für 0..<paramref name="count"/>-1 auf (z. B. je Pflanzenart).</summary>
    public static void ForEach(int count, Action<int> body)
    {
        int threads = Math.Min(MaxThreads, count);
        if (threads <= 1) { for (int i = 0; i < count; i++) body(i); return; }
        Run(threads, count, body);
    }

    private static void Run(int threads, int items, Action<int> body)
    {
        // Mehrere Simulationen gleichzeitig (z. B. Langzeitläufe im Runner) teilen sich den Pool nicht:
        // wer ihn gerade nicht bekommt, rechnet selbst nacheinander.
        // Ebenso, wer schon mitten in einer verteilten Arbeit steckt (verschachtelter Aufruf).
        if (_inside || !Monitor.TryEnter(PoolLock)) { for (int i = 0; i < items; i++) body(i); return; }
        _inside = true;
        try
        {
            var pool = _pool;
            if (pool == null || pool.Workers < threads - 1) _pool = pool = new WorkerPool(threads - 1, pool);
            pool.Run(items, body);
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
            private int _next, _pending;

            public Round(int items, Action<int> body) { _items = _pending = items; _body = body; }

            public bool Done => Volatile.Read(ref _pending) <= 0;

            public void Work()
            {
                while (true)
                {
                    int k = Interlocked.Increment(ref _next) - 1;
                    if (k >= _items) return;
                    _body(k);
                    Interlocked.Decrement(ref _pending);
                }
            }
        }

        public WorkerPool(int workers, WorkerPool? previous)
        {
            previous?.Retire();
            Workers = workers;
            for (int w = 0; w < workers; w++)
                new Thread(Loop) { IsBackground = true, Name = $"Kringelheim-Sim-{w + 1}" }.Start();
        }

        public int Workers { get; }
        private volatile bool _retired;

        private void Retire()
        {
            _retired = true;
            Interlocked.Increment(ref _generation);
            lock (_sleepLock) Monitor.PulseAll(_sleepLock);
        }

        public void Run(int items, Action<int> body)
        {
            var round = new Round(items, body);
            Volatile.Write(ref _round, round);
            Interlocked.Increment(ref _generation);
            if (Volatile.Read(ref _sleeping) > 0) lock (_sleepLock) Monitor.PulseAll(_sleepLock);

            round.Work(); // der Aufrufer rechnet mit
            var spin = new SpinWait();
            while (!round.Done) spin.SpinOnce(-1);
        }

        private void Loop()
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
                Volatile.Read(ref _round)?.Work();
            }
        }
    }
}
