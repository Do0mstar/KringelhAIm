using Godot;

namespace Kringelheim.Game.Ui;

/// <summary>
/// Wurzel der Benutzeroberfläche (ADR 0017): verbindet Leiste und Fenster mit dem Spiel und verteilt Esc, F1, F3 und C.
/// Steht in Main.tscn als letzter Knoten und bekommt Tasten deshalb vor dem <see cref="Observer"/>.
/// </summary>
public partial class GameUi : CanvasLayer
{
    [Export] public NodePath HostPath { get; set; } = "../SimulationHost";
    [Export] public NodePath ObserverPath { get; set; } = "../Observer";

    private Observer _observer = null!;
    private PauseMenu _pause = null!;
    private HelpWindow _help = null!;
    private DevView _dev = null!;
    private InfoWindow _info = null!;
    private bool _hidden;

    public override void _Ready()
    {
        var host = GetNode<SimulationHost>(HostPath);
        _observer = GetNode<Observer>(ObserverPath);
        _pause = GetNode<PauseMenu>("PauseMenu");
        _help = GetNode<HelpWindow>("HelpWindow");
        _dev = GetNode<DevView>("DevView");
        _info = GetNode<InfoWindow>("InfoWindow");
        var bar = GetNode<TopBar>("TopBar");
        bar.Setup(host);
        _dev.Setup(host, _observer);
        _info.Setup(_observer, host);
        GetNode<ToolBar>("Werkzeugleiste").Setup(_observer, host);
        _pause.Setup(_observer);
        bar.HelpRequested += ToggleHelp;
        bar.MenuRequested += _pause.Open;
        _pause.HelpRequested += ToggleHelp;

        // "-- --ohne-hud": alle Anzeigen ausblenden, für freie Prüfbilder (erst nach den _Ready der anderen Knoten)
        _hidden = Switches.Has("--ohne-hud");
        if (_hidden) Callable.From(() =>
        {
            foreach (var layer in GetTree().Root.FindChildren("*", "CanvasLayer", recursive: true, owned: false)) ((CanvasLayer)layer).Visible = false;
        }).CallDeferred();

        // für Prüfbilder: den Stern des gewählten Förmlings öffnen, sobald die Auswahl steht
        if (WorldBuilder.StarProbe is "gefuehl" or "vermutung")
            GetTree().CreateTimer(0.1).Timeout += () => _info.OeffneStern(WorldBuilder.StarProbe == "vermutung");

        // "-- --fenster=hilfe", "=pause" oder "=laden": Fenster beim Start öffnen, für Prüfbilder
        switch (_hidden ? null : Switches.Text("--fenster"))
        {
            case "hilfe": ToggleHelp(); break;
            // kurz warten: im allerersten Bild fehlen Förmlinge und Schnitt-Ansicht noch
            case "laden": GetTree().CreateTimer(1.0).Timeout += _pause.OpenList; break;
            case "pause": GetTree().CreateTimer(1.0).Timeout += _pause.Open; break;
        }
    }

    private void ToggleHelp() => _help.Visible = !_help.Visible;

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("ui_step_back")) StepBack();
        else if (e.IsActionPressed("toggle_help")) ToggleHelp();
        else if (e.IsActionPressed("toggle_dev_view")) _dev.Toggle();
        else if (e.IsActionPressed("cycle_charts")) _dev.CycleChart();
        else return;
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Esc stufenweise: Fenster schließen, Ziehen abbrechen, Modus beenden, Auswahl aufheben, Pausemenü.</summary>
    private void StepBack()
    {
        if (_help.Visible) _help.Hide();
        else if (_pause.CloseList()) { }
        else if (_pause.Visible) _pause.Close();
        else if (!_observer.StepBack() && !_hidden) _pause.Open(); // ohne HUD bliebe das Spiel sonst unsichtbar stehen
    }
}
