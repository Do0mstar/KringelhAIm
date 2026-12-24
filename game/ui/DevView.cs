using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Game.Ui;

/// <summary>Entwickleransicht (F3 oder Startschalter --fps): Bildrate, Seed, Tick, Tempo, alle Zahlen, Schalter-Warnungen und Populationskurven (C wechselt die Gruppe).</summary>
public partial class DevView : PanelContainer
{
    private SimulationHost _host = null!;
    private Observer _observer = null!;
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

    public void Setup(SimulationHost host, Observer observer)
    {
        _host = host;
        _observer = observer;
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

    /// <summary>
    /// Zahlen zum Beziehungsstern: die sechs Empfindungen in der Reihenfolge des Sterns, Vertrautheit, Groll und das stärkste
    /// Erlebnis. Zeigt auch, was die Spielfigur nicht wissen kann.
    /// </summary>
    private static string Beziehungen(Sim.Core.World w, Sim.Dorf.Foermling f)
    {
        string Line(string head, Sim.Dorf.Bond b) =>
            $"\n{head}: " + string.Join("/", System.Enum.GetValues<Sim.Dorf.Feeling>().Select(x => b.Knows(x) ? $"{b.Of(x, w.Tick, w.Calendar):0}" : "?")) +
            $" · vertraut {b.Familiarity:0.00}" + (b.GrudgeAt(w.Tick, w.Calendar) is { } g ? $" · Groll {g.Strength:0} ({g.Cause})" : "") +
            (b.Strongest(w.Tick, w.Calendar) is { } e ? $" · {e.Kind} ×{e.Weight:0.00}" : "");
        var text = f.Bonds.Count > 0 ? "\nRomantik/Zuneigung/Vertrauen/Verbundenheit/Fürsorge/Respekt" : "";
        foreach (var (id, b) in f.Bonds.OrderBy(b => b.Key).Take(8))
            text += Line($"{f.Name} → {b.Name} (Chemie {w.Village.Social.Chemistry(w.Seed, f.Id, id):0})", b);
        if (w.Village.Player is { } me && me != f && me.Guesses.TryGetValue((f.Id, me.Id), out var guess)) text += Line("vermutet", guess);
        return text;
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
        // die Rohwerte der Auswahl, damit das Infofenster für Spieler ohne Zahlen auskommt (ADR 0017)
        var tier = _observer.Auswahl;
        int feld = _observer.Feldauswahl;
        if (tier != null)
            _numbers.Text += $"\nAuswahl {tier.Species.Name}: Hunger {tier.Hunger:0.00} · Durst {tier.Thirst:0.00} · Müde {tier.Tiredness:0.00} · Gesundheit {tier.Health:0.00}";
        if (tier is Sim.Dorf.Foermling person) _numbers.Text += Beziehungen(world, person);
        else if (tier == null && feld >= 0)
        {
            var e = world.Ecology;
            _numbers.Text += $"\nAuswahl Feld {feld} · Schicht {world.Terrain.Layers[feld]} · Wind {e.WindExposure[feld]:0.00} · Feuchte {e.Moisture[feld]:0.00} · Wassertiefe {e.WaterDepth[feld]:0.00}";
        }
        // nach kürzerem Text wieder schrumpfen
        Size = Vector2.Zero;
    }
}
