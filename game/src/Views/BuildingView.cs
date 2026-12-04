using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt Bauplätze (ADR 0010): Böden, Wände und Türen auf dem gedrehten Bauraster, über jedem Raum ein
/// Satteldach. Ein Knoten je Bauplatz; seine Drehung ist die des Bauraster.
/// </summary>
public partial class BuildingView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";
    /// <summary>Höhe eines Geschosses in Schichten (Darstellung).</summary>
    [Export] public float StoreyLayers { get; set; } = 3f;
    [Export] public NodePath CameraRigPath { get; set; } = "../CameraRig";
    private int _focus = -1;

    private const float Wall = 0.07f;
    /// <summary>Dachhöhe im Verhältnis zur Spannweite.</summary>
    private const float RoofPitch = 0.25f;
    private SimulationHost _host = null!;
    private int _version = -1;
    private readonly Dictionary<BuildSite, (Node3D Node, int Version)> _sites = new();

    private static readonly StandardMaterial3D FloorMat = Mat("#8a6f52");
    private static readonly StandardMaterial3D WallMat = Mat("#d9cfbd");
    private static readonly StandardMaterial3D BeamMat = Mat("#5e4636");
    private static readonly StandardMaterial3D RoofMat = Mat("#9a5a43");

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        Position = GetNode<Node3D>(TerrainPath).Position;
        // für Bildprüfungen: mit "-- --haus" startet die Kamera beim ersten Haus
        if (OS.GetCmdlineUserArgs().Contains("--haus")) CallDeferred(MethodName.FocusNext);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.H }) FocusNext();
    }

    /// <summary>H: Kamera zum nächsten Bauplatz.</summary>
    private void FocusNext()
    {
        var sites = _host.Sim.World.Building.Sites;
        if (sites.Count == 0) return;
        _focus = (_focus + 1) % sites.Count;
        var s = sites[_focus];
        var (x, y) = s.ToPlane(s.Width / 2f, s.Depth / 2f);
        var rig = GetNode<Node3D>(CameraRigPath);
        rig.Position = Position + new Vector3(x, s.Layer * HexMetrics.LayerStep, y);
    }

    public override void _Process(double delta)
    {
        var b = _host.Sim.World.Building;
        if (b.Version == _version && b.Sites.All(s => _sites.TryGetValue(s, out var e) && e.Version == s.Version)) return;
        _version = b.Version;
        foreach (var s in b.Sites)
        {
            if (_sites.TryGetValue(s, out var e))
            {
                if (e.Version == s.Version) continue;
                e.Node.QueueFree();
            }
            _sites[s] = (CreateSiteNode(s), s.Version);
        }
    }

    private Node3D CreateSiteNode(BuildSite s)
    {
        float cos = MathF.Cos(s.Angle), sin = MathF.Sin(s.Angle);
        var node = new Node3D
        {
            Name = $"Bauplatz{s.Id}",
            Transform = new Transform3D(
                new Basis(new Vector3(cos, 0, sin), Vector3.Up, new Vector3(-sin, 0, cos)),
                new Vector3(s.OriginX, s.Layer * HexMetrics.LayerStep, s.OriginY)),
        };
        AddChild(node);

        float cs = BuildSite.CellSize;
        float h = StoreyLayers * HexMetrics.LayerStep;

        // Böden
        for (int z = 0; z < s.Depth; z++)
        for (int x = 0; x < s.Width; x++)
            if (s.Floors[s.CellIndex(x, z)])
                AddBox(node, FloorMat, new Vector3((x + 0.5f) * cs, 0.03f, (z + 0.5f) * cs), new Vector3(cs, 0.06f, cs));

        // Wände und Türen; an den Ecken je ein Balken, damit die Wände sauber schließen
        var posts = new HashSet<(int, int)>();
        foreach (var e in s.Walls)
        {
            var (center, size) = EdgeBox(e, cs, h);
            AddBox(node, WallMat, center, size);
            posts.Add((e.X, e.Z));
            posts.Add(e.AlongX ? (e.X + 1, e.Z) : (e.X, e.Z + 1));
        }
        foreach (var e in s.Doors)
        {
            var (center, size) = EdgeBox(e, cs, h);
            float lintel = h * 0.3f;
            AddBox(node, WallMat, new Vector3(center.X, h - lintel / 2, center.Z), new Vector3(size.X, lintel, size.Z));
            posts.Add((e.X, e.Z));
            posts.Add(e.AlongX ? (e.X + 1, e.Z) : (e.X, e.Z + 1));
        }
        foreach (var (px, pz) in posts)
            AddBox(node, BeamMat, new Vector3(px * cs, h / 2, pz * cs), new Vector3(Wall * 1.6f, h + 0.02f, Wall * 1.6f));

        // Satteldach über jedem Raum, First entlang der längeren Seite
        foreach (var room in s.FindRooms())
        {
            int minX = room.Cells.Min(c => c % s.Width), maxX = room.Cells.Max(c => c % s.Width);
            int minZ = room.Cells.Min(c => c / s.Width), maxZ = room.Cells.Max(c => c / s.Width);
            float w = (maxX - minX + 1) * cs, d = (maxZ - minZ + 1) * cs;
            var center = new Vector3((minX * cs + w / 2), h, (minZ * cs + d / 2));
            bool ridgeAlongX = w >= d;
            float span = (ridgeAlongX ? d : w) + 0.2f, length = (ridgeAlongX ? w : d) + 0.2f;
            var roof = new MeshInstance3D
            {
                Mesh = new PrismMesh { Size = new Vector3(span, span * RoofPitch, length) },
                MaterialOverride = RoofMat,
                Position = center + new Vector3(0, span * RoofPitch / 2, 0),
                Rotation = ridgeAlongX ? new Vector3(0, Mathf.Pi / 2, 0) : Vector3.Zero,
            };
            node.AddChild(roof);
        }
        return node;
    }

    private static (Vector3 Center, Vector3 Size) EdgeBox(GridEdge e, float cs, float h) => e.AlongX
        ? (new Vector3((e.X + 0.5f) * cs, h / 2, e.Z * cs), new Vector3(cs, h, Wall))
        : (new Vector3(e.X * cs, h / 2, (e.Z + 0.5f) * cs), new Vector3(Wall, h, cs));

    private static void AddBox(Node3D parent, Material mat, Vector3 at, Vector3 size) =>
        parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = mat, Position = at });

    private static StandardMaterial3D Mat(string hex) => new() { AlbedoColor = new Color(hex), Roughness = 0.9f };
}
