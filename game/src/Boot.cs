using System.Threading.Tasks;
using Godot;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>Ladebildschirm: baut die Welt im Hintergrund (siehe <see cref="WorldBuilder"/>) und startet dann das Spiel.</summary>
public partial class Boot : Control
{
	private Task<Simulation>? _task;
	private Label _label = null!;
	private ProgressBar _bar = null!;

	public override void _Ready()
	{
		SetAnchorsPreset(LayoutPreset.FullRect);
		AddChild(new ColorRect { Color = new Color(0.16f, 0.17f, 0.16f), AnchorRight = 1, AnchorBottom = 1 });
		var box = new VBoxContainer { AnchorLeft = 0.3f, AnchorRight = 0.7f, AnchorTop = 0.45f, AnchorBottom = 0.55f };
		AddChild(box);
		_label = new Label { Text = "Die Welt entsteht …", HorizontalAlignment = HorizontalAlignment.Center };
		_label.AddThemeFontSizeOverride("font_size", 28);
		box.AddChild(_label);
		_bar = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 14) };
		box.AddChild(_bar);
		Switches.Report();
		if (WorldBuilder.LoadPath != null) (_label.Text, _bar.Visible) = ("Der Spielstand wird geladen …", false);
		_task = Task.Run(() => WorldBuilder.Build());
	}

	public override void _Process(double delta)
	{
		float p = WorldBuilder.Progress;
		_bar.Value = p;
		if (WorldBuilder.LoadPath == null) _label.Text = p < 0.02f ? "Die Welt entsteht …" : $"Die Welt pendelt sich ein … {p * 100:0} %";
		if (_task is not { IsCompleted: true }) return;
		if (WorldBuilder.LoadPath != null && _task.Exception?.InnerException is SnapshotMismatchException or System.IO.IOException or System.UnauthorizedAccessException)
		{
			// zurück ins Startmenü, dort steht, warum
			StartMenu.Problem = $"Laden ging nicht: {_task.Exception!.InnerException!.Message}";
			GD.PushWarning(StartMenu.Problem);
			_task = null;
			WorldBuilder.LoadPath = null;
			GetTree().ChangeSceneToFile("res://scenes/StartMenu.tscn");
			return;
		}
		WorldBuilder.Prepared = _task.Result; // wirft, falls der Bau fehlgeschlagen ist
		_task = null;
		GD.Print($"Welt fertig: Tag {WorldBuilder.Prepared.World.Tick / WorldBuilder.Prepared.World.Calendar.TicksPerDay}, {WorldBuilder.Prepared.World.Village.Members.Count} Förmlinge");
		GetTree().ChangeSceneToFile("res://scenes/Main.tscn");
	}
}
