using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Game.Ui;

/// <summary>Entwickleransicht (F3 oder Startschalter --fps): Bildrate, Seed, Tick, Tempo, alle Zahlen, Schalter-Warnungen und Populationskurven (C wechselt die Gruppe).</summary>
public partial class DevView : PanelContainer
{
    private SimulationHost _host = null!;
    private Label _numbers = null!;
    private PopulationChart _chart = null!;
    private double _timer;

    public override void _Ready()
    {
        _numbers = GetNode<Label>("%Numbers");
        _chart = GetNode<PopulationChart>("%Chart");
        Visible = Switches.Has("--fps");
        var warnings = GetNode<Label>("%Warnings");
        warnings.Text = string.Join("\n", Switches.Problems.Select(p => $"ACHTUNG: {p}"));
        warnings.Visible = warnings.Text.Length > 0;
    }

    public void Setup(SimulationHost host)
    {
        _host = host;
        _chart.Sim = host.Sim;
    }

    public void Toggle()
    {
        Visible = !Visible;
        _timer = 0;
    }

    /// <summary>Nächste Kurvengruppe, zuletzt aus; die Kurven gibt es nur in der offenen Entwickleransicht.</summary>
    public void CycleChart()
    {
        if (!Visible) return;
        _chart.Cycle();
        _timer = 0;
    }

    public override void _Process(double delta)
    {
        // viermal je Sekunde, damit die Zahlen lesbar bleiben
        if (!Visible || (_timer -= delta) > 0) return;
        _timer = 0.25;
        var s = _host.Sim;
        var world = s.World;
        var w = world.Ecology.Weather;
        double fps = Engine.GetFramesPerSecond();
        string speed = $"x{s.Speed:0.#}" + (s.Paused ? " (Pause)" : $", erreicht x{_host.ActualSpeed:0.0}");
        _numbers.Text =
            $"{fps:0} FPS ({(fps > 0 ? 1000.0 / fps : 0):0.0} ms)\n" +
            $"Seed {world.Seed} · Tick {world.Tick}\n" +
            $"Tempo {speed}\n" +
            $"Temperatur {EcologyState.ToCelsius(w.Temperature):0.0} °C · Niederschlag {w.Precipitation:0.00}\n" +
            $"{DayNightLight.WindText(w)}\n" +
            $"Großwetterlage {w.Spell:0.00} · Nebel {w.Mist:0.00}\n" +
            $"Förmlinge {world.Village.Members.Count(m => m.Alive)} · Tiere {world.Creatures.All.Count(c => c.Alive)}\n" +
            $"Essen im Lager {world.Village.StorageFood:0} (reicht {Words.FoodDays(world):0.0} Tage)";
        // nach kürzerem Text wieder schrumpfen
        Size = Vector2.Zero;
    }
}
