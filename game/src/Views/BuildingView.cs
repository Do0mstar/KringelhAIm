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
    private bool _focusLast;

    private const float Wall = 0.07f;
    /// <summary>Fachwerk: Balkenbreite, Tiefe quer zur Wand (steht beidseitig vor) und Kantenlänge der Eckpfosten.</summary>
    private const float Beam = 0.045f, BeamDepth = Wall * 1.35f, PostWidth = BeamDepth + 0.006f;
    /// <summary>Dachhöhe im Verhältnis zur Spannweite.</summary>
    private const float RoofPitch = 0.25f;
    /// <summary>So viel liegt das Dach über der Wandoberkante, damit Rähm und Pfosten an der Traufe nicht durchstechen.</summary>
    private const float RoofLift = 0.05f;
    /// <summary>Dachüberstand in Bauzellen.</summary>
    private const float RoofOverhang = 0.3f;
    private SimulationHost _host = null!;
    private int _version = -1;
    private readonly Dictionary<BuildSite, (Node3D Node, int Version)> _sites = new();

    /// <summary>
    /// Dachfläche eines Raums als Mesh: Höhe steigt je Bauzelle Abstand zur Traufe um 2 · <see cref="RoofPitch"/> · Bauzellenlänge.
    /// Mit <paramref name="only"/> nur der Teil über diesen Bauzellen (null = der Überstand ringsum).
    /// </summary>
    private static ArrayMesh RoofMesh(IReadOnlyList<GridCell> cells, float cs, float eaves, Func<GridCell?, bool>? only = null)
    {
        var room = new HashSet<GridCell>(cells);
        var tris = RoofShape.Triangles(room, RoofOverhang);
        float rise = cs * 2 * RoofPitch;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < tris.Count; i += 3)
        {
            if (only != null)
            {
                var mid = new GridCell((int)MathF.Floor((tris[i].X + tris[i + 1].X + tris[i + 2].X) / 3), (int)MathF.Floor((tris[i].Z + tris[i + 1].Z + tris[i + 2].Z) / 3));
                if (!only(room.Contains(mid) ? mid : null)) continue;
            }
            var a = ToLocal(tris[i]); var b = ToLocal(tris[i + 1]); var c = ToLocal(tris[i + 2]);
            var n = (c - a).Cross(b - a).Normalized(); // im Uhrzeigersinn von oben: zeigt nach oben
            foreach (var p in new[] { a, b, c }) { st.SetNormal(n); st.AddVertex(p); }
        }
        return st.Commit();
        Vector3 ToLocal(RoofPoint p) => new(p.X * cs, eaves + p.H * rise, p.Z * cs);
    }

    /// <summary>"-- --ohne-dach": Dächer weglassen, um in die Räume und auf die Wandecken zu sehen.</summary>
    private static readonly bool NoRoofs = OS.GetCmdlineUserArgs().Contains("--ohne-dach");
    private static readonly Material BeamMat = Mat("#5e4636");

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        Position = GetNode<Node3D>(TerrainPath).Position;
        // für Bildprüfungen: mit "-- --haus", "-- --dachprobe" oder "-- --wandprobe" startet die Kamera beim ersten Haus
        // ("-- --haus-nr=N": beim N-ten; "--haus --bauen": beim zuletzt angelegten Bauplatz, dem Probehaus)
        var args = OS.GetCmdlineUserArgs();
        if (args.FirstOrDefault(a => a.StartsWith("--haus-nr="))?[10..] is { } nr && int.TryParse(nr, out int first)) _focus = first - 2;
        if (args.Contains("--haus") || WorldBuilder.RoofProbe || WorldBuilder.WallProbe)
        {
            _focusLast = args.Contains("--haus") && args.Contains("--bauen");
            CallDeferred(MethodName.FocusNext);
        }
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
        _focus = _focusLast ? sites.Count - 1 : (_focus + 1) % sites.Count;
        _focusLast = false;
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

        // Wände und Türen; wie weit jede an ihren Enden reicht, sagt der Wandstoß (WallJoints)
        var joints = WallJoints.All(s.Walls.Keys.Concat(s.Doors.Keys));
        foreach (var (e, m) in s.Walls) AddWall(node, MatOf(m, 1.1f), e, joints, cs, h, door: false);
        foreach (var (e, m) in s.Doors) AddWall(node, MatOf(m, 1.1f), e, joints, cs, h, door: true);
        // Pfosten: kräftig an Enden, Ecken, T- und Kreuzstößen und neben Türen, sonst ein schmaler Ständer in der Wandflucht
        foreach (var ((px, pz), arms) in joints)
        {
            var size = new Vector3(PostWidth, h, PostWidth);
            if (WallJoints.KindOf(arms) == WallJointKind.Straight && !DoorAt(s, px, pz))
                size = (arms & WallArms.East) != 0 ? new Vector3(Beam, h, BeamDepth) : new Vector3(BeamDepth, h, Beam);
            AddBox(node, BeamMat, new Vector3(px * cs, h / 2, pz * cs), size);
        }

        // Walmdach über jedem Raum, passend zu seinem Umriss (L, T, U, Innenhof; RoofShape); Decken außerhalb von Räumen als flache Platte
        var inRoom = new HashSet<GridCell>();
        foreach (var room in s.FindRooms())
        {
            inRoom.UnionWith(room.Cells);
            if (NoRoofs) continue;
            var roofMat = MatOf(s.Roofs.GetValueOrDefault(room.Cells[0], "holz"), 0.75f);
            node.AddChild(new MeshInstance3D { Mesh = RoofMesh(room.Cells, cs, h + RoofLift), MaterialOverride = roofMat });
        }
        // Erkannter, noch nicht fertig gedeckter Raum: das künftige Dach durchscheinend, gedeckte Bauzellen schon fest.
        // So sieht man sofort, dass die Wände einen Raum schließen (ADR 0016).
        foreach (var room in s.FindRooms(withPlans: true))
        {
            if (room.Cells.Any(inRoom.Contains)) continue;
            inRoom.UnionWith(room.Cells);
            if (NoRoofs) continue;
            foreach (var group in room.Cells.Where(s.Roofs.ContainsKey).GroupBy(c => s.Roofs[c]))
            {
                var built = group.ToHashSet();
                node.AddChild(new MeshInstance3D { Mesh = RoofMesh(room.Cells, cs, h + RoofLift, c => c is { } x && built.Contains(x)), MaterialOverride = MatOf(group.Key, 0.75f) });
            }
            var plan = room.Cells.Select(c => s.Plans.GetValueOrDefault(PartKey.OfCell(PartKind.Roof, c))).FirstOrDefault(p => p != null);
            if (plan == null) continue;
            node.AddChild(new MeshInstance3D
            {
                Mesh = RoofMesh(room.Cells, cs, h + RoofLift, c => c is not { } x || !s.Roofs.ContainsKey(x)),
                MaterialOverride = Ghost(plan.Material, roof: true), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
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
                    if (inRoom.Contains(k.Cell)) break; // schon als durchscheinendes Walmdach zu sehen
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

    /// <summary>Durchscheinendes Material für Baupläne; Dächer etwas heller und beleuchtet, damit man ihre Flächen unterscheidet.</summary>
    private static Material Ghost(BuildMaterial mat, bool roof = false)
    {
        string key = mat.Id + (roof ? "|dach" : "");
        if (_ghosts.TryGetValue(key, out var m)) return m;
        var col = new Color(mat.Look?.Color ?? "#b0a090");
        return _ghosts[key] = new StandardMaterial3D
        {
            AlbedoColor = (roof ? col.Lightened(0.35f) : col) with { A = roof ? 0.5f : 0.45f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = roof ? BaseMaterial3D.ShadingModeEnum.PerPixel : BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
    }

    private static (Vector3 Center, Vector3 Size) EdgeBox(GridEdge e, float cs, float h) => e.AlongX
        ? (new Vector3((e.X + 0.5f) * cs, h / 2, e.Z * cs), new Vector3(cs, h, Wall))
        : (new Vector3(e.X * cs, h / 2, (e.Z + 0.5f) * cs), new Vector3(Wall, h, cs));

    /// <summary>
    /// Wandstück als Fachwerk: Füllung im Baumaterial (Kenney-Paneel, CC0, auf Länge × Höhe × Wandstärke gestreckt;
    /// fehlt es: Quader), davor dunkle Balken (Schwelle, Riegel, Rähm und eine Strebe, deren Richtung von Wandstück zu
    /// Wandstück wechselt). Die Balken stehen beidseitig etwas vor, damit der Rahmen von innen und außen zu sehen ist.
    /// Eine Tür hat statt der unteren Füllung ein Türblatt und darüber einen Sturz. Füllung und Balken enden an den
    /// Gitterpunkten je nach Wandstoß (<see cref="WallJoints.Extension"/>), jeweils um ihre eigene halbe Stärke.
    /// </summary>
    private static void AddWall(Node3D parent, Material mat, GridEdge e, IReadOnlyDictionary<(int X, int Z), WallArms> joints, float cs, float h, bool door)
    {
        // alles in Wandkoordinaten: X entlang der Wand, Y hoch, Z quer; bei Wänden entlang Z zeigt X nach +Z
        var basis = e.AlongX ? Basis.Identity : new Basis(Vector3.Back, Vector3.Up, Vector3.Left);
        var wall = new Node3D { Transform = new Transform3D(basis, new Vector3(e.X * cs, 0, e.Z * cs)) };
        parent.AddChild(wall);
        var (start, end) = WallJoints.EndsOf(e);
        int extA = WallJoints.Extension(joints[start], e.AlongX), extB = WallJoints.Extension(joints[end], e.AlongX);

        // liegender Quader von Stoß zu Stoß
        (Vector3 At, Vector3 Size) Span(float y0, float y1, float depth)
        {
            float a = -extA * depth / 2, b = cs + extB * depth / 2;
            return (new Vector3((a + b) / 2, (y0 + y1) / 2, 0), new Vector3(b - a, y1 - y0, depth));
        }
        void BeamAt(float y0, float y1) { var (at, size) = Span(y0, y1, BeamDepth); AddBox(wall, BeamMat, at, size); }

        // Füllung endet mitten in Schwelle und Rähm: bündig mit den Balken würden die Oberseiten flimmern
        float lintel = h * 0.7f;
        var (fillAt, fill) = Span(door ? lintel : Beam / 2, h - Beam / 2, Wall);
        if (ModelLibrary.UnitBox(ModelLibrary.WallPanel) is { } panel)
            wall.AddChild(new MeshInstance3D { Mesh = panel, MaterialOverride = mat, Transform = new Transform3D(Basis.Identity.Scaled(fill), fillAt) });
        else AddBox(wall, mat, fillAt, fill);

        BeamAt(h - Beam, h); // Rähm
        if (door)
        {
            BeamAt(lintel - Beam / 2, lintel + Beam / 2); // Sturz
            // Türblatt: schmal, zwischen den Pfosten
            AddBox(wall, BeamMat, new Vector3(cs / 2, lintel / 2, 0), new Vector3(cs * 0.9f, lintel, Wall * 0.4f));
            return;
        }
        BeamAt(0, Beam);                                  // Schwelle
        BeamAt(h * 0.55f - Beam * 0.4f, h * 0.55f + Beam * 0.4f); // Riegel
        // Strebe von Ecke zu Ecke zwischen Schwelle und Rähm
        bool flip = ((e.X + e.Z) & 1) == 0;
        float run = cs - Beam, rise = h - 2 * Beam, angle = Mathf.Atan2(rise, run) * (flip ? -1 : 1);
        wall.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(Mathf.Sqrt(run * run + rise * rise), Beam * 0.8f, BeamDepth * 0.95f) },
            MaterialOverride = BeamMat,
            Transform = new Transform3D(new Basis(Vector3.Back, angle), new Vector3(cs / 2, h / 2, 0)),
        });
    }

    /// <summary>Grenzt an den Gitterpunkt eine Tür?</summary>
    private static bool DoorAt(BuildSite s, int x, int z) => WallJoints.ArmsAt(s.Doors.ContainsKey, x, z) != WallArms.None;

    private static void AddBox(Node3D parent, Material mat, Vector3 at, Vector3 size) =>
        parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = mat, Position = at });

    private static Material Mat(string hex) => Cutaway.Material(new Color(hex));
}
