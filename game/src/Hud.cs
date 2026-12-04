using Godot;

namespace Kringelheim.Game;

/// <summary>Minimales Debug-HUD.</summary>
public partial class Hud : Label
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    private SimulationHost _host = null!;

    public override void _Ready() => _host = GetNode<SimulationHost>(HostPath);

    public override void _Process(double delta)
    {
        var s = _host.Sim;
        Text = $"Tick {s.World.Tick}   Tempo x{s.Speed}{(s.Paused ? "  (Pause)" : "")}   Seed {s.World.Seed}\n" +
               "WASD schwenken · Rad zoomen · Q/E drehen · Leertaste Pause · 1/2/3 Tempo";
    }
}
