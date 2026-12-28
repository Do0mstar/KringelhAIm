using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kringelheim.Sim.Bauen;
using NVec = System.Numerics.Vector3;

namespace Kringelheim.Game;

/// <summary>
/// Erkennen im Baumodus (ADR 0026; Adrian, 23.12.2026: „mit einer Art Feedback rückmelden, dass es von dem Spiel als das
/// erkannt wurde“): Sobald alles ruht, sucht <see cref="SpotFinder"/> Plätze. Jeder bekommt einen grünen Ring am Boden und
/// ein Schild; ein neuer blitzt kurz auf. Was fast einer ist, steht mit dem, was fehlt, auf der Tafel.
/// </summary>
public partial class Observer
{
    private static class Erkennen
    {
        /// <summary>So oft (s) wird nachgesehen.</summary>
        public static float Every = 0.25f;
        /// <summary>So lange (s) leuchtet ein neuer Platz auf.</summary>
        public static float Flash = 1.2f;
        /// <summary>Nach „Fertig“ wartet der Baumodus höchstens so lange (s), bis alles ruht.</summary>
        public static float FinishWait = 4f;
        public static Color Good = new(0.45f, 0.9f, 0.45f), Bad = new(1f, 0.55f, 0.3f);
    }

    private sealed class SpotMark
    {
        public SpotShape Shape = null!;
        public Node3D View = null!;
        public StandardMaterial3D Ring = null!;
        public Label3D Label = null!;
        public double Since;
        public float Up; // Höhe des Schilds (m)
    }

    private List<SpotShape> _spots = new();
    private List<SpotHint> _spotHints = new();
    private readonly List<SpotMark> _marks = new();
    private double _spotsAt;
    private long _spotsKey;
    /// <summary>Laufende Suche im Hintergrund und die Lage der Teile, für die sie gilt.</summary>
    private Task<(List<SpotShape> Spots, List<SpotHint> Hints)>? _spotSearch;
    private long _spotSearchKey;
    private double _finishAt = -1;

    private void StartSpots()
    {
        _spotsAt = 0;
        _spotsKey = 0;
        _spotSearch = null;
    }

    private void StopSpots()
    {
        _spotSearch = null; // ein spätes Ergebnis verfällt
        _marks.Clear(); // die Knoten verschwinden mit der Ansicht
        _spots = new();
        _spotHints = new();
    }

    /// <summary>„Fertig“: loslassen, Wetterproben aus, und sobald alles ruht, zurück in die Welt.</summary>
    private void FinishBauPhysik()
    {
        if (_bp == null) return;
        CancelSpan();
        ReleasePiece();
        if (_raining) SetRain(false);
        if (_blowing) SetWind(false);
        _finishAt = Now;
    }

    private bool FinishReady()
    {
        if (_held != null) { _finishAt = -1; return false; } // er baut doch weiter
        return _rowQueue.Count == 0 && Now - _finishAt > 0.15 && _dig == null && AllStill() || Now - _finishAt > Erkennen.FinishWait;
    }

    private bool AllStill() => _pieces.All(p => Asleep(p) || p.Body.Freeze || Motion(p) is var m && m.V < Gerüst.StillSpeed && m.W < Gerüst.StillSpin);

    /// <summary>
    /// Ruht alles und hat sich etwas geändert, wird neu gesucht. Bei vielen Teilen dauert das länger als ein Bild, deshalb
    /// rechnet es im Hintergrund auf einer Kopie der Teile; aus der Welt liest es nur Höhen und Wassertiefen.
    /// </summary>
    private void LookForSpots()
    {
        if (_spotSearch is { IsCompleted: true } done)
        {
            _spotSearch = null;
            if (done.IsFaulted) GD.PushError($"Plätze suchen: {done.Exception}");
            else if (_spotSearchKey == _spotsKey) { (_spots, _spotHints) = done.Result; ShowSpots(); }
        }
        if (Now < _spotsAt || _strewing || _raking || _held != null || _dig != null || _spotSearch != null) return;
        _spotsAt = Now + Erkennen.Every;
        if (!AllStill()) return;
        // auf 2 cm gerundete Lage aller Teile: leises Kriechen zählt nicht als Änderung
        long key = _pieces.Count * 7919L + _lashings.Count + 1;
        foreach (var p in _pieces)
            if (p.Thatch is { } t) key = System.HashCode.Combine(key, p.Id, t.Shingles.Count, (int)(2f * t.Shingles.Sum(s => s.Fill)));
        foreach (var p in _pieces)
            foreach (var b in BodiesOf(p))
            {
                var at = ((b.GlobalPosition - PhysOrigin) / 0.02f).Round();
                var ax = (b.GlobalBasis.X * 20f).Round();
                key = System.HashCode.Combine(key, p.Id, at, ax);
            }
        if (key == _spotsKey) return;
        _spotsKey = key;
        _spotSearchKey = key;
        var (world, origin, fields, parts, ties) = (_host.Sim.World, _bpField, _bpFields.ToList(), CraftParts(), CraftTies());
        _spotSearch = Task.Run(() => BuildingState.FindSpots(world, origin, fields, parts, ties));
    }

