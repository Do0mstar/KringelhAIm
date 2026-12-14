using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt Bauplätze (ADR 0010): Böden, Wände und Türen auf dem gedrehten Bauraster, über jedem Raum ein
/// Walmdach. Ein Knoten je Bauplatz; seine Drehung ist die des Bauraster.
/// </summary>
public partial class BuildingView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";
    [Export] public NodePath CameraRigPath { get; set; } = "../CameraRig";
    private int _focus = -1;

    private const float Wall = 0.07f;
    /// <summary>Dachhöhe im Verhältnis zur Spannweite.</summary>
    private const float RoofPitch = 0.25f;
    /// <summary>So viel liegt das Dach über der Wandoberkante, damit Rähm und Pfosten an der Traufe nicht durchstechen.</summary>
    private const float RoofLift = 0.05f;
    /// <summary>Dachüberstand in Bauzellen.</summary>
    private const float RoofOverhang = 0.3f;
    private SimulationHost _host = null!;
    private int _version = -1;
    private readonly Dictionary<BuildSite, (Node3D Node, int Version)> _sites = new();

    /// <summary>Dachfläche eines Raums als Mesh: Höhe steigt je Bauzelle Abstand zur Traufe um 2 · <see cref="RoofPitch"/> · Bauzellenlänge.</summary>
    private static ArrayMesh RoofMesh(IReadOnlyList<GridCell> cells, float cs, float eaves)
    {
        var tris = RoofShape.Triangles(new HashSet<GridCell>(cells), RoofOverhang);
        float rise = cs * 2 * RoofPitch;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < tris.Count; i += 3)
        {
            var a = ToLocal(tris[i]); var b = ToLocal(tris[i + 1]); var c = ToLocal(tris[i + 2]);
            var n = (c - a).Cross(b - a).Normalized(); // im Uhrzeigersinn von oben: zeigt nach oben
            foreach (var p in new[] { a, b, c }) { st.SetNormal(n); st.AddVertex(p); }
        }
        return st.Commit();
        Vector3 ToLocal(RoofPoint p) => new(p.X * cs, eaves + p.H * rise, p.Z * cs);
    }

    private static readonly Material BeamMat = Mat("#5e4636");

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        Position = GetNode<Node3D>(TerrainPath).Position;
        // für Bildprüfungen: mit "-- --haus" oder "-- --dachprobe" startet die Kamera beim ersten Haus
        // ("-- --haus-nr=N": beim N-ten)
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--haus-nr="))?[10..] is { } nr && int.TryParse(nr, out int first)) _focus = first - 2;
        if (OS.GetCmdlineUserArgs().Contains("--haus") || WorldBuilder.RoofProbe) CallDeferred(MethodName.FocusNext);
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
        var (x, y) = s.Center();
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
        // verschwundene Bauplätze (alles abgerissen oder Pläne entfernt)
        foreach (var gone in _sites.Keys.Where(s => !b.Sites.Contains(s)).ToList())
        {
            _sites[gone].Node.QueueFree();
            _sites.Remove(gone);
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
        float h = BuildSite.StoreyLayers * HexMetrics.LayerStep;

        // Böden
        foreach (var (c, m) in s.Floors)
            AddBox(node, MatOf(m, 0.85f), new Vector3((c.X + 0.5f) * cs, 0.03f, (c.Z + 0.5f) * cs), new Vector3(cs, 0.06f, cs));

        // Wände und Türen; an den Ecken je ein Balken, damit die Wände sauber schließen
        var posts = new HashSet<(int, int)>();
        foreach (var (e, m) in s.Walls)
        {
            var (center, size) = EdgeBox(e, cs, h);
            AddWall(node, MatOf(m, 1.1f), center, size, e.AlongX, ((e.X + e.Z) & 1) == 0);
            posts.Add((e.X, e.Z));
            posts.Add(e.AlongX ? (e.X + 1, e.Z) : (e.X, e.Z + 1));
        }
        foreach (var (e, m) in s.Doors)
        {
            var (center, size) = EdgeBox(e, cs, h);
            float lintel = h * 0.3f;
            AddBox(node, MatOf(m, 1.1f), new Vector3(center.X, h - lintel / 2, center.Z), new Vector3(size.X, lintel, size.Z));
            // Türblatt: schmal und dunkler, halb offen angedeutet
            AddBox(node, BeamMat, new Vector3(center.X, (h - lintel) / 2, center.Z), e.AlongX ? new Vector3(cs * 0.9f, h - lintel, Wall * 0.4f) : new Vector3(Wall * 0.4f, h - lintel, cs * 0.9f));
            posts.Add((e.X, e.Z));
            posts.Add(e.AlongX ? (e.X + 1, e.Z) : (e.X, e.Z + 1));
        }
        foreach (var (px, pz) in posts)
            AddBox(node, BeamMat, new Vector3(px * cs, h / 2, pz * cs), new Vector3(Wall * 1.6f, h + 0.02f, Wall * 1.6f));

        // Walmdach über jedem Raum, passend zu seinem Umriss (L, T, U, Innenhof; RoofShape); Decken außerhalb von Räumen als flache Platte
        var inRoom = new HashSet<GridCell>();
        foreach (var room in s.FindRooms())
        {
            inRoom.UnionWith(room.Cells);
            var roofMat = MatOf(s.Roofs.GetValueOrDefault(room.Cells[0], "holz"), 0.75f);
            node.AddChild(new MeshInstance3D { Mesh = RoofMesh(room.Cells, cs, h + RoofLift), MaterialOverride = roofMat });
        }
        foreach (var (c, m) in s.Roofs)
            if (!inRoom.Contains(c))
                AddBox(node, MatOf(m, 0.75f), new Vector3((c.X + 0.5f) * cs, h + 0.03f, (c.Z + 0.5f) * cs), new Vector3(cs, 0.06f, cs));

        // Baupläne als durchscheinende Umrisse; Wände wachsen mit dem herangetragenen Material
        foreach (var p in s.Plans.Values)
        {
            var ghost = Ghost(p.Material);
            float share = p.Cost > 0 ? Math.Clamp(p.Delivered / p.Cost, 0f, 1f) : 1f;
            var k = p.Key;
            switch (k.Kind)
            {
                case PartKind.Wall:
                case PartKind.Door:
                {
                    float gh = h * (0.12f + 0.5f * share);
                    var (center, size) = EdgeBox(k.Edge, cs, gh);
                    AddBox(node, k.Kind == PartKind.Door ? DoorGhost : ghost, center, size with { X = size.X * 0.98f, Z = size.Z * 0.98f });
                    break;
                }
                case PartKind.Floor:
                    AddBox(node, ghost, new Vector3((k.X + 0.5f) * cs, 0.02f, (k.Z + 0.5f) * cs), new Vector3(cs * 0.92f, 0.03f, cs * 0.92f));
                    break;
                default:
                    AddBox(node, ghost, new Vector3((k.X + 0.5f) * cs, h + 0.02f, (k.Z + 0.5f) * cs), new Vector3(cs * 0.92f, 0.02f, cs * 0.92f));
                    break;
            }
        }
        return node;
    }

    private static readonly Dictionary<string, Material> _mats = new();
    private static readonly Dictionary<string, Material> _ghosts = new();
    private static readonly StandardMaterial3D DoorGhost = new()
    {
        AlbedoColor = new Color(0.45f, 0.3f, 0.2f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    /// <summary>Farbe eines Materials, für Böden dunkler, für Wände heller.</summary>
    private static Material MatOf(string materialId, float shade)
    {
        string key = materialId + shade;
        if (_mats.TryGetValue(key, out var m)) return m;
        var col = new Color(MaterialCatalog.Get(materialId)?.Look?.Color ?? "#b0a090");
        col = shade >= 1f ? col.Lightened(shade - 1f) : col.Darkened(1f - shade);
        return _mats[key] = Cutaway.Material(col);
    }

    private static Material Ghost(BuildMaterial mat)
    {
        if (_ghosts.TryGetValue(mat.Id, out var m)) return m;
        var col = new Color(mat.Look?.Color ?? "#b0a090") with { A = 0.45f };
        return _ghosts[mat.Id] = new StandardMaterial3D
        {
            AlbedoColor = col, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
    }

    private static (Vector3 Center, Vector3 Size) EdgeBox(GridEdge e, float cs, float h) => e.AlongX
        ? (new Vector3((e.X + 0.5f) * cs, h / 2, e.Z * cs), new Vector3(cs, h, Wall))
        : (new Vector3(e.X * cs, h / 2, (e.Z + 0.5f) * cs), new Vector3(Wall, h, cs));

    /// <summary>
    /// Wandstück als Fachwerk: Füllung im Baumaterial (Kenney-Paneel, CC0, auf Bauzellenlänge × Geschosshöhe ×
    /// Wandstärke gestreckt; fehlt es: Quader), davor dunkle Balken (Schwelle, Riegel, Rähm und eine Strebe, deren
    /// Richtung von Wandstück zu Wandstück wechselt). Die Balken stehen beidseitig etwas vor, damit der Rahmen von
    /// innen und außen zu sehen ist.
    /// </summary>
    private static void AddWall(Node3D parent, Material mat, Vector3 at, Vector3 size, bool alongX, bool flip)
    {
        // alles in Wandkoordinaten: X entlang der Wand, Y hoch, Z quer; Wände entlang Z um 90° gedreht
        var turn = alongX ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
        float len = alongX ? size.X : size.Z, h = size.Y;
        var wall = new Node3D { Transform = new Transform3D(turn, at) };
        parent.AddChild(wall);

        var fill = new Vector3(len, h, Wall);
        if (ModelLibrary.UnitBox(ModelLibrary.WallPanel) is { } panel)
            wall.AddChild(new MeshInstance3D { Mesh = panel, MaterialOverride = mat, Transform = new Transform3D(Basis.Identity.Scaled(fill), Vector3.Zero) });
        else AddBox(wall, mat, Vector3.Zero, fill);

        float beam = 0.045f, depth = Wall * 1.35f;
        AddBox(wall, BeamMat, new Vector3(0, -h / 2 + beam / 2, 0), new Vector3(len, beam, depth));       // Schwelle
        AddBox(wall, BeamMat, new Vector3(0, h * 0.05f, 0), new Vector3(len, beam * 0.8f, depth));        // Riegel
        AddBox(wall, BeamMat, new Vector3(0, h / 2 - beam / 2, 0), new Vector3(len, beam, depth));        // Rähm
        // Strebe von Ecke zu Ecke zwischen Schwelle und Rähm
        float rise = h - 2 * beam, angle = Mathf.Atan2(rise, len) * (flip ? -1 : 1);
        wall.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(Mathf.Sqrt(len * len + rise * rise), beam * 0.8f, depth * 0.95f) },
            MaterialOverride = BeamMat,
            Transform = new Transform3D(new Basis(Vector3.Back, angle), Vector3.Zero),
        });
    }

    private static void AddBox(Node3D parent, Material mat, Vector3 at, Vector3 size) =>
        parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = mat, Position = at });

    private static Material Mat(string hex) => Cutaway.Material(new Color(hex));
}
