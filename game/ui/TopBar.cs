using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;

namespace Kringelheim.Game.Ui;

/// <summary>Obere Leiste (ADR 0017): Datum und Wetter links, Dorfwerte in der Mitte, Zeitknöpfe, Hilfe und Menü rechts.</summary>
public partial class TopBar : PanelContainer
{
    [Signal] public delegate void HelpRequestedEventHandler();
    [Signal] public delegate void MenuRequestedEventHandler();

    private SimulationHost _host = null!;
    private Label _date = null!, _time = null!, _weather = null!, _wind = null!, _people = null!, _food = null!;
    private TextureRect _weatherIcon = null!;
    private Control _village = null!;
    private Button _pause = null!;
    private readonly List<(double Speed, Button Button)> _speeds = new();
    private readonly Dictionary<string, Texture2D> _symbols = new();
    private double _timer;

    public override void _Ready()
    {
        _date = GetNode<Label>("%DateLabel");
        _time = GetNode<Label>("%TimeLabel");
        _weather = GetNode<Label>("%WeatherLabel");
        _wind = GetNode<Label>("%WindLabel");
        _weatherIcon = GetNode<TextureRect>("%WeatherIcon");
        _village = GetNode<Control>("%Village");
        _people = GetNode<Label>("%PeopleLabel");
        _food = GetNode<Label>("%FoodLabel");
        _pause = GetNode<Button>("%PauseButton");
        GetNode<Button>("%HelpButton").Pressed += () => EmitSignal(SignalName.HelpRequested);
        GetNode<Button>("%MenuButton").Pressed += () => EmitSignal(SignalName.MenuRequested);
        foreach (string s in new[] { "sonne", "mond", "wolke", "regen", "schnee", "nebel" })
            _symbols[s] = GD.Load<Texture2D>($"res://assets/ui/symbole/{s}.svg");
    }

    public void Setup(SimulationHost host)
    {
        _host = host;
        _pause.Pressed += () => { _host.TogglePause(); UpdateTime(); };
        var box = GetNode<Container>("%Speeds");
        for (int i = 0; i < SimulationHost.Speeds.Length; i++)
        {
            double speed = SimulationHost.Speeds[i];
            var b = new Button
            {
                Text = $"x{speed:0}", ToggleMode = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(84, 0),
                TooltipText = $"Tempo x{speed:0} (Taste {i + 1})",
            };
            b.Pressed += () => { _host.SetSpeed(speed); UpdateTime(); };
            // Kürzel klein in der Ecke des Knopfs
            var key = new Label { Text = $"{i + 1}", ThemeTypeVariation = "PaperLabel", HorizontalAlignment = HorizontalAlignment.Right };
            key.AddThemeFontSizeOverride("font_size", 15);
            key.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
            key.GrowHorizontal = GrowDirection.Begin;
            key.OffsetRight = -9;
            key.OffsetTop = 4;
            b.AddChild(key);
            box.AddChild(b);
            _speeds.Add((speed, b));
        }
        UpdateValues();
    }

    public override void _Process(double delta)
    {
        UpdateTime();
        // die Texte ändern sich langsam: viermal je Sekunde reicht
        _timer -= delta;
        if (_timer > 0) return;
        _timer = 0.25;
        UpdateValues();
    }

    /// <summary>Knöpfe folgen dem Zustand der Simulation, egal ob Maus, Taste oder Startschalter ihn geändert hat.</summary>
    private void UpdateTime()
    {
        var sim = _host.Sim;
        _pause.SetPressedNoSignal(sim.Paused);
        foreach (var (speed, button) in _speeds) button.SetPressedNoSignal(!sim.Paused && sim.Speed == speed);
    }

    private void UpdateValues()
    {
        var world = _host.Sim.World;
        var d = world.Date;
        float hours = world.Calendar.TimeOfDay(world.Tick) * 24f;
        bool night = hours is < 6f or >= 20f;
        _date.Text = $"{Words.SeasonName(d.Season)}, Tag {d.DayOfSeason + 1}";
        _time.Text = $"Jahr {d.Year + 1} · {(int)hours:00}:{(int)(hours % 1 * 60):00} Uhr";

        var w = world.Ecology.Weather;
        _weather.Text = $"{Words.Sky(w, night)}, {Words.Warmth(w)}" + (w.IsDrought ? " · Dürre" : w.IsRainySeason ? " · Regenzeit" : "");
        _wind.Text = DayNightLight.WindWords(w) + (w.Mist > 0.3f ? " · Nebel" : "");
        _weatherIcon.Texture = _symbols[Words.WeatherSymbol(w, night)];

        _village.Visible = world.Village.HasArrived;
        int people = world.Village.Members.Count(m => m.Alive);
        _people.Text = people == 1 ? "1 Förmling" : $"{people} Förmlinge";
        _food.Text = Words.Food(Words.FoodDays(world));
    }
}
