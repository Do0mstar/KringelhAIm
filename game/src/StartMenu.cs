using Godot;

namespace Kringelheim.Game;

/// <summary>Startmenü: Neues Spiel startet den Ladebildschirm (Boot), Einstellungen öffnet ein eigenes Fenster,
/// "Spielstand laden" zeigt die Liste der Spielstände (ausgegraut, solange es keinen gibt), Beenden schließt das Spiel.</summary>
public partial class StartMenu : Control
{
	/// <summary>Warum das letzte Laden nicht ging; steht im Menü, bis man etwas anderes anklickt.</summary>
	public static string? Problem { get; set; }

	private Control _hauptFenster = null!;
	private Button _laden = null!;
	private Ui.SaveList _spielstaende = null!;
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

		_laden = GetNode<Button>("Fenster/Rand/Liste/Laden");
		_spielstaende = new Ui.SaveList();
		AddChild(_spielstaende);

		_einstellungenFenster = GetNode<Control>("Einstellungsfenster");
		_schnellstart = GetNode<CheckButton>("Einstellungsfenster/Rand/Liste/Schnellstart");
		var vollbild = GetNode<CheckButton>("Einstellungsfenster/Rand/Liste/Vollbild");
		var zurueck = GetNode<Button>("Einstellungsfenster/Rand/Liste/Zurück");

		// Häkchen mit den gespeicherten Werten vorbelegen (ohne dabei das Signal auszulösen).
		_schnellstart.SetPressedNoSignal(GameSettings.Schnellstart);
		vollbild.SetPressedNoSignal(GameSettings.Vollbild);

		// Signale verbinden: Klick bzw. Häkchen → Methode läuft.
		_neuesSpiel.Pressed += OnNeuesSpiel;
		_laden.Pressed += _spielstaende.Open;
		_spielstaende.Closed += ZeigeHauptmenue;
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
		_laden.Disabled = !SaveStore.Any();
		_laden.TooltipText = _laden.Disabled ? "Noch kein Spielstand: gespeichert wird im Pausemenü (Esc)" : "";
		var meldung = GetNode<Label>("Fenster/Rand/Liste/Meldung");
		(meldung.Text, meldung.Visible) = (Problem ?? "", Problem != null);
		Problem = null;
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
		WorldBuilder.LoadPath = null;
		GetTree().ChangeSceneToFile("res://scenes/Boot.tscn");
	}

	private void OnBeenden()
	{
		GetTree().Quit();
	}

	// Esc in Einstellungen und Spielständen führt zurück ins Hauptmenü.
	public override void _UnhandledInput(InputEvent e)
	{
		if (_spielstaende.Visible && e.IsActionPressed("ui_cancel"))
		{
			_spielstaende.Close();
			GetViewport().SetInputAsHandled();
		}
		else if (_einstellungenFenster.Visible && e.IsActionPressed("ui_cancel"))
		{
			ZeigeHauptmenue();
			GetViewport().SetInputAsHandled();
		}
	}
}
