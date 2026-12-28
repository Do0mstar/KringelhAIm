using System;
using System.IO;
using Godot;

namespace Kringelheim.Game.Ui;

/// <summary>Fenster „Spielstand laden“, im Startmenü und im Pausemenü: der neueste oben, Laden wechselt sofort, Löschen fragt nach.</summary>
public partial class SaveList : ColorRect
{
    /// <summary>Vor dem Wechsel in das geladene Spiel (das laufende aufräumen).</summary>
    public event Action? Leaving;
    public event Action? Closed;

    private VBoxContainer _rows = null!;
    private Label _note = null!;
    private Button _back = null!;

    public override void _Ready()
    {
        Visible = false;
        Color = new Color(0.1f, 0.07f, 0.04f, 0.5f);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseForcePassScrollEvents = false;
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var window = new PanelContainer { CustomMinimumSize = new Vector2(720, 0) };
        center.AddChild(window);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        window.AddChild(box);
        box.AddChild(new Label { Text = "Spielstand laden", ThemeTypeVariation = "WoodTitle", HorizontalAlignment = HorizontalAlignment.Center });
        _note = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _note.AddThemeFontSizeOverride("font_size", 17);
        box.AddChild(_note);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 380), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        box.AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_rows);
        _back = new Button { Text = "Zurück", CustomMinimumSize = new Vector2(0, 58) };
        _back.Pressed += Close;
        box.AddChild(_back);
    }

    public void Open()
    {
        Fill();
        Visible = true;
        _back.GrabFocus();
    }

    public void Close()
    {
        Visible = false;
        Closed?.Invoke();
    }

    private void Fill()
    {
        foreach (var old in _rows.GetChildren()) old.QueueFree();
        var saves = SaveStore.List();
        _note.Text = saves.Count == 0 ? "Noch kein Spielstand." : Leaving != null ? "Was seit dem letzten Speichern passiert ist, geht beim Laden verloren." : "";
        _note.Visible = _note.Text != "";
        foreach (var save in saves)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            var text = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = Describe(save) };
            row.AddChild(text);
            var load = new Button { Text = "Laden", Disabled = save.Info == null, CustomMinimumSize = new Vector2(110, 54) };
            load.Pressed += () => Load(save);
            row.AddChild(load);
            var delete = new Button { Text = "Löschen", CustomMinimumSize = new Vector2(130, 54) };
            delete.Pressed += () =>
            {
                if (delete.Text == "Löschen") { delete.Text = "Wirklich?"; return; }
                try { SaveStore.Delete(save); Fill(); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { (_note.Text, _note.Visible) = ($"Löschen ging nicht: {e.Message}", true); }
            };
            delete.FocusExited += () => delete.Text = "Löschen";
            row.AddChild(delete);
            _rows.AddChild(row);
        }
    }

    private static string Describe(SaveStore.Entry save) => save.Info is not { } i
        ? $"{Path.GetFileNameWithoutExtension(save.Path)}\n{save.Problem}"
        : $"{Words.SeasonName(i.Season)}, Tag {i.DayOfSeason + 1}, Jahr {i.Year + 1}, {i.TimeOfDay * 24f:0} Uhr, {i.Villagers} {(i.Villagers == 1 ? "Förmling" : "Förmlinge")}{(i.Kind == Sim.Core.WorldKind.Clearing ? " (Lichtung)" : "")}\n"
            + $"gespeichert am {i.SavedAt:dd.MM.yyyy} um {i.SavedAt:HH:mm}";

    private void Load(SaveStore.Entry save)
    {
        Leaving?.Invoke();
        WorldBuilder.LoadPath = save.Path;
        GetTree().Paused = false;
        GetTree().ChangeSceneToFile("res://scenes/Boot.tscn");
    }
}
