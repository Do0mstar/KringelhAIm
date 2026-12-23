using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Views;

/// <summary>
/// Blöcke der Bauräume (ADR 0025): gebaute fest in der Farbe ihres Materials mit dunklen Kanten, geplante fast deckend und
/// mit dunkelblauen Kanten, rot, wenn die Statik sagt, dass sie kippen. Kanten trennen benachbarte Steine. Ein neuer
/// Block springt kurz auf (Setz-Animation), ein entfernter schrumpft und verblasst. Zeichnet nur neu, wenn sich ein
/// Bauraum ändert.
/// </summary>
public partial class FormView : Node3D
{
    private BuildingState _building = null!;
    private TerrainGrid _terrain = null!;
    private long _key = -1;
    private readonly Dictionary<string, StandardMaterial3D> _mats = new();
    private readonly Dictionary<Color, StandardMaterial3D> _lines = new();
    private HashSet<(int Plot, int Block)>? _known;

    private static readonly BoxMesh Box = new() { Size = Vector3.One };
    private static readonly CylinderMesh Cylinder = new() { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 1 };
    private static readonly SphereMesh Sphere = new() { Radius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 10 };

    /// <summary>Wie stark die Kante über die Form hinausragt (Feldbreiten).</summary>
    private const float Edge = 0.018f;

    public void Setup(BuildingState building, TerrainGrid terrain)
    {
        _building = building;
        _terrain = terrain;
    }

    /// <summary>Mesh einer Grundform mit Kantenlänge 1, mittig im Ursprung.</summary>
    public static Mesh MeshOf(ShapeKind k) => k switch { ShapeKind.Box => Box, ShapeKind.Cylinder => Cylinder, _ => Sphere };

    /// <summary>Mitte und Größe einer Form in Einheiten, relativ zur Mitte der Feldoberfläche.</summary>
    public static (Vector3 Center, Vector3 Size) Placement(FormBlock s)
    {
        float cs = FormGrid.CellSize;
        var size = new Vector3(s.Width, s.Height, s.Depth) * cs;
        var center = new Vector3((s.I0 + s.I1 + 1) * 0.5f, (s.K0 + s.K1 + 1) * 0.5f, (s.J0 + s.J1 + 1) * 0.5f) * cs;
        return (center, size);
    }

    /// <summary>Umriss als „umgedrehte Hülle“: nur die Rückseiten einer etwas größeren Form, einfarbig.</summary>
    public static StandardMaterial3D OutlineMaterial(Color c) => new()
    {
        AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Front,
    };

    public override void _Process(double delta)
    {
        if (_building == null) return;
        long key = _building.FormPlotVersion;
        foreach (var p in _building.FormPlots) key = key * 31 + p.Version + p.Id * 7919;
        if (key == _key) return;
        _key = key;
        foreach (var c in GetChildren()) if (c is not Node3D { Name: var n } || !n.ToString().StartsWith("Weg")) c.QueueFree();
        var seen = new HashSet<(int, int)>();
        foreach (var plot in _building.FormPlots)
        {
            var origin = HexMetrics.Center(_terrain, plot.Field, plot.Layer);
            foreach (var s in plot.Shapes)
            {
                var (center, size) = Placement(s);
                bool ok = plot.StaticsOf(s).Ok;
                string color = ok ? s.Material.Look?.Color ?? "#b0a090" : "#d0483c";
                var node = new Node3D { Position = origin + center };
                node.AddChild(new MeshInstance3D
                {
                    Mesh = MeshOf(s.Kind), MaterialOverride = Mat(color, s.Built), Scale = size * 0.97f,
                    CastShadow = s.Built ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                });
                // Kanten: gebaut fast schwarz, geplant dunkelblau, kippend kräftig rot
                var edge = !ok ? new Color(0.55f, 0.05f, 0.05f) : s.Built ? new Color(0.1f, 0.08f, 0.06f) : new Color(0.1f, 0.22f, 0.5f);
                node.AddChild(new MeshInstance3D
                {
                    Mesh = MeshOf(s.Kind), MaterialOverride = Line(edge), Scale = size * 0.97f + new Vector3(Edge, Edge, Edge),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
                AddChild(node);
                seen.Add((plot.Id, s.Id));
                // neu gesetzt: kurz aufspringen (nicht beim ersten Aufbau)
                if (_known != null && !_known.Contains((plot.Id, s.Id)))
                {
                    node.Scale = new Vector3(0.55f, 0.55f, 0.55f);
                    var tw = CreateTween();
                    tw.TweenProperty(node, "scale", Vector3.One, 0.15).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
                }
            }
        }
        _known = seen;
    }

    /// <summary>Entfernter Block: schrumpft und verblasst in 0,15 s.</summary>
    public void Vanish(FormBlock s, Vector3 center, Vector3 size)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(s.Material.Look?.Color ?? "#b0a090"), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        var node = new MeshInstance3D { Name = "Weg", Mesh = MeshOf(s.Kind), MaterialOverride = mat, Position = center, Scale = size, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(node);
        var tw = CreateTween().SetParallel();
        tw.TweenProperty(node, "scale", size * 0.3f, 0.15);
        tw.TweenProperty(mat, "albedo_color:a", 0f, 0.15);
        tw.Chain().TweenCallback(Callable.From(node.QueueFree));
    }

    private StandardMaterial3D Line(Color c)
    {
        if (_lines.TryGetValue(c, out var m)) return m;
        return _lines[c] = OutlineMaterial(c);
    }

    private StandardMaterial3D Mat(string color, bool built)
    {
        string key = color + (built ? "+" : "");
        if (_mats.TryGetValue(key, out var m)) return m;
        // gebaut: fest; geplant: fast deckend, unterscheidbar an der blauen Kante
        if (built) return _mats[key] = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = 0.95f };
        var c = new Color(color) with { A = 0.93f };
        return _mats[key] = new StandardMaterial3D { AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.9f };
    }
}
