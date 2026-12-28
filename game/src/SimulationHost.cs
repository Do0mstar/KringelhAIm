using Godot;
using Kringelheim.Sim;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>
/// Einzige Brücke zwischen Godot und dem Simulationskern: besitzt die Simulation
/// und treibt sie mit festem Zeitschritt an. Alle Views lesen von hier.
/// </summary>
public partial class SimulationHost : Node
{
    public Simulation Sim { get; private set; } = null!;

    [Signal] public delegate void TickedEventHandler(long tick);

    /// <summary>So viele Millisekunden darf die Simulation je Bild rechnen.</summary>
    [Export] public double FrameBudgetMs { get; set; } = 10;
    /// <summary>Tatsächlich erreichtes Tempo (geglättet); kann bei hohem Tempo unter dem Sollwert liegen.</summary>
    public double ActualSpeed { get; private set; }
    private double _measuredSpeed, _windowTime;
    private int _windowTicks;

    public override void _EnterTree()
    {
        // In _EnterTree, damit die Welt existiert, bevor Views in _Ready darauf zugreifen.
        // Normalerweise hat der Ladebildschirm sie schon gebaut; startet man Main.tscn direkt, kurz selbst bauen.
        Sim = WorldBuilder.Prepared ?? WorldBuilder.Build(warmupDays: 8);
        WorldBuilder.Prepared = null;
        // P1a (Option A, freigegeben): Wahrnehmung zu Tickbeginn parallel; Förmlinge bleiben am seriellen Pfad.
        // "-- --wahrnehmung=seriell" schaltet für Vergleichsmessungen auf den alten Pfad zurück.
        if (Sim.Creatures != null) Sim.Creatures.SnapshotPerception = Switches.Text("--wahrnehmung") != "seriell";
    }

    public override void _Ready()
    {
        Switches.Report();
        // für Leistungsmessungen: "-- --messen=N" (siehe PerfProbe)
        if (PerfProbe.Seconds != null) AddChild(new PerfProbe());
        // "-- --tempo=20": mit diesem Tempo starten (Messungen, Bildprüfungen)
        if (Switches.Number("--tempo") is { } speed) Sim.Speed = speed;
    }

    public override void _Process(double delta)
    {
        // Zeitbudget je Bild: bei x100 lieber etwas langsamer als ruckelig
        int n = 0;
        PerfProbe.Time("Simulation", () => n = Sim.Advance(delta, maxTicksPerCall: 64, budgetMs: FrameBudgetMs));
        // tatsächlich erreichtes Tempo für die Anzeige, gemessen über halbe Sekunden
        if (Sim.Paused || Sim.Speed != _measuredSpeed) { _measuredSpeed = Sim.Speed; ActualSpeed = Sim.Speed; _windowTicks = 0; _windowTime = 0; }
        _windowTicks += n;
        _windowTime += delta;
        if (_windowTime >= 0.5)
        {
            ActualSpeed = _windowTicks / (_windowTime * Sim.TicksPerSecond);
            _windowTicks = 0; _windowTime = 0;
        }
        if (n > 0) EmitSignal(SignalName.Ticked, Sim.World.Tick);
        // Log alle zwei Sekunden auf die Platte, damit bei einem Absturz wenig fehlt
        _flushTimer -= delta;
        if (_flushTimer <= 0) { _flushTimer = 2; Sim.World.Log.Flush(); }
    }

    private double _flushTimer = 2;

    public override void _ExitTree() => WorldBuilder.LogFile?.Flush();

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest || what == NotificationCrash) WorldBuilder.LogFile?.Dispose();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("time_pause")) TogglePause();
        for (int i = 0; i < Speeds.Length; i++)
            if (e.IsActionPressed($"time_speed_{i + 1}")) SetSpeed(Speeds[i]);
    }

    /// <summary>Wählbare Tempi, in der Reihenfolge der Tasten 1–4 und der Zeitknöpfe.</summary>
    public static readonly double[] Speeds = { 1, 4, 20, 100 };

    public void TogglePause() => Sim.Paused = !Sim.Paused;

    /// <summary>Tempo wählen; hebt eine Pause auf.</summary>
    public void SetSpeed(double speed)
    {
        Sim.Speed = speed;
        Sim.Paused = false;
    }
}
