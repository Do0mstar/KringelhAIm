using Godot;

namespace Kringelheim.Game.Ui;

/// <summary>Pausemenü: hält den ganzen Szenenbaum an, das gewählte Tempo bleibt dabei erhalten.</summary>
public partial class PauseMenu : ColorRect
{
    [Signal] public delegate void HelpRequestedEventHandler();

    private Button _continue = null!;

    public override void _Ready()
    {
        _continue = GetNode<Button>("%ContinueButton");
        _continue.Pressed += Close;
        GetNode<Button>("%HelpButton").Pressed += () => EmitSignal(SignalName.HelpRequested);
        GetNode<Button>("%QuitButton").Pressed += () => GetTree().Quit();
    }

    public void Open()
    {
        Visible = true;
        GetTree().Paused = true;
        _continue.GrabFocus();
    }

    public void Close()
    {
        Visible = false;
        GetTree().Paused = false;
    }
}