    // ---------------- Teile für die Simulation ----------------

    private static NVec N(Vector3 v) => new(v.X, v.Y, v.Z);

    private List<CraftPart> CraftParts() => _pieces.SelectMany(PartsOf).ToList(); // Dachflächen als einzelne Bündel (Dach.cs)

    private List<(int A, int B)> CraftTies() => _lashings.Select(l => (l.A.Id, l.B.Id)).ToList();

    private CraftPart ToCraftPart(Piece p)
    {
        if (ClayPart(p) is { } clay) return clay; // Lehm (Observer.Bauphysik.Lehm.cs)
        if (p.IsStick)
        {
            var segs = new List<CraftSegment>();
            for (int i = 0; i < p.Segs.Count; i++)
            {
                var t = SegTf(p, i);
                segs.Add(new CraftSegment(N(t * p.Segs[i].From - PhysOrigin), N(t * p.Segs[i].To - PhysOrigin), p.Segs[i].R));
            }
            var (a, b) = (EndAt(p, -1) - PhysOrigin, EndAt(p, 1) - PhysOrigin);
            // kurze Stöcke haben kein eigenes Längenmaß im Glied: die Enden der Stücke zählen
            return new CraftPart(p.Id, CraftKind.Stick, N((a + b) / 2f), N((b - a) / 2f), NVec.Zero, p.Radius, segs, p.Stuck);
        }
        var min = p.Points.Aggregate((x, y) => x.Min(y));
        var max = p.Points.Aggregate((x, y) => x.Max(y));
        var half = (max - min) / 2f;
        var tr = p.Body.GlobalTransform;
        return new CraftPart(p.Id, p.IsLeaves ? CraftKind.Leaves : CraftKind.Stone, N(tr * ((min + max) / 2f) - PhysOrigin),
            N(tr.Basis.X * half.X), N(tr.Basis.Z * half.Z), half.Y, System.Array.Empty<CraftSegment>());
    }

    // ---------------- Schilder ----------------

    private void ShowSpots()
    {
        var old = _marks.ToList();
        _marks.Clear();
        foreach (var s in _spots)
        {
            var same = old.Find(m => m.Shape.Kind == s.Kind && NVec.Distance(m.Shape.Center, s.Center) < 0.5f);
            if (same != null) old.Remove(same);
            else GD.Print($"Erkannt: {Plaetze.Describe(s)}");
            _marks.Add(MakeMark(s, same?.Since ?? Now));
            same?.View.QueueFree();
        }
        foreach (var m in old) m.View.QueueFree();
        _bpShown = "";
    }

