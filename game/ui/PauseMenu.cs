using System;
using System.IO;
using Godot;

namespace Kringelheim.Game.Ui;

/// <summary>Pausemenü: hält den ganzen Szenenbaum an, das gewählte Tempo bleibt dabei erhalten. Hier wird gespeichert und geladen.</summary>
public partial class PauseMenu : ColorRect
{
    [Signal] public delegate void HelpRequestedEventHandler();

    private Observer _observer = null!;
    private Button _continue = null!, _save = null!;
    private Label _note = null!;
    private SaveList _list = null!;
    private DateTime? _savedAt;

    public override void _Ready()
    {
        _continue = GetNode<Button>("%ContinueButton");
        _continue.Pressed += Close;
        _save = GetNode<Button>("%SaveButton");
        _save.Pressed += Save;
        _note = GetNode<Label>("%Note");
        _list = new SaveList();
        AddChild(_list);
        _list.Leaving += () => _observer.Leave();
        _list.Closed += () => _continue.GrabFocus();
        GetNode<Button>("%LoadButton").Pressed += _list.Open;
        GetNode<Button>("%HelpButton").Pressed += () => EmitSignal(SignalName.HelpRequested);
        GetNode<Button>("%QuitButton").Pressed += () => GetTree().Quit();
    }

    public void Setup(Observer observer) => _observer = observer;

    public void Open()
    {
        _note.Text = _savedAt is { } at ? $"Zuletzt gespeichert um {at:HH:mm} Uhr. Was danach kam, geht beim Beenden verloren." : "Noch nicht gespeichert: Beim Beenden geht verloren, was seit dem Start passiert ist.";
        Visible = true;
        GetTree().Paused = true;
        _continue.GrabFocus();
    }

    public void Close()
    {
        _list.Visible = false;
        Visible = false;
        GetTree().Paused = false;
    }

    /// <summary>Pausemenü mit offener Liste, für Prüfbilder.</summary>
    public void OpenList() { Open(); _list.Open(); }

    /// <returns>true, wenn die Liste offen war (eine Esc-Stufe).</returns>
    public bool CloseList()
    {
        if (!_list.Visible) return false;
        _list.Close();
        return true;
    }

    private async void Save()
    {
        if (_save.Disabled) return;
        _save.Disabled = true;
        _note.Text = "Speichert …";
        // zwei Bilder, damit man das liest: Speichern hält kurz alles an
        for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        try
        {
            string path = SaveStore.Save(_observer);
            _savedAt = DateTime.Now;
            _note.Text = $"Gespeichert um {_savedAt:HH:mm} Uhr.";
            GD.Print($"Gespeichert: {path}");
        }
        catch (Exception e)
        {
            _note.Text = $"Speichern ging nicht: {e.Message}";
            GD.PushError($"Speichern: {e}");
        }
        finally { _save.Disabled = false; }
    }
}
