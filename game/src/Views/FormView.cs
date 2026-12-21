using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Views;

/// <summary>
/// Blöcke der Bauräume (ADR 0025): gebaute deckend, geplante durchscheinend in der Farbe ihres Materials, rot, wenn die Statik
/// sagt, dass sie kippen. Zeichnet nur neu, wenn sich ein Bauraum ändert.
/// </summary>
public partial class FormView : Node3D
{
    private BuildingState _building = null!;
    private TerrainGrid _terrain = null!;
    private long _key = -1;
    private readonly Dictionary<string, StandardMaterial3D> _mats = new();

    private static readonly BoxMesh Box = new() { Size = Vector3.One };
    private static readonly CylinderMesh Cylinder = new() { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 1 };
    private static readonly SphereMesh Sphere = new() { Radius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 10 };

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

    public override void _Process(double delta)
    {
        if (_building == null) return;
        long key = _building.FormPlotVersion;
        foreach (var p in _building.FormPlots) key = key * 31 + p.Version + p.Id * 7919;
        if (key == _key) return;
        _key = key;
        foreach (var c in GetChildren()) c.QueueFree();
        foreach (var plot in _building.FormPlots)
        {
            var origin = HexMetrics.Center(_terrain, plot.Field, plot.Layer);
            foreach (var s in plot.Shapes)
            {
                var (center, size) = Placement(s);
                string color = plot.StaticsOf(s).Ok ? s.Material.Look?.Color ?? "#b0a090" : "#d0483c";
                AddChild(new MeshInstance3D
                {
                    Mesh = MeshOf(s.Kind), MaterialOverride = Mat(color, s.Built), Position = origin + center, Scale = size * 0.98f,
                    CastShadow = s.Built ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }
    }

    private StandardMaterial3D Mat(string color, bool built)
    {
        string key = color + (built ? "+" : "");
        if (_mats.TryGetValue(key, out var m)) return m;
        // gebaut: fest und deckend; geplant: durchscheinend
        if (built) return _mats[key] = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = 0.95f };
        var c = new Color(color).Darkened(0.15f) with { A = 0.55f };
        return _mats[key] = new StandardMaterial3D { AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.9f };
    }
}