    private SpotMark MakeMark(SpotShape s, double since)
    {
        var color = s.Problem == null ? Erkennen.Good : Erkennen.Bad;
        var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = color, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        var view = new Node3D { Name = "Platz", Position = new Vector3(s.Center.X, s.Kind == SpotKind.Jetty || s.Way.Count > 0 ? s.Center.Y + 0.03f : 0.02f, s.Center.Z) };
        var (along, across) = s.Kind switch { SpotKind.Fireplace => (s.Size + 0.3f, s.Size + 0.3f), SpotKind.Bed => (s.Size * 0.7f, s.Size * 0.45f), SpotKind.Jetty => (0.4f, 0.3f), _ => (s.Size * 0.5f + 0.2f, 0.3f) };
        view.AddChild(new MeshInstance3D
        {
            Mesh = s.Kind == SpotKind.Pen ? FloorDots(s) : OvalBand(along, across, 0.05f), MaterialOverride = mat, Rotation = new Vector3(0, -s.Angle, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        float up = s.Kind == SpotKind.DryingRack ? s.Center.Y + 0.25f : 0.45f;
        var label = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FontSize = 52, OutlineSize = 18, PixelSize = 0.0032f, RenderPriority = 5, OutlineRenderPriority = 4,
            Modulate = color.Lightened(0.35f), OutlineModulate = new Color(0.08f, 0.14f, 0.06f), Position = new Vector3(0, up, 0),
            Text = (s.Problem == null ? "✓ " : "! ") + Spot.NameOf(s.Kind),
        };
        view.AddChild(label);
        _bpView!.AddChild(view);
        return new SpotMark { Shape = s, View = view, Ring = mat, Label = label, Since = since, Up = up };
    }

    /// <summary>Gehege: die Fläche im Zaun als Punkte am Boden, denn ihre Form kann beliebig krumm sein.</summary>
    private static ArrayMesh FloorDots(SpotShape s)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int n = 10;
        const float r = 0.09f;
        foreach (var p in s.Floor)
        {
            var c = new Vector3(p.X - s.Center.X, 0, p.Y - s.Center.Z);
            for (int i = 0; i < n; i++)
            {
                st.AddVertex(c);
                st.AddVertex(c + new Vector3(Mathf.Cos(i * Mathf.Tau / n), 0, Mathf.Sin(i * Mathf.Tau / n)) * r);
                st.AddVertex(c + new Vector3(Mathf.Cos((i + 1) * Mathf.Tau / n), 0, Mathf.Sin((i + 1) * Mathf.Tau / n)) * r);
            }
        }
        return st.Commit();
    }

    /// <summary>Flaches ovales Band am Boden.</summary>
    private static ArrayMesh OvalBand(float a, float b, float width)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int n = 36;
        Vector3 P(int i, float grow) => new((a + grow) * Mathf.Cos(i * Mathf.Tau / n), 0, (b + grow) * Mathf.Sin(i * Mathf.Tau / n));
        for (int i = 0; i < n; i++)
        {
            st.AddVertex(P(i, 0)); st.AddVertex(P(i, width)); st.AddVertex(P(i + 1, width));
            st.AddVertex(P(i, 0)); st.AddVertex(P(i + 1, width)); st.AddVertex(P(i + 1, 0));
        }
        return st.Commit();
    }

    /// <summary>Jedes Bild: neue Plätze leuchten auf, beim Tragen treten die Schilder zurück.</summary>
    private void UpdateSpotMarks()
    {
        foreach (var m in _marks)
        {
            float t = Mathf.Clamp((float)(Now - m.Since) / Erkennen.Flash, 0f, 1f);
            float pop = 1f + 0.35f * Mathf.Sin(Mathf.Min(1f, t * 2f) * Mathf.Pi);
            m.Label.Scale = Vector3.One * pop;
            m.Ring.AlbedoColor = m.Ring.AlbedoColor with { A = Mathf.Lerp(1f, 0.55f, t) };
            m.Label.Visible = _held == null && _span == null;
        }
        // Schilder, die sich im Bild überdecken, rücken übereinander
        var taken = new List<Vector2>();
        foreach (var m in _marks.OrderByDescending(m => _cam.UnprojectPosition(LabelAt(m)).Y))
        {
            var at = _cam.UnprojectPosition(LabelAt(m));
            float y = at.Y;
            foreach (var other in taken)
                if (Mathf.Abs(other.X - at.X) < 190f && y > other.Y - 34f) y = other.Y - 34f;
            taken.Add(at with { Y = y });
            m.Label.Position = new Vector3(0, m.Up + (at.Y - y) * UnitsPerPixel(LabelAt(m)) * Meters / Mathf.Max(0.2f, _cam.GlobalBasis.Y.Y), 0);
        }
    }

    private Vector3 LabelAt(SpotMark m) => _bpWorld + new Vector3(m.Shape.Center.X, m.Up, m.Shape.Center.Z) / Meters;

    /// <summary>Erkanntes und Fast-Erkanntes für die Tafel.</summary>
    private string SpotText() =>
        string.Concat(_spots.Select(s => $"\n[color=#{(s.Problem == null ? "8ef09a" : "ff9a70")}]{(s.Problem == null ? "✓" : "!")} {Plaetze.Describe(s)}[/color]"))
        + string.Concat(_spotHints.Select(h => h.Text).Distinct().Select(h => $"\n[color=#ffe08a]{h}[/color]"))
        + (_finishAt >= 0 ? "\nGleich fertig, es bewegt sich noch etwas …" : "");
}
