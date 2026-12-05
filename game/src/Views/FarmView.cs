using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt Äcker: geplant als heller Rahmen, gerodet als brauner Boden, gesät mit Furchen.
/// Kleine Pflöcke am Rand zeigen die Dringlichkeit (1 bis 3).
/// </summary>
public partial class FarmView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";

    private SimulationHost _host = null!;
    private int _farmVersion = -1, _terrainVersion = -1;
    private double _wait;
    private static readonly StandardMaterial3D PlanMat = new() { AlbedoColor = new Color("#efe3b8"), Roughness = 0.8f };
    private static readonly StandardMaterial3D SoilMat = new() { AlbedoColor = new Color("#7a5a3c"), Roughness = 0.95f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    private static readonly StandardMaterial3D FurrowMat = new() { AlbedoColor = new Color("#5c412a"), Roughness = 0.95f };
    private static readonly StandardMaterial3D PegMat = new() { AlbedoColor = new Color("#c9a66b"), Roughness = 0.8f };
    private static readonly TorusMesh Frame = new() { InnerRadius = 0.44f, OuterRadius = 0.5f, Rings = 6, RingSegments = 4 };
    private static readonly BoxMesh Furrow = new() { Size = new Vector3(0.7f, 0.025f, 0.05f) };
    private static readonly BoxMesh Peg = new() { Size = new Vector3(0.035f, 0.14f, 0.035f) };
    private static readonly ArrayMesh Soil = BuildHex(0.9f);

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        Position = GetNode<Node3D>(TerrainPath).Position;
    }

    public override void _Process(double delta)
    {
        _wait -= delta;
        var w = _host.Sim.World;
        if (_wait > 0 || (w.Village.FarmVersion == _farmVersion && w.Terrain.Version == _terrainVersion)) return;
        _wait = 0.2;
        _farmVersion = w.Village.FarmVersion;
        _terrainVersion = w.Terrain.Version;
        foreach (var child in GetChildren()) child.QueueFree();

        var t = w.Terrain;
        foreach (var plot in w.Village.Farms.Values)
        {
            var c = HexMetrics.Center(t, plot.Field, t.Layers[plot.Field]);
            if (plot.Stage == FarmStage.Planned)
                AddChild(new MeshInstance3D { Mesh = Frame, MaterialOverride = PlanMat, Position = c + new Vector3(0, 0.01f, 0), Scale = new Vector3(1, 0.15f, 1) });
            else
            {
                AddChild(new MeshInstance3D { Mesh = Soil, MaterialOverride = SoilMat, Position = c + new Vector3(0, 0.006f, 0) });
                if (plot.Stage == FarmStage.Sown)
                    for (int k = -1; k <= 1; k++)
                        AddChild(new MeshInstance3D { Mesh = Furrow, MaterialOverride = FurrowMat, Position = c + new Vector3(0, 0.015f, k * 0.2f), Scale = new Vector3(k == 0 ? 1f : 0.7f, 1, 1) });
            }
            for (int k = 0; k < plot.Urgency; k++)
                AddChild(new MeshInstance3D { Mesh = Peg, MaterialOverride = PegMat, Position = c + new Vector3(-0.36f + k * 0.07f, 0.07f, -0.3f) });
        }
    }

    /// <summary>Flaches Sechseck in Feldgröße.</summary>
    private static ArrayMesh BuildHex(float scale)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetNormal(Vector3.Up);
        var corners = new List<Vector3>(HexMetrics.Corners);
        for (int i = 0; i < 6; i++)
        {
            st.AddVertex(Vector3.Zero);
            st.AddVertex(corners[(i + 1) % 6] * scale);
            st.AddVertex(corners[i] * scale);
        }
        return st.Commit();
    }
}
