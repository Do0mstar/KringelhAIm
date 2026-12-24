using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Baufläche aus mehreren Feldern (Adrian, 23.12.2026: „man soll auch größer als ein hex feld bauen können man will ja
/// richtig basteln“). Mit leerer Hand über ein angrenzendes Feld fahren: Es hebt sich mit „+“ ab, Klick nimmt es dazu.
/// Rechtsklick auf ein leeres Randfeld nimmt es wieder weg, solange die Fläche zusammenhängt. Nur bebaubare Felder auf der
/// Höhe des Startfelds; sonst steht beim Darüberfahren, warum nicht. Alle Prüfungen „liegt auf der Baufläche“ laufen über
/// <see cref="OnArea"/>.
/// </summary>
public partial class Observer
{
    private static class Flaeche
    {
        /// <summary>Höchstens so viele Felder.</summary>
        public static int MaxFields = 7;
        /// <summary>Innenradius eines Felds im Physikraum (m).</summary>
        public static float Radius = WorkRadius;
        /// <summary>So viel Rand (m) bleibt um die Fläche hell.</summary>
        public static float Clear = 1.2f;
        /// <summary>Die Sicht wächst je Feldbreite Abstand der Felder von der Mitte um diesen Anteil.</summary>
        public static float ViewGrow = 1.0f;
    }

    private readonly List<int> _bpFields = new();
    private readonly Dictionary<int, Vector3> _fieldAt = new();          // Feldmitte im Physikraum relativ zum Startfeld (y = 0)
    private readonly Dictionary<int, CollisionShape3D> _fieldShapes = new();
    private StaticBody3D? _floor;
    private CollisionShape3D? _floorEdge; // Gelände rundherum, auf der Höhe des tiefsten Felds
    /// <summary>Der Boden trägt 5 cm über dem Feld: So lag er bisher (über die Rand-Ebene), alle Höhen sind darauf eingestellt.</summary>
    private const float FloorLift = 0.05f;
    private Node3D? _areaView;
    private MeshInstance3D? _areaHex;
    private Label3D? _areaLabel;
    private (int Field, bool Add, string? Why)? _areaHover;
    private string _areaMsg = "";
    private double _areaMsgUntil;
    private int _areaMsgField = -1;
    private float _viewBase;

    private Vector3[]? _edgeNormals;

    /// <summary>Richtungen zu den sechs Nachbarn (Kantennormalen): Kante n liegt zwischen Ecke n und n+1.</summary>
    private Vector3[] EdgeNormals => _edgeNormals ??= Enumerable.Range(0, 6).Select(n =>
    {
        var c = HexCorners(Flaeche.Radius);
        return (((c[n] + c[(n + 1) % 6]) / 2f) with { Y = 0 }).Normalized();
    }).ToArray();

    /// <summary>Liegt der Punkt (Physikraum relativ zu PhysOrigin, Meter) auf einem Feld der Baufläche, mit Rand?</summary>
    // läuft jeden Schritt für jedes Teil: Schleifen statt LINQ, damit nichts für den Müllsammler anfällt
    private bool OnArea(Vector3 local, float margin = 0f)
    {
        foreach (var c in _fieldAt.Values)
            if (InHex(local - c, margin)) return true;
        return false;
    }

    private bool InHex(Vector3 d, float margin)
    {
        foreach (var n in EdgeNormals)
            if (d.X * n.X + d.Z * n.Z > Flaeche.Radius + margin) return false;
        return true;
    }

    private Vector3 FieldOffset(int f)
    {
        var t = _host.Sim.World.Terrain;
        float layer = t.Layers[_bpField];
        var d = (HexMetrics.Center(t, f, layer) - HexMetrics.Center(t, _bpField, layer)) * Meters;
        // Grund auf seiner echten Höhe (Wasserbau: vom Ufer hinaus in den Teich), wie die Simulation ihn zählt
        return new Vector3(d.X, Sim.Bauen.BuildingState.GroundOf(_host.Sim.World, _bpField, f), d.Z);
    }

    private IEnumerable<int> NeighborsOf(int f)
    {
        var t = _host.Sim.World.Terrain;
        var c = t.CoordOf(f);
        foreach (var (o, _) in HexCoord.SpiralOffsets(1))
        {
            if (c.DistanceTo(c + o) != 1) continue;
            var (col, row) = (c + o).ToOffset();
            if (t.InBounds(col, row)) yield return row * t.Width + col;
        }
    }

    /// <summary>Warum ein Feld nicht dazu kann, oder null.</summary>
    private string? AddProblem(int f)
    {
        var w = _host.Sim.World;
        if (_bpFields.Count >= Flaeche.MaxFields) return $"Höchstens {Flaeche.MaxFields} Felder";
        // höchstens eine Schicht Stufe zu jedem Nachbarfeld der Fläche: die Stufe ist fest und lückenlos
        if (!Sim.Bauen.BuildingState.StepFits(w, _bpFields, f)) return "Liegt zu hoch oder zu tief";
        if (w.Building.CraftAt(f)?.Origin != _bpField && !w.Building.CanCraftOn(w, f)) return WhyNotBuild(f);
        return null;
    }

    /// <summary>Warum ein Feld nicht weg kann, oder null.</summary>
    private string? RemoveProblem(int f)
    {
        if (f == _bpField) return "Das Startfeld bleibt";
        var c = _fieldAt[f];
        foreach (var p in _pieces)
        {
            var tr = p.Body.GlobalTransform;
            if (p.Points.Any(pt => InHex(tr * pt - PhysOrigin - c, 0.05f)) || p.Stuck && InHex(p.Hole - PhysOrigin - c, 0.05f))
                return "Erst die Teile darauf wegräumen";
        }
        // hängt der Rest noch zusammen?
        var rest = _bpFields.Where(x => x != f).ToHashSet();
        var seen = new HashSet<int> { _bpField };
        var todo = new Queue<int>(seen);
        while (todo.Count > 0)
            foreach (var n in NeighborsOf(todo.Dequeue()))
                if (rest.Contains(n) && seen.Add(n)) todo.Enqueue(n);
        return seen.Count == rest.Count ? null : "Die Fläche muss zusammenhängen";
    }

    private void StartArea()
    {
        _bpFields.Clear();
        _fieldAt.Clear();
        _fieldShapes.Clear();
        _areaHover = null;
        _viewBase = _cam.Size;
        _areaHex = new MeshInstance3D
        {
            Mesh = HexFan(Flaeche.Radius, 0.03f),
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(1f, 0.92f, 0.6f, 0.35f),
            },
            Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _areaLabel = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FontSize = 64, OutlineSize = 18, PixelSize = 0.004f,
            Modulate = new Color(1f, 0.95f, 0.75f), OutlineModulate = new Color(0.12f, 0.08f, 0.04f), Visible = false,
        };
        _bpView!.AddChild(_areaHex);
        _bpView.AddChild(_areaLabel);
        foreach (int f in StandAt(_bpField)?.Fields ?? new List<int> { _bpField }) AddField(f);
    }

    private void AddField(int f)
    {
        var at = FieldOffset(f);
        _bpFields.Add(f);
        _fieldAt[f] = at;
        var hex = HexCorners(Flaeche.Radius).Select(p => p + at).ToArray();
        // tief genug, dass die Stufe zum tieferen Nachbarfeld geschlossen ist
        var prism = hex.Select(p => p with { Y = at.Y + FloorLift }).Concat(hex.Select(p => p with { Y = at.Y - 2.5f })).ToArray();
        var shape = new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = prism } };
        _floor!.AddChild(shape);
        _fieldShapes[f] = shape;
        AreaChanged();
        RebuildArea();
    }

    private void RemoveField(int f)
    {
        _bpFields.Remove(f);
        _fieldAt.Remove(f);
        if (_fieldShapes.Remove(f, out var shape)) shape.QueueFree();
        AreaChanged();
        RebuildArea();
    }

    /// <summary>Nach Feld dazu/weg: Rand des Geländes unter den tiefsten Grund, Wasseroberflächen.</summary>
    private void AreaChanged()
    {
        // die Ebene geht durch den Ursprung, die Höhe kommt über die Lage (unter Jolt zählt der Abstand der Ebene verkehrt
        // herum: die alte Ebene auf -0,05 lag dort auf +0,05, und alles ist darauf eingestellt)
        if (_floorEdge != null) _floorEdge.Position = new Vector3(0, MinFieldY + FloorLift, 0);
        RefreshWater();
    }

    private static ArrayMesh HexFan(float r, float y)
    {
        var c = HexCorners(r);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int n = 0; n < 6; n++)
        {
            st.AddVertex(new Vector3(0, y, 0));
            st.AddVertex(c[(n + 1) % 6] with { Y = y });
            st.AddVertex(c[n] with { Y = y });
        }
        return st.Commit();
    }

    /// <summary>Helle Fläche je Feld, Rand nur außen herum, Abdunklung und Arbeitslicht passend zur Ausdehnung, Sicht.</summary>
    private void RebuildArea()
    {
        var view = _bpView!;
        _areaView?.QueueFree();
        _areaView = new Node3D { Name = "Baufläche" };
        view.AddChild(_areaView);
        var corners = HexCorners(Flaeche.Radius);
        var area = new ImmediateMesh();
        area.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (var c in _fieldAt.Values)
            for (int n = 0; n < 6; n++)
            {
                area.SurfaceAddVertex(c + new Vector3(0, 0.01f, 0));
                area.SurfaceAddVertex(c + (corners[(n + 1) % 6] with { Y = 0.01f }));
                area.SurfaceAddVertex(c + (corners[n] with { Y = 0.01f }));
            }
        area.SurfaceEnd();
        _areaView.AddChild(new MeshInstance3D { Mesh = area, MaterialOverride = Unshaded(new Color(0.86f, 0.8f, 0.66f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // Rand: nur Kanten, hinter denen kein Feld der Fläche liegt
        var rim = new ImmediateMesh();
        rim.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (var c in _fieldAt.Values)
            for (int n = 0; n < 6; n++)
            {
                var across = c + EdgeNormals[n] * (2f * Flaeche.Radius);
                if (_fieldAt.Values.Any(o => o.DistanceTo(across) < 0.2f)) continue;
                Strip(rim, c + (corners[n] with { Y = 0.015f }), c + (corners[(n + 1) % 6] with { Y = 0.015f }), 0.025f);
            }
        rim.SurfaceEnd();
        _areaView.AddChild(new MeshInstance3D { Mesh = rim, MaterialOverride = Unshaded(new Color(0.3f, 0.24f, 0.18f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // Umgebung abdunkeln, alles innerhalb der Ausdehnung plus Rand bleibt hell
        float extent = _fieldAt.Values.Max(c => c.Length()) + Flaeche.Radius / 0.8660254f;
        var dim = new ImmediateMesh();
        dim.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        var outer = HexCorners(27f + extent);
        var inner = HexCorners(extent + Flaeche.Clear);
        for (int n = 0; n < 6; n++)
        {
            int m = (n + 1) % 6;
            var (i0, i1, o0, o1) = (inner[n] with { Y = 0.25f }, inner[m] with { Y = 0.25f }, outer[n] with { Y = 0.25f }, outer[m] with { Y = 0.25f });
            dim.SurfaceAddVertex(i0); dim.SurfaceAddVertex(o1); dim.SurfaceAddVertex(o0);
            dim.SurfaceAddVertex(i0); dim.SurfaceAddVertex(i1); dim.SurfaceAddVertex(o1);
        }
        dim.SurfaceEnd();
        _areaView.AddChild(new MeshInstance3D { Mesh = dim, MaterialOverride = Unshaded(new Color(0.05f, 0.04f, 0.06f, 0.5f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // Arbeitslicht über der Mitte der Fläche, Reichweite mit der Ausdehnung
        var mid = _fieldAt.Values.Aggregate(Vector3.Zero, (s, c) => s + c) / _fieldAt.Count;
        if (view.GetNodeOrNull<OmniLight3D>("Arbeitslicht") is { } lamp)
        {
            lamp.Position = mid + new Vector3(0, 4f + extent * 0.5f, 0);
            lamp.OmniRange = 8f + extent * 1.5f;
        }
        // Bäume über der ganzen Fläche ausblenden, Sicht auf die Mitte, weiter heraus
        float spread = _fieldAt.Values.Max(c => c.DistanceTo(mid));
        if (GetNodeOrNull<Views.Cutaway>("../Presentation/Cutaway") is { } cut) cut.Radius = 0.5f + spread / Meters;
        _cam.Size = _viewBase * (1f + Flaeche.ViewGrow * spread / (2f * Flaeche.Radius));
        _rig.MaxSize = Mathf.Max(_rig.MaxSize, _cam.Size);
        var right = Flat(_cam.GlobalBasis.X).Normalized();
        _rig.Position = _bpWorld + mid / Meters - right * (Kasten.ViewShift * _cam.Size)
            + Vector3.Up * (Kasten.ViewLift / Meters);
        _rig.PivotAt(_bpWorld + mid / Meters); // Sicht dreht um die Mitte der Baufläche (neben der Tafel), nicht um den Rig-Punkt
    }

    /// <summary>Jedes Bild: Feld unter der leeren Hand hervorheben („+“ oder warum nicht).</summary>
    private void UpdateAreaHover()
    {
        if (_areaHex == null || _areaLabel == null) return;
        _areaHover = null;
        var mouse = _scriptMouse ?? GetViewport().GetMousePosition();
        bool overGui = _scriptMouse == null && GetViewport().GuiGetHoveredControl() != null;
        if (_held == null && _hovered == null && _lashHover == null && !overGui)
        {
            var (o, d) = PhysRay(mouse);
            if (d.Y < -1e-4f)
            {
                // jedes Feld auf seiner Höhe treffen (die Fläche darf Stufen haben)
                Vector3 HitAt(float y) => o + d * ((PhysOrigin.Y + y - o.Y) / d.Y) - PhysOrigin;
                int inSet = _fieldAt.FirstOrDefault(kv => InHex(HitAt(kv.Value.Y) - kv.Value, 0f), new KeyValuePair<int, Vector3>(-1, default)).Key;
                if (inSet < 0)
                    foreach (var f in _bpFields.SelectMany(NeighborsOf).Distinct())
                    {
                        var fo = FieldOffset(f);
                        if (_fieldAt.ContainsKey(f) || !InHex(HitAt(fo.Y) - fo, 0f)) continue;
                        _areaHover = (f, true, AddProblem(f));
                        break;
                    }
                else if (inSet != _bpField) _areaHover = (inSet, false, null);
            }
        }
        bool msg = Now < _areaMsgUntil && _areaMsgField >= 0;
        if (_areaHover is { Add: true } h || msg)
        {
            int f = msg ? _areaMsgField : _areaHover!.Value.Field;
            var at = _fieldAt.TryGetValue(f, out var c) ? c : FieldOffset(f);
            _areaHex.Position = at;
            _areaHex.Visible = !msg;
            _areaLabel.Position = at + new Vector3(0, 0.35f, 0);
            _areaLabel.Text = msg ? _areaMsg : _areaHover!.Value.Why ?? "+";
            _areaLabel.Visible = true;
        }
        else _areaHex.Visible = _areaLabel.Visible = false;
    }

    /// <summary>Klick mit leerer Hand neben die Fläche: Feld dazu. true, wenn der Klick dafür verbraucht wurde.</summary>
    private bool AreaClick()
    {
        if (_areaHover is not { Add: true } h) return false;
        if (h.Why != null) { AreaMessage(h.Field, h.Why); return true; }
        AddField(h.Field);
        _areaHover = null;
        _bpShown = "";
        return true;
    }

    /// <summary>Rechtsklick auf ein Feld der Fläche (nicht das Startfeld): weg, wenn es leer ist und der Rest zusammenhängt.</summary>
    private bool AreaRightClick()
    {
        if (_areaHover is not { Add: false } h) return false;
        if (RemoveProblem(h.Field) is { } why) { AreaMessage(h.Field, why); return true; }
        RemoveField(h.Field);
        _areaHover = null;
        _bpShown = "";
        return true;
    }

    private void AreaMessage(int f, string text)
    {
        _areaMsg = text;
        _areaMsgField = f;
        _areaMsgUntil = Now + 1.5;
    }
}
