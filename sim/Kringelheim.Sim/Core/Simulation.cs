namespace Kringelheim.Sim.Core;

/// <summary>
/// Fester Zeitschritt: die Simulation tickt unabhängig von der Framerate.
/// Die Präsentation ruft <see cref="Advance"/> mit der echten Frame-Zeit auf.
/// </summary>
public sealed class Simulation
{
    private readonly List<ISimSystem> _systems = new();
    private double _accumulator;

    public Simulation(World world, double ticksPerSecond = 10)
    {
        World = world;
        TicksPerSecond = ticksPerSecond;
    }

    public World World { get; }
    public double TicksPerSecond { get; set; }
    public double Speed { get; set; } = 1.0;
    public bool Paused { get; set; }

    /// <summary>Anteil bis zum nächsten Tick (0..1), zum Interpolieren in der Darstellung.</summary>
    public double Alpha => _accumulator * TicksPerSecond;

    /// <summary>Populationskurven (falls aufgezeichnet).</summary>
    public Statistics? Statistics { get; set; }
    /// <summary>Das Lebewesen-System (falls vorhanden), z. B. für Wahrnehmung im Beobachter.</summary>
    public Lebewesen.CreatureSystem? Creatures { get; set; }

    public Simulation Add(ISimSystem system) { _systems.Add(system); return this; }

    /// <summary>Die Systeme in Ausführungsreihenfolge (z. B. zum Messen der Rechenzeit).</summary>
    public IReadOnlyList<ISimSystem> Systems => _systems;

    public Simulation InsertBefore(ISimSystem anchor, ISimSystem system)
    {
        int i = _systems.IndexOf(anchor);
        _systems.Insert(i < 0 ? _systems.Count : i, system);
        return this;
    }

    /// <summary>
    /// Optionale Zeitmessung je System (für Leistungsmessungen ohne Bildschirm).
    /// Ist sie gesetzt, summiert <see cref="Step"/> die verbrauchte Zeit je System in Stopwatch-Ticks.
    /// </summary>
    public long[]? SystemTimings { get; private set; }

    public void EnableTimings() => SystemTimings = new long[_systems.Count];

    public void Step()
    {
        if (SystemTimings is { } timings)
        {
            for (int i = 0; i < _systems.Count; i++)
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                _systems[i].Tick(World);
                timings[i] += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            }
        }
        else
        {
            foreach (var s in _systems) s.Tick(World);
        }
        World.Tick++;
    }

    /// <summary>
    /// Rechnet die fälligen Ticks: höchstens <paramref name="maxTicksPerCall"/> und nur so viele, wie in
    /// <paramref name="budgetMs"/> Millisekunden passen. Was nicht passt, verfällt, damit das Bild flüssig
    /// bleibt; das Tempo liegt dann etwas unter dem Sollwert.
    /// </summary>
    /// <returns>Anzahl ausgeführter Ticks.</returns>
    public int Advance(double deltaSeconds, int maxTicksPerCall = 8, double budgetMs = double.PositiveInfinity)
    {
        if (Paused) return 0;
        _accumulator += deltaSeconds * Speed;
        double dt = 1.0 / TicksPerSecond;
        int n = 0;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        while (_accumulator >= dt && n < maxTicksPerCall)
        {
            Step(); _accumulator -= dt; n++;
            if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds >= budgetMs) break;
        }
        if (_accumulator >= dt) _accumulator = Math.Min(_accumulator, dt); // Spirale verhindern
        return n;
    }
}
