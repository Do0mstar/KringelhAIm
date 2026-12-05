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
    [Export] public ulong Seed { get; set; } = 1337;
    [Export] public int WorldWidth { get; set; } = 96;
    [Export] public int WorldHeight { get; set; } = 96;
    [Export] public double TicksPerSecond { get; set; } = 10;
    /// <summary>Tage, die die Welt vor dem ersten Bild schon durchläuft, damit sie eingeschwungen ist.</summary>
    [Export] public int WarmupDays { get; set; } = 8;
    /// <summary>Versuch zu ADR 0010: ein paar rechteckige Häuser auf dem Bauraster.</summary>
    [Export] public bool DemoBuildings { get; set; } = true;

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
        Sim = SimulationSetup.CreateStandard(WorldWidth, WorldHeight, Seed, TicksPerSecond, demoBuildings: DemoBuildings);
        // Vorlauf bis zum Morgen (9 Uhr) des letzten Vorlauftags
        long warmup = (long)((WarmupDays + 0.375) * Sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < warmup; i++) Sim.Step();
    }

    public override void _Process(double delta)
    {
        // Zeitbudget je Bild: bei x100 lieber etwas langsamer als ruckelig
        int n = Sim.Advance(delta, maxTicksPerCall: 64, budgetMs: FrameBudgetMs);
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
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        switch (k.Keycode)
        {
            case Key.Space: Sim.Paused = !Sim.Paused; break;
            case Key.Key1: Sim.Speed = 1; break;
            case Key.Key2: Sim.Speed = 3; break;
            case Key.Key3: Sim.Speed = 10; break;
            case Key.Key4: Sim.Speed = 100; break;
        }
    }
}
