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

    public void Step()
    {
        foreach (var s in _systems) s.Tick(World);
        World.Tick++;
    }

    /// <returns>Anzahl ausgeführter Ticks.</returns>
    public int Advance(double deltaSeconds, int maxTicksPerCall = 8)
    {
        if (Paused) return 0;
        _accumulator += deltaSeconds * Speed;
        double dt = 1.0 / TicksPerSecond;
        int n = 0;
        while (_accumulator >= dt && n < maxTicksPerCall) { Step(); _accumulator -= dt; n++; }
        if (n == maxTicksPerCall) _accumulator = Math.Min(_accumulator, dt); // Spirale verhindern
        return n;
    }
}
