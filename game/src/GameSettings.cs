using Godot;

namespace Kringelheim.Game;

/// <summary>Spieler-Einstellungen aus dem Startmenü, gespeichert in user://einstellungen.cfg
/// (unter %APPDATA%\Godot\app_userdata\Kringelheim). Startschalter (<see cref="Switches"/>) bleiben davon unberührt.</summary>
public static class GameSettings
{
	private const string Path = "user://einstellungen.cfg";
	private const string Section = "spiel";

	/// <summary>Kurzer Vorlauf (8 Tage statt 2 Jahre), wie der Startschalter --schnell.</summary>
	public static bool Schnellstart { get; set; }

	/// <summary>Vollbild statt Fenster.</summary>
	public static bool Vollbild { get; set; }

	private static bool _loaded;

	/// <summary>Liest die Datei einmal; fehlt sie, gelten die Standardwerte (alles aus).</summary>
	public static void Load()
	{
		if (_loaded) return;
		_loaded = true;
		var cfg = new ConfigFile();
		if (cfg.Load(Path) != Error.Ok) return;
		Schnellstart = (bool)cfg.GetValue(Section, "schnellstart", false);
		Vollbild = (bool)cfg.GetValue(Section, "vollbild", false);
	}

	public static void Save()
	{
		var cfg = new ConfigFile();
		cfg.SetValue(Section, "schnellstart", Schnellstart);
		cfg.SetValue(Section, "vollbild", Vollbild);
		cfg.Save(Path);
	}

	/// <summary>Setzt die Einstellungen um, die sofort wirken (Fenstermodus).</summary>
	public static void Apply()
	{
		DisplayServer.WindowSetMode(Vollbild ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
	}
}
