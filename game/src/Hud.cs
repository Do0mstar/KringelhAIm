using System.Linq;
using Godot;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Game;

/// <summary>Beobachter-HUD: Datum, Jahreszeit, Wetter, Tempo.</summary>
public partial class Hud : Label
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    private SimulationHost _host = null!;

    private static readonly string[] SeasonNames = { "Frühling", "Sommer", "Herbst", "Winter" };

    private Observer? _observer;

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _observer = GetNodeOrNull<Observer>("../../Observer");
        // "-- --ohne-hud": alle Anzeigen ausblenden, für freie Prüfbilder (erst nach den _Ready der anderen Knoten)
        if (Switches.Has("--ohne-hud")) Callable.From(() =>
        {
            foreach (var layer in GetTree().Root.FindChildren("*", "CanvasLayer", recursive: true, owned: false)) ((CanvasLayer)layer).Visible = false;
        }).CallDeferred();
        _warnings = string.Concat(Switches.Problems.Select(p => $"\nACHTUNG: {p}"));
    }

    private string _warnings = "";

    /// <summary>F3 blendet die Bildrate ein und aus.</summary>
    public bool ShowFps { get; private set; } = Switches.Has("--fps");
    private double _fpsTimer;
    private string _fps = "";

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F3 }) ShowFps = !ShowFps;
    }

    /// <summary>Bildrate und Bildzeit, zweimal je Sekunde aufgefrischt, damit die Zahl lesbar bleibt.</summary>
    private string Fps(double delta)
    {
        if (!ShowFps) return "";
        _fpsTimer -= delta;
        if (_fpsTimer <= 0)
        {
            _fpsTimer = 0.5;
            double fps = Engine.GetFramesPerSecond();
            _fps = $"   {fps:0} FPS ({(fps > 0 ? 1000.0 / fps : 0):0.0} ms)";
        }
        return _fps;
    }
    public override void _Process(double delta)
    {
        var s = _host.Sim;
        var d = s.World.Date;
        var w = s.World.Ecology.Weather;
        string weather = w.Kind switch
        {
            WeatherKind.Rain => "Regen", WeatherKind.Snow => "Schnee", WeatherKind.Cloudy => "bewölkt", _ => "klar",
        };
        string spell = (w.IsDrought ? " · Dürre" : w.IsRainySeason ? " · Regenzeit" : "") + $" · {Views.DayNightLight.WindText(w)}" + (w.Mist > 0.3f ? " · Nebel" : "");
        float tod = s.World.Calendar.TimeOfDay(s.World.Tick) * 24f;
        Text = $"Jahr {d.Year + 1} · {SeasonNames[(int)d.Season]}, Tag {d.DayOfSeason + 1}, {(int)tod:00}:{(int)(tod % 1 * 60):00}   " +
               $"{weather}, {EcologyState.ToCelsius(w.Temperature):0} °C{spell}   " +
               $"Tempo x{s.Speed}{(!s.Paused && _host.ActualSpeed < s.Speed * 0.9 ? $" (erreicht x{_host.ActualSpeed:0})" : "")}{(s.Paused ? " (Pause)" : "")}   Seed {s.World.Seed}{Fps(delta)}\n" +
               "WASD schwenken · Rad zoomen · Q/E drehen · Klick: Infos · Rechtsklick: Spielfigur hinschicken · P Spielfigur · F folgen · L Lager setzen · G Äcker · B Bauen · N Boote · K Chronik · C Kurven · X Schnitt · F3 FPS · F9 Zuschauer (Handy) · Leertaste Pause · 1–4 Tempo" +
               (_observer?.StorageMode == true ? "\nLAGER-MODUS: Linksklick macht ein bekanntes Feld zum Lager oder hebt es auf · L oder Esc beendet" : "") +
               (_observer?.FarmMode == true ? $"\nACKER-MODUS ({_observer.FarmCropName}): Ziehen plant Äcker (Klick auf einen Acker hebt ihn auf) · Umschalt+Ziehen entfernt · Strg+Klick: Dringlichkeit · Tab Pflanze · Esc/Rücktaste/Rechtsklick bricht ab · G beendet" : "") +
               (_observer?.BoatMode == true ? "\nBOOT-MODUS: Linksklick auf ein Uferfeld neben tiefem Wasser plant ein Boot (8 Holz), Klick auf ein Boot nimmt es zurück · Strg+Klick: Dringlichkeit · N oder Esc beendet" : "") +
               (_observer?.BuildMode == true ? $"\nBAU-MODUS: {Observer.PartName(_observer.BuildKind)} aus {_observer.BuildMaterialName}, Dringlichkeit {_observer.BuildUrgency} · Ziehen plant · Umschalt+Ziehen entfernt · Strg+Klick: Dringlichkeit · Tab Bauteil · M Material · U Dringlichkeit · Esc/Rücktaste/Rechtsklick bricht ab · B beendet" : "") +
               (_observer?.Dragging == true && _observer.DragInfo.Length > 0 ? $"\n→ {_observer.DragInfo}" : "") + _warnings;
    }
}
