using Godot;

namespace Kringelheim.Game;

/// <summary>Startmenü: Neues Spiel startet den Ladebildschirm (Boot), Einstellungen öffnet ein eigenes Fenster,
/// Beenden schließt das Spiel. "Spielstand laden" bleibt ausgegraut, bis es ein Speicherformat gibt (docs/offene-punkte.md).</summary>
public partial class StartMenu : Control
{
	private Control _hauptFenster = null!;
	private Control _einstellungenFenster = null!;
	private Button _neuesSpiel = null!;
	private Button _einstellungen = null!;
	private CheckButton _schnellstart = null!;

	public override void _Ready()
	{
		GameSettings.Load();
		GameSettings.Apply();

		// Knöpfe über ihren Pfad im Szenenbaum holen, ausgehend von diesem Node.
		_hauptFenster = GetNode<Control>("Fenster");
		_neuesSpiel = GetNode<Button>("Fenster/Rand/Liste/NeuesSpiel");
		_einstellungen = GetNode<Button>("Fenster/Rand/Liste/Einstellungen");
		var beenden = GetNode<Button>("Fenster/Rand/Liste/Beenden");

		_einstellungenFenster = GetNode<Control>("Einstellungsfenster");
		_schnellstart = GetNode<CheckButton>("Einstellungsfenster/Rand/Liste/Schnellstart");
		var vollbild = GetNode<CheckButton>("Einstellungsfenster/Rand/Liste/Vollbild");
		var zurueck = GetNode<Button>("Einstellungsfenster/Rand/Liste/Zurück");

		// Häkchen mit den gespeicherten Werten vorbelegen (ohne dabei das Signal auszulösen).
		_schnellstart.SetPressedNoSignal(GameSettings.Schnellstart);
		vollbild.SetPressedNoSignal(GameSettings.Vollbild);

		// Signale verbinden: Klick bzw. Häkchen → Methode läuft.
		_neuesSpiel.Pressed += OnNeuesSpiel;
		_einstellungen.Pressed += ZeigeEinstellungen;
		beenden.Pressed += OnBeenden;
		zurueck.Pressed += ZeigeHauptmenue;
		_schnellstart.Toggled += an => { GameSettings.Schnellstart = an; GameSettings.Save(); };
		vollbild.Toggled += an => { GameSettings.Vollbild = an; GameSettings.Save(); GameSettings.Apply(); };

		ZeigeHauptmenue();
	}

	private void ZeigeHauptmenue()
	{
		_einstellungenFenster.Visible = false;
		_hauptFenster.Visible = true;
		_neuesSpiel.GrabFocus();
	}

	private void ZeigeEinstellungen()
	{
		_hauptFenster.Visible = false;
		_einstellungenFenster.Visible = true;
		_schnellstart.GrabFocus();
	}

	private void OnNeuesSpiel()
	{
		GetTree().ChangeSceneToFile("res://scenes/Boot.tscn");
	}

	private void OnBeenden()
	{
		GetTree().Quit();
	}

	// Esc im Einstellungsfenster führt zurück ins Hauptmenü.
	public override void _UnhandledInput(InputEvent e)
	{
		if (_einstellungenFenster.Visible && e.IsActionPressed("ui_cancel"))
		{
			ZeigeHauptmenue();
			GetViewport().SetInputAsHandled();
		}
	}
}
