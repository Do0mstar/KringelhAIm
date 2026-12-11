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
    }

    public override void _Ready()
    {
        // für Leistungsmessungen: "-- --messen=N" (siehe PerfProbe)
        if (PerfProbe.Seconds != null) AddChild(new PerfProbe());
        // "-- --tempo=20": mit diesem Tempo starten (Messungen, Bildprüfungen)
        if (System.Linq.Enumerable.FirstOrDefault(OS.GetCmdlineUserArgs(), a => a.StartsWith("--tempo="))?[8..] is { } t
            && double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var speed))
            Sim.Speed = speed;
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
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        switch (k.Keycode)
        {
            case Key.Space: Sim.Paused = !Sim.Paused; break;
            case Key.Key1: Sim.Speed = 1; break;
            case Key.Key2: Sim.Speed = 4; break;
            case Key.Key3: Sim.Speed = 20; break;
            case Key.Key4: Sim.Speed = 100; break;
        }
    }
}
