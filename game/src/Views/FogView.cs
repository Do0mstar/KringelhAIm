using Godot;

namespace Kringelheim.Game.Views;

/// <summary>
/// Nebel über allem, was die Spielfigur noch nicht gesehen hat (bekanntes Gebiet). Schreibt das bekannte
/// Gebiet als kleine Textur (ein Texel je Feld) in die globalen Shader-Werte; das gemeinsame Material
/// (<see cref="Cutaway.Material"/>) verschleiert damit Gelände, Bewuchs und Bauwerke.
/// </summary>
public partial class FogView : Node
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";
    /// <summary>Nebelfarbe (sRGB) und wie stark er deckt.</summary>
    [Export] public Color FogColor { get; set; } = new(0.42f, 0.45f, 0.47f, 0.9f);

    private SimulationHost _host = null!;
    private Image _image = null!;
    private ImageTexture _texture = null!;
    private int _version = -1;
    private bool _arrived;

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        var t = _host.Sim.World.Terrain;
        _image = Image.CreateEmpty(t.Width, t.Height, false, Image.Format.L8);
        _image.Fill(Colors.White);
        _texture = ImageTexture.CreateFromImage(_image);
        RenderingServer.GlobalShaderParameterSet("fog_mask", _texture);
        RenderingServer.GlobalShaderParameterSet("fog_origin", GetNode<Node3D>(TerrainPath).Position);
        RenderingServer.GlobalShaderParameterSet("fog_size", new Vector2(t.Width, t.Height));
        var lin = FogColor.SrgbToLinear();
        RenderingServer.GlobalShaderParameterSet("fog_color", new Vector4(lin.R, lin.G, lin.B, FogColor.A));
    }

    public override void _Process(double delta)
    {
        var v = _host.Sim.World.Village;
        if (v.KnownVersion == _version && v.HasArrived == _arrived) return;
        _version = v.KnownVersion;
        _arrived = v.HasArrived;
        var t = _host.Sim.World.Terrain;
        for (int row = 0; row < t.Height; row++)
        for (int col = 0; col < t.Width; col++)
            _image.SetPixel(col, row, v.IsKnown(row * t.Width + col) ? Colors.White : Colors.Black);
        _texture.Update(_image);
    }
}
