using System;
using System.Collections.Generic;
using Godot;

namespace Kringelheim.Game.Views;

/// <summary>
/// Lädt fertige Low-Poly-Modelle (.glb/.gltf, CC0, siehe assets/models/QUELLEN.md) und backt sie zu einem einzigen
/// Mesh mit Vertexfarben: Die Grundfarbe jedes Materials wird in die Ecken geschrieben, damit die Modelle mit dem
/// gemeinsamen Schnitt-/Nebel-Material (<see cref="Cutaway"/>) und in MultiMeshes funktionieren.
/// Fehlt eine Datei, liefert die Bibliothek null und die Ansichten bleiben bei ihren Grundformen.
/// </summary>
public static class ModelLibrary
{
    public const string Deer = "res://assets/models/quaternius/deer.glb";
    public const string Fox = "res://assets/models/quaternius/fox.glb";
    public const string Wolf = "res://assets/models/quaternius/wolf.glb";
    public const string Pig = "res://assets/models/quaternius/pig.glb";
    public const string Rat = "res://assets/models/quaternius/rat.glb";
    public const string LeafTree = "res://assets/models/quaternius/tree.glb";
    public const string PineTree = "res://assets/models/kenney/tree_pine.glb";
    public const string WallPanel = "res://assets/models/kenney/paneling.glb";

    /// <summary>Ein Teilstück des Modells: Ecken in Modellkoordinaten (Knoten-Transform schon angewandt).</summary>
    private sealed record Part(Vector3[] Vertices, Vector3[]? Normals, Color[] Colors, int[]? Indices, string Material);

    private static readonly Dictionary<string, List<Part>?> _raw = new();
    private static readonly Dictionary<string, Mesh?> _baked = new();

    /// <summary>Begrenzungsquader aller Teile, oder null, wenn das Modell fehlt.</summary>
    public static Aabb? BoundsOf(string path)
    {
        var parts = Load(path);
        if (parts == null || parts.Count == 0) return null;
        Aabb? box = null;
        foreach (var p in parts)
            foreach (var v in p.Vertices)
                box = box is { } b ? b.Expand(v) : new Aabb(v, Vector3.Zero);
        return box;
    }

    /// <summary>
    /// Modell aufrecht auf Höhe <paramref name="height"/> skaliert, Fußpunkt auf y = 0, waagrecht mittig.
    /// <paramref name="keep"/> wählt Teile nach Materialname (null = alle); die Normierung gilt fürs ganze Modell,
    /// damit z. B. Stamm und Krone getrennt gebacken trotzdem zusammenpassen.
    /// </summary>
    public static Mesh? FitHeight(string path, float height, float yawDegrees = 0f, Func<string, bool>? keep = null, string tag = "") =>
        Fit(path, $"h{height}|{yawDegrees}|{tag}", b => height / Mathf.Max(b.Size.Y, 1e-6f), yawDegrees, keep);

    /// <summary>Wie <see cref="FitHeight"/>, aber die Länge entlang Z (nach dem Drehen) wird auf <paramref name="length"/> gebracht.</summary>
    public static Mesh? FitLength(string path, float length, float yawDegrees = 0f) =>
        Fit(path, $"l{length}|{yawDegrees}", b => length / Mathf.Max(b.Size.Z, 1e-6f), yawDegrees, null);

    /// <summary>
    /// Modell in einen Einheitswürfel (-0,5 … 0,5 in allen Achsen) gepresst, je Achse eigens skaliert:
    /// Ersatz für eine BoxMesh mit Size = 1, die über die Knoten-Skalierung ihre Maße bekommt.
    /// </summary>
    public static Mesh? UnitBox(string path)
    {
        string key = path + "|unit";
        if (_baked.TryGetValue(key, out var cached)) return cached;
        Mesh? mesh = null;
        if (BoundsOf(path) is { } b)
        {
            var scale = new Vector3(1f / Mathf.Max(b.Size.X, 1e-6f), 1f / Mathf.Max(b.Size.Y, 1e-6f), 1f / Mathf.Max(b.Size.Z, 1e-6f));
            var xf = new Transform3D(Basis.Identity.Scaled(scale), Vector3.Zero) * new Transform3D(Basis.Identity, -(b.Position + b.Size / 2));
            mesh = Bake(Load(path)!, xf, null);
        }
        return _baked[key] = mesh;
    }

