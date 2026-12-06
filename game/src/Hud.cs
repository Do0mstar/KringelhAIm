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
        string spell = w.IsDrought ? " · Dürre" : w.IsRainySeason ? " · Regenzeit" : "";
        float tod = s.World.Calendar.TimeOfDay(s.World.Tick) * 24f;
        Text = $"Jahr {d.Year + 1} · {SeasonNames[(int)d.Season]}, Tag {d.DayOfSeason + 1}, {(int)tod:00}:{(int)(tod % 1 * 60):00}   " +
               $"{weather}, {EcologyState.ToCelsius(w.Temperature):0} °C{spell}   " +
               $"Tempo x{s.Speed}{(!s.Paused && _host.ActualSpeed < s.Speed * 0.9 ? $" (erreicht x{_host.ActualSpeed:0})" : "")}{(s.Paused ? " (Pause)" : "")}   Seed {s.World.Seed}\n" +
               "WASD schwenken · Rad zoomen · Q/E drehen · Klick: Infos · Rechtsklick: Spielfigur hinschicken · P Spielfigur · F folgen · L Lager setzen · G Äcker · B Bauen · K Chronik · C Kurven · X Schnitt · Leertaste Pause · 1–4 Tempo" +
               (_observer?.StorageMode == true ? "\nLAGER-MODUS: Linksklick macht ein bekanntes Feld zum Lager oder hebt es auf · L oder Esc beendet" : "") +
               (_observer?.FarmMode == true ? $"\nACKER-MODUS ({_observer.FarmCropName}): Linksklick plant einen Acker oder hebt ihn auf · Umschalt+Klick: Dringlichkeit · Tab: Pflanze · G oder Esc beendet" : "") +
               (_observer?.BuildMode == true ? $"\nBAU-MODUS: {Observer.PartName(_observer.BuildKind)} aus {_observer.BuildMaterialName}, Dringlichkeit {_observer.BuildUrgency} · Ziehen plant · Umschalt+Klick entfernt · Strg+Klick: Dringlichkeit · Tab Bauteil · M Material · U Dringlichkeit · B oder Esc beendet" : "");
    }
}
