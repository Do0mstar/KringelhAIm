using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game.Views;

/// <summary>
/// Schlichte Darstellung für frei Gebautes, das nicht aus dem Baumodus kommt, sondern vom Teststand (Feuerstelle, Töpferei):
/// je Teil ein einfacher Körper in seiner Ruhelage. Was der Spieler baut, zeigt der Observer selbst (Observer.Gebautes.cs).
/// </summary>
public partial class PlainCraftView : Node3D
{
    private static readonly SphereMesh Lump = new() { Radius = 1f, Height = 2f, RadialSegments = 7, Rings = 3 };
    private static readonly BoxMesh Slab = new() { Size = Vector3.One * 2f };
    private static readonly CylinderMesh Rod = new() { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = 6, Rings = 1 };
    private static readonly Dictionary<CraftKind, StandardMaterial3D> Colors = new()
    {
        [CraftKind.Stone] = Mat(new(0.55f, 0.54f, 0.5f)), [CraftKind.Stick] = Mat(new(0.45f, 0.3f, 0.18f)),
        [CraftKind.Leaves] = Mat(new(0.45f, 0.5f, 0.2f)), [CraftKind.Clay] = Mat(new(0.6f, 0.36f, 0.24f)), [CraftKind.ClayLayer] = Mat(new(0.6f, 0.36f, 0.24f)),
    };

    private readonly CraftSite _site;
    private readonly Dictionary<int, Node3D> _parts = new();
    private int _version = -1;

    /// <param name="at">Mitte des Startfelds in der Welt.</param>
    public PlainCraftView(CraftSite site, Vector3 at)
    {
        _site = site;
        Position = at;
        Scale = Vector3.One / BuildingState.FieldMeters;
        foreach (var p in site.Parts)
        {
            var root = _parts[p.Id] = new Node3D();
            AddChild(root);
            if (p.Kind == CraftKind.Stick)
                foreach (var s in p.Segments) root.AddChild(Body(Rod, p.Kind, RodAt(V(s.From), V(s.To), s.Radius)));
            else
            {
                var up = V(p.AxisZ).Cross(V(p.AxisX)).Normalized() * p.HalfHeight;
                var mesh = p.Kind is CraftKind.ClayLayer || p.HalfHeight < 0.07f ? (Mesh)Slab : Lump;
                root.AddChild(Body(mesh, p.Kind, new Transform3D(new Basis(V(p.AxisX), up, V(p.AxisZ)), V(p.Center))));
            }
        }
    }

    /// <summary>Im Baumodus und nach dem Umbauen übernimmt der Observer; verbrannte Stöcke verschwinden.</summary>
    public void Refresh(bool shown)
    {
        Visible = shown;
        if (_version == _site.Version) return;
        _version = _site.Version;
        foreach (var (id, node) in _parts) node.Visible = !_site.Burnt.Contains(id);
    }

    /// <summary>Gibt die Bilder gebrochener Teile heraus; sie gehören dann nicht mehr hierher.</summary>
    public List<Node3D> Take(IEnumerable<int> ids)
    {
        var taken = new List<Node3D>();
        foreach (int id in ids) if (_parts.Remove(id, out var node)) taken.Add(node);
        return taken;
    }

    private static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    private static Transform3D RodAt(Vector3 a, Vector3 b, float r)
    {
        var y = b - a;
        var x = (Mathf.Abs(y.Normalized().Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(y).Normalized();
        return new Transform3D(new Basis(x * r, y, x.Cross(y).Normalized() * r), (a + b) / 2f);
    }

    private static MeshInstance3D Body(Mesh mesh, CraftKind kind, Transform3D at) => new() { Mesh = mesh, MaterialOverride = Colors[kind], Transform = at };

    private static StandardMaterial3D Mat(Color c) => new() { AlbedoColor = c, Roughness = 0.9f };
}