    private static Mesh? Fit(string path, string key, Func<Aabb, float> scaleOf, float yawDegrees, Func<string, bool>? keep)
    {
        key = path + "|" + key;
        if (_baked.TryGetValue(key, out var cached)) return cached;
        Mesh? mesh = null;
        if (BoundsOf(path) is { } b0)
        {
            // erst drehen, dann im gedrehten Quader messen
            var rot = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDegrees)), Vector3.Zero);
            var b = rot * b0;
            float s = scaleOf(b);
            var foot = new Vector3(b.Position.X + b.Size.X / 2, b.Position.Y, b.Position.Z + b.Size.Z / 2);
            var xf = new Transform3D(Basis.Identity.Scaled(Vector3.One * s), Vector3.Zero) * new Transform3D(Basis.Identity, -foot) * rot;
            mesh = Bake(Load(path)!, xf, keep);
        }
        return _baked[key] = mesh;
    }

    private static Mesh? Bake(List<Part> parts, Transform3D xf, Func<string, bool>? keep)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var normalBasis = xf.Basis.Inverse().Transposed();
        int added = 0;
        foreach (var p in parts)
        {
            if (keep != null && !keep(p.Material)) continue;
            int n = p.Indices?.Length ?? p.Vertices.Length;
            for (int k = 0; k < n; k++)
            {
                int i = p.Indices?[k] ?? k;
                st.SetColor(p.Colors[i]);
                if (p.Normals != null) st.SetNormal((normalBasis * p.Normals[i]).Normalized());
                st.AddVertex(xf * p.Vertices[i]);
                added++;
            }
        }
        if (added == 0) return null;
        st.Index();
        return WithLods(st.Commit());
    }

    /// <summary>
    /// Erzeugt vereinfachte Stufen (Mesh-LOD): Godot zeichnet dann je nach Größe im Bild weniger Dreiecke, auch in
    /// MultiMeshes. Die Modelle haben 15- bis 40-mal mehr Dreiecke als die alten Grundformen.
    /// </summary>
    private static Mesh WithLods(ArrayMesh mesh)
    {
        var im = new ImporterMesh();
        im.AddSurface(Mesh.PrimitiveType.Triangles, mesh.SurfaceGetArrays(0));
        im.GenerateLods(25f, 60f, new Godot.Collections.Array());
        return im.GetMesh();
    }

    /// <summary>
    /// Feste vereinfachte Fassung eines gebackenen Modells mit höchstens etwa <paramref name="maxTriangles"/> Dreiecken
    /// (gröbste Stufe, falls keine so klein ist). Für Fälle, in denen die automatische Stufenwahl nicht greift, etwa
    /// viele kleine Tiere in einer großen MultiMesh.
    /// </summary>
    public static Mesh Simplified(Mesh mesh, int maxTriangles)
    {
        var arrays = mesh.SurfaceGetArrays(0);
        if (arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length / 3 <= maxTriangles) return mesh;
        var im = new ImporterMesh();
        im.AddSurface(Mesh.PrimitiveType.Triangles, arrays);
        im.GenerateLods(25f, 60f, new Godot.Collections.Array());
        int[]? best = null;
        for (int l = 0; l < im.GetSurfaceLodCount(0); l++)
        {
            best = im.GetSurfaceLodIndices(0, l);
            if (best.Length / 3 <= maxTriangles) break;
        }
        if (best == null) return mesh;
        arrays[(int)Mesh.ArrayType.Index] = best;
        var simple = new ArrayMesh();
        simple.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return simple;
    }

    private static List<Part>? Load(string path)
    {
        if (_raw.TryGetValue(path, out var cached)) return cached;
        List<Part>? parts = null;
        // "-- --ohne-modelle": nur Grundformen (zum Vergleichen, etwa bei Leistungsmessungen)
        if (!System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "--ohne-modelle") && ResourceLoader.Exists(path) && ResourceLoader.Load<PackedScene>(path) is { } scene)
        {
            parts = new List<Part>();
            var root = scene.Instantiate<Node>();
            Collect(root, Transform3D.Identity, parts);
            root.Free();
        }
        else GD.Print($"ModelLibrary: {path} fehlt, bleibe bei Grundformen");
        return _raw[path] = parts;
    }

    private static void Collect(Node node, Transform3D parent, List<Part> parts)
    {
        var xf = node is Node3D n3 ? parent * n3.Transform : parent;
        if (node is MeshInstance3D { Mesh: { } mesh } mi)
        {
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                var arrays = mesh.SurfaceGetArrays(s);
                var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                if (verts.Length == 0) continue;
                var normals = arrays[(int)Mesh.ArrayType.Normal].VariantType == Variant.Type.Nil ? null : arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var vcol = arrays[(int)Mesh.ArrayType.Color].VariantType == Variant.Type.Nil ? null : arrays[(int)Mesh.ArrayType.Color].AsColorArray();
                var idx = arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil ? null : arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                var mat = mi.GetSurfaceOverrideMaterial(s) ?? mesh.SurfaceGetMaterial(s);
                var albedo = mat is BaseMaterial3D bm ? bm.AlbedoColor : Colors.White;
                var colors = new Color[verts.Length];
                for (int i = 0; i < verts.Length; i++) colors[i] = vcol is { Length: > 0 } && i < vcol.Length ? albedo * vcol[i] : albedo;
                var world = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++) world[i] = xf * verts[i];
                Vector3[]? wn = null;
                if (normals is { Length: > 0 } && normals.Length == verts.Length)
                {
                    var nb = xf.Basis.Inverse().Transposed();
                    wn = new Vector3[normals.Length];
                    for (int i = 0; i < normals.Length; i++) wn[i] = (nb * normals[i]).Normalized();
                }
                parts.Add(new Part(world, wn, colors, idx is { Length: > 0 } ? idx : null, mat?.ResourceName ?? ""));
            }
        }
        foreach (var c in node.GetChildren()) Collect(c, xf, parts);
    }

    /// <summary>Mittlere Eckfarbe eines gebackenen Mesh (zum Umfärben auf die Farbe einer Art).</summary>
    public static Color AverageColor(Mesh mesh)
    {
        var cols = mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Color].AsColorArray();
        if (cols.Length == 0) return Colors.White;
        float r = 0, g = 0, b = 0;
        foreach (var c in cols) { r += c.R; g += c.G; b += c.B; }
        return new Color(r / cols.Length, g / cols.Length, b / cols.Length);
    }

    /// <summary>Faktor, der <paramref name="from"/> auf <paramref name="to"/> bringt (je Kanal, begrenzt).</summary>
    public static Color Tint(Color to, Color from) => new(
        Mathf.Clamp(to.R / Mathf.Max(from.R, 0.01f), 0f, 3f),
        Mathf.Clamp(to.G / Mathf.Max(from.G, 0.01f), 0f, 3f),
        Mathf.Clamp(to.B / Mathf.Max(from.B, 0.01f), 0f, 3f));

    /// <summary>Material eines Stamms (Holz, Rinde) – zum Aufteilen eines Baummodells in Stamm und Krone.</summary>
    public static bool IsWood(string material)
    {
        var m = material.ToLowerInvariant();
        return m.Contains("wood") || m.Contains("brown") || m.Contains("trunk") || m.Contains("bark");
    }
}
