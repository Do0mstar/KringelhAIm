using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Reihe weiterziehen (Adrian, 23.12.2026: „wenn man halt eine Wand bauen möchte und dann viele Stöcker dran packt, dann
/// ist das auf Dauer ein bisschen frickelig … dass man das mehr oder weniger automatisch machen kann“): Zwei gleiche Teile
/// von Hand setzen, dann eines mit Umschalt packen und ziehen. Das Teil bleibt stehen, halb durchsichtige Vorschau-Teile
/// erscheinen im selben Abstand und in derselben Haltung; Loslassen setzt sie, Rechtsklick oder Esc bricht ab. Gesetzt wird
/// wie von Hand: gleich tief eingegraben, an denselben Balken gebunden, lose Teile fallen knapp von oben an ihren Platz.
/// Umschalt+Rechtsklick auf ein Teil der zuletzt gesetzten Reihe nimmt die ganze Reihe zurück.
/// </summary>
public partial class Observer
{
    /// <summary>Alle Stellgrößen der Reihe an einer Stelle.</summary>
    private static class Reihe
    {
        /// <summary>Musterteil: gleiche Teilart in höchstens diesem Abstand (m, zwischen den Bezugspunkten).</summary>
        public static float PatternReach = 1.0f;
        /// <summary>… mit höchstens so viel Unterschied in der Richtung (Grad).</summary>
        public static float PatternAngle = 15f;
        /// <summary>Höchstens so viele neue Teile je Zug.</summary>
        public static int MaxCount = 20;
        /// <summary>Neue Äste und Stöcke weichen höchstens so viel (Anteil) von der Länge des Musters ab.</summary>
        public static float LengthSpread = 0.08f;
        /// <summary>So viele Versuche, einen passend langen zu finden.</summary>
        public static int LengthTries = 12;
        /// <summary>Abstand (s) zwischen zwei gesetzten Teilen.</summary>
        public static double Every = 0.08;
        /// <summary>Lose Teile starten so knapp wie möglich über ihrer Lage: diese Höhen (m) werden der Reihe nach probiert.</summary>
        public static float[] Lifts = { 0.004f, 0.01f, 0.02f, 0.03f, 0.05f };
        /// <summary>Vorschau: so hoch (m) über der Lage.</summary>
        public static float Lift = 0.01f;
        /// <summary>Lose Teile sind so lange (s) stark gedämpft (1/s), bis sie liegen.</summary>
        public static float SettleTime = 1.5f, SettleDamp = 10f;
        /// <summary>Ohne Muster: so viel Luft (m) zwischen zwei Teilen.</summary>
        public static float Gap = 0.02f;
        /// <summary>Bindet ein neues Teil an den Balken des Musters, wenn er so nah (m) liegt.</summary>
        public static float BindReach = 0.12f;
        /// <summary>So viele Wüchse probieren, bis einer an den Platz passt.</summary>
        public static int FitTries = 6;
    }

    /// <summary>Was vom Musterteil beim Ziehen festgehalten wird (es könnte sich bewegen, während gesetzt wird).</summary>
    private sealed record RowPattern(Piece Source, string Kind, float Length, bool Stuck, int Sign, float Depth, Vector3 Up,
        Vector3 Hole, Transform3D Body, Vector3 Tip, List<Piece> Partners, List<Piece> Supports)
    {
        /// <summary>Was die Reihe berühren darf: Bindepartner und worauf das Muster liegt oder lehnt.</summary>
        public IEnumerable<Piece> Touching => Partners.Concat(Supports);
    }

    private sealed class RowDrag
    {
        public RowPattern Pattern = null!;
        public Vector3 Step;           // Versatz je Teil (Welt), bei Muster fest
        public bool Free;              // ohne Muster: Richtung folgt dem Zug, Schritt = Teilbreite
        public Vector3 Drag;           // bisheriger Zug (Welt, waagrecht)
        public Vector2 MouseLast;
        public readonly List<(Vector3 Offset, bool Ok)> Slots = new();
        public readonly List<Node3D> Ghosts = new();
        public Label3D Count = null!;
    }

    private RowDrag? _row;
    private readonly Queue<(RowPattern Pattern, Vector3 Offset, int Seed)> _rowQueue = new();
    private double _rowNextAt;
    private int _rowSeed;
    private int _rowSkipped;        // beim Setzen ausgelassen, weil der Platz inzwischen besetzt war (Messung)
    private readonly List<Piece> _lastRow = new();
    private StandardMaterial3D? _ghostOk, _ghostBad;

    /// <summary>Bezugspunkt eines Teils: das Loch, wenn es steckt, sonst der Schwerpunkt.</summary>
    private static Vector3 RowRef(Piece p) => p.Stuck ? p.Hole : At(p, p.Com);

    /// <summary>Nächstes passendes Nachbarteil (gleiche Art, ähnliche Haltung, nah), oder null.</summary>
    private Piece? PatternOf(Piece p)
    {
        if (p.Kind == "") return null;
        var rp = RowRef(p);
        float cos = Mathf.Cos(Mathf.DegToRad(Reihe.PatternAngle));
        Piece? best = null;
        float bd = float.MaxValue;
        foreach (var o in _pieces)
        {
            if (o == p || o == _held || o.Kind != p.Kind || o.Stuck != p.Stuck) continue;
            float d = RowRef(o).DistanceTo(rp);
            if (d > Reihe.PatternReach || d < 0.05f || d >= bd) continue;
            if (p.IsStick && Mathf.Abs(o.Body.GlobalBasis.X.Normalized().Dot(p.Body.GlobalBasis.X.Normalized())) < cos) continue;
            best = o;
            bd = d;
        }
        return best;
    }

    /// <summary>Gibt es zwei passende Teile nebeneinander? Dann zeigt die Tafel, wie man eine Reihe zieht.</summary>
    private string RowHint() =>
        _held == null && _row == null && _pieces.Any(p => PatternOf(p) != null)
            ? "\nUmschalt + ziehen: Reihe fortsetzen" : "";

    private List<Piece> PartnersOf(Piece p) =>
        _lashings.Where(l => l.A == p || l.B == p).Select(l => l.A == p ? l.B : l.A).Distinct().ToList();

    /// <summary>Teile, die das Muster berührt (worauf es liegt oder lehnt).</summary>
    private List<Piece> SupportsOf(Piece p)
    {
        var own = BodiesOf(p).Select(b => b.GetRid()).ToHashSet();
        var space = _cam.GetWorld3D().DirectSpaceState;
        var found = new HashSet<Piece>();
        foreach (var b in BodiesOf(p))
            foreach (var cs in b.GetChildren().OfType<CollisionShape3D>())
            {
                var q = new PhysicsShapeQueryParameters3D { Shape = cs.Shape, CollisionMask = PieceLayer, Margin = 0.01f, Transform = b.GlobalTransform * cs.Transform };
                foreach (var hit in space.IntersectShape(q, 8))
                {
                    var rid = (Rid)hit["rid"];
                    if (own.Contains(rid)) continue;
                    var o = _pieces.FirstOrDefault(x => BodiesOf(x).Any(y => y.GetRid() == rid));
                    if (o != null) found.Add(o);
                }
            }
        return found.ToList();
    }

    private RowPattern Snapshot(Piece p)
    {
        int sign = p.Stuck ? p.BuriedSign : -1;
        var body = p.Stuck ? EndBody(p, sign).GlobalTransform : p.Body.GlobalTransform;
        var tip = p.Stuck ? p.Hole - p.Axis0 * p.Depth : Vector3.Zero;
        return new RowPattern(p, p.Kind, p.Length, p.Stuck, sign, p.Depth, p.Axis0, p.Hole, body, tip, PartnersOf(p), SupportsOf(p));
    }

    /// <summary>Umschalt + Klick auf ein Teil: Reihe beginnt (das Teil selbst bleibt, wo es ist).</summary>
    private void StartRow(Piece p, Vector2 mouse)
    {
        CancelRow();
        var r = new RowDrag { Pattern = Snapshot(p), MouseLast = mouse };
        if (PatternOf(p) is { } n)
        {
            r.Step = RowRef(p) - RowRef(n);
            if (p.Stuck) r.Step = Flat(r.Step);
        }
        else r.Free = true;
        r.Count = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FontSize = 64, OutlineSize = 18, PixelSize = 0.0035f,
            Modulate = new Color(1f, 0.95f, 0.75f), OutlineModulate = new Color(0.12f, 0.08f, 0.04f), Visible = false,
        };
        _bpView!.AddChild(r.Count);
        _row = r;
        _bpShown = "";
    }

    private void CancelRow()
    {
        if (_row is not { } r) return;
        foreach (var g in r.Ghosts) g.QueueFree();
        r.Count.QueueFree();
        _row = null;
        _bpShown = "";
    }

    /// <summary>Breite des Teils (m) in einer waagrechten Richtung, für „dicht an dicht“.</summary>
    private static float WidthAlong(Piece p, Vector3 dir)
    {
        var t = p.Body.GlobalTransform;
        var proj = p.Points.Select(pt => (t.Basis * pt).Dot(dir)).ToList();
        return proj.Max() - proj.Min();
    }

    /// <summary>Jedes Bild beim Ziehen: Zug aus dem Mausweg, Plätze prüfen, Vorschau zeigen.</summary>
    private void UpdateRow()
    {
        if (_row is not { } r) return;
        var p = r.Pattern.Source;
        if (!_pieces.Contains(p)) { CancelRow(); return; }
        var mouse = _scriptMouse ?? GetViewport().GetMousePosition();
        if (!CameraRig.Turning) r.Drag += Flat(MouseWay(mouse - r.MouseLast));
        r.MouseLast = mouse;
        // Schritt und Anzahl
        Vector3 step = r.Step;
        if (r.Free)
        {
            var dir = r.Drag.Length() > 1e-3f ? r.Drag.Normalized() : Vector3.Right;
            step = dir * (WidthAlong(p, dir) + Reihe.Gap);
        }
        var flat = Flat(step);
        int k = flat.LengthSquared() < 1e-6f ? 0 : Mathf.RoundToInt(r.Drag.Dot(flat) / flat.LengthSquared());
        k = Mathf.Clamp(k, -Reihe.MaxCount, Reihe.MaxCount);
        r.Slots.Clear();
        for (int i = 1; i <= Mathf.Abs(k); i++)
        {
            // zum Muster hin: über das Musterteil hinweg weiter, sein Platz ist ja besetzt
            var off = k > 0 || r.Free ? step * (i * Math.Sign(k)) : -step * (i + 1);
            r.Slots.Add((off, SlotOk(r.Pattern, off)));
        }
        // Vorschau: so viele Geisterteile wie Plätze
        while (r.Ghosts.Count < r.Slots.Count) r.Ghosts.Add(MakeGhost(p));
        while (r.Ghosts.Count > r.Slots.Count) { r.Ghosts[^1].QueueFree(); r.Ghosts.RemoveAt(r.Ghosts.Count - 1); }
        for (int i = 0; i < r.Slots.Count; i++)
        {
            var (off, ok) = r.Slots[i];
            var g = r.Ghosts[i];
            g.Transform = p.View.Transform with { Origin = p.View.Transform.Origin + off + (r.Pattern.Stuck ? Vector3.Zero : Vector3.Up * Reihe.Lift) };
            SetGhost(g, ok ? _ghostOk! : _ghostBad!);
        }
        int good = r.Slots.Count(s => s.Ok);
        r.Count.Visible = r.Slots.Count > 0;
        if (r.Slots.Count > 0)
        {
            r.Count.Text = good == r.Slots.Count ? $"{good}" : $"{good} (+{r.Slots.Count - good} besetzt)";
            r.Count.Position = RowRef(p) - PhysOrigin + r.Slots[^1].Offset + new Vector3(0, 0.5f, 0);
        }
    }

    private Node3D MakeGhost(Piece p)
    {
        _ghostOk ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.93f, 0.75f, 0.4f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _ghostBad ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.25f, 0.2f, 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        var g = (Node3D)p.View.Duplicate();
        foreach (var mi in g.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            if (mi.MaterialOverride == p.Line) { mi.Visible = false; continue; } // ohne Umriss
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        _bpView!.AddChild(g);
        return g;
    }

    private static void SetGhost(Node3D g, StandardMaterial3D m)
    {
        foreach (var mi in g.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            if (mi.Visible && mi.MaterialOverride != m) mi.MaterialOverride = m;
    }

    /// <summary>Ist der Platz frei und auf der Baufläche?</summary>
    private bool SlotOk(RowPattern pat, Vector3 off)
    {
        var p = pat.Source;
        // auf der Fläche: das Loch, sonst jeder Punkt des Teils
        if (pat.Stuck) { if (!OnArea(pat.Hole + off - PhysOrigin)) return false; }
        else
        {
            var t = p.Body.GlobalTransform;
            if (p.Points.Any(pt => !OnArea(Flat(t * pt + off - PhysOrigin), 0.05f))) return false;
        }
        // frei: die Formen des Musters dort, gegen alle anderen Teile außer dem Muster und seinen Bindepartnern
        var exclude = new Godot.Collections.Array<Rid>(BodiesOf(p).Concat(pat.Touching.Where(_pieces.Contains).SelectMany(BodiesOf)).Select(b => b.GetRid()));
        var lift = pat.Stuck ? Vector3.Zero : Vector3.Up * Reihe.Lift;
        var space = _cam.GetWorld3D().DirectSpaceState;
        foreach (var b in BodiesOf(p))
            foreach (var cs in b.GetChildren().OfType<CollisionShape3D>())
            {
                var q = new PhysicsShapeQueryParameters3D
                {
                    Shape = cs.Shape, CollisionMask = PieceLayer, Exclude = exclude,
                    Transform = new Transform3D(b.GlobalBasis, b.GlobalPosition + off + lift) * cs.Transform,
                };
                if (space.IntersectShape(q, 1).Count > 0) return false;
            }
        return true;
    }

    /// <summary>Loslassen: alle freien Plätze nacheinander setzen.</summary>
    private void CommitRow()
    {
        if (_row is not { } r) return;
        var slots = r.Slots.Where(s => s.Ok).ToList();
        var pat = r.Pattern;
        CancelRow();
        if (slots.Count == 0) return;
        _lastRow.Clear();
        foreach (var (off, _) in slots) _rowQueue.Enqueue((pat, off, _rowSeed++));
        _rowNextAt = Now;
    }

    /// <summary>Je Physikschritt: das nächste Teil der Reihe setzen, wenn es Zeit ist.</summary>
    private void ProcessRowQueue()
    {
        if (_rowQueue.Count == 0 || Now < _rowNextAt) return;
        var (pat, off, seed) = _rowQueue.Dequeue();
        _rowNextAt = Now + Reihe.Every;
        if (_pieces.Count >= Kasten.MaxPieces) { _rowQueue.Clear(); return; }
        if (PlaceLike(pat, off, seed) is { } p) _lastRow.Add(p);
        else _rowSkipped++; // kein Wuchs passt mehr hinein (inzwischen besetzt)
    }

    /// <summary>Ein neues Teil der Art des Musters, etwas anders gewachsen, in der Länge nah am Muster.</summary>
    private Piece? MakeSimilar(string kind, float length, int seed)
    {
        var art = TeilArten.FirstOrDefault(a => a.Id == kind);
        if (art == null) return null;
        Piece? best = null;
        float bestDiff = float.MaxValue;
        for (int t = 0; t < Reihe.LengthTries; t++)
        {
            var p = art.Make(this, new Random(48271 * (seed + 1) + 7919 * t));
            p.Kind = kind;
            float diff = length > 0 ? Mathf.Abs(p.Length - length) / length : 0f;
            if (diff < bestDiff)
            {
                if (best != null) FreeUnplaced(best);
                best = p;
                bestDiff = diff;
            }
            else FreeUnplaced(p);
            if (!p.IsStick || bestDiff <= Reihe.LengthSpread) break;
        }
        return best;
    }

    private static void FreeUnplaced(Piece p)
    {
        foreach (var b in BodiesOf(p)) b.Free();
        p.View.Free();
    }

    /// <summary>Setzt ein Teil wie das Muster, um <paramref name="off"/> versetzt: eingegraben, gebunden oder knapp darüber.</summary>
    private Piece? PlaceLike(RowPattern pat, Vector3 off, int seed)
    {
        // jeder wächst anders: passt einer mit seinen Abgängen nicht hinein, den nächsten Wuchs probieren
        Piece? p = null;
        Transform3D tf = default;
        for (int t = 0; t < Reihe.FitTries && p == null; t++)
        {
            if (MakeSimilar(pat.Kind, pat.Length, seed + 100000 * t) is not { } c) return null;
            var touching = pat.Touching.Where(_pieces.Contains).ToList();
            var at = TargetOf(pat, c, off);
            // lose: so nah an der Lage wie möglich, ohne etwas zu berühren
            foreach (float lift in pat.Stuck ? new[] { 0f } : Reihe.Lifts)
            {
                tf = at with { Origin = at.Origin + Vector3.Up * lift };
                if (Fits(c, tf, touching)) { p = c; break; }
            }
            if (p == null) FreeUnplaced(c);
        }
        if (p == null) return null;
        p.Body.Transform = new Transform3D(tf.Basis, tf.Origin - PhysOrigin);
        p.Prev = p.Curr = tf;
        _bp!.AddChild(p.Body);
        PlaceChain(p, p.Body.Transform, _bp);
        _bpView!.AddChild(p.View);
        _allStillSince = -1; // das neue Teil ist noch nicht zur Ruhe gekommen: nicht gleich mit einschlafen
        _pieces.Add(p);
        if (!pat.Stuck) SettleGently(p);
        if (pat.Stuck)
        {
            p.Stuck = true;
            p.BuriedSign = pat.Sign;
            p.Axis0 = pat.Up;
            p.Hole = pat.Hole + off;
            p.Depth = pat.Depth;
            EndBody(p, pat.Sign).CollisionMask = PieceLayer; // das Glied im Boden stößt nicht an den Boden
            UpdateHole(p);
            Crumbs(p.Hole);
        }
        foreach (var other in pat.Partners)
            if (_pieces.Contains(other) && other.IsStick && p.IsStick && ClosestBind(p, other) is { } b && b.Gap <= Reihe.BindReach)
                Bind(p, other, b.Pa, b.Pb, b.AxA, b.AxB);
        _bpShown = "";
        return p;
    }

    /// <summary>Kurz stark gedämpft, ohne Anfangstempo: Das neue Teil legt sich hin, statt zu rutschen.</summary>
    private void SettleGently(Piece p)
    {
        var bodies = BodiesOf(p).ToList();
        var was = bodies.Select(b => (b.LinearDamp, b.AngularDamp)).ToList();
        foreach (var b in bodies) { b.LinearVelocity = b.AngularVelocity = Vector3.Zero; b.LinearDamp = b.AngularDamp = Reihe.SettleDamp; }
        GetTree().CreateTimer(Reihe.SettleTime, false, true).Timeout += () =>
        {
            for (int i = 0; i < bodies.Count; i++)
                if (GodotObject.IsInstanceValid(bodies[i])) (bodies[i].LinearDamp, bodies[i].AngularDamp) = was[i];
        };
    }

    private static Transform3D TargetOf(RowPattern pat, Piece p, Vector3 off)
    {
        if (!pat.Stuck) return pat.Body.Orthonormalized() with { Origin = pat.Body.Origin + off };
        // das Ende im Boden liegt gleich tief und gleich geneigt wie beim Muster
        var basis = pat.Body.Basis.Orthonormalized();
        return new Transform3D(basis, pat.Tip + off - basis * new Vector3(pat.Sign * p.Length / 2f, 0, 0));
    }

    /// <summary>Passt das (noch nicht gesetzte) Teil dort hin, ohne andere Teile zu berühren (außer den Bindepartnern)?</summary>
    private bool Fits(Piece p, Transform3D tf, List<Piece> partners)
    {
        var exclude = new Godot.Collections.Array<Rid>(partners.SelectMany(BodiesOf).Select(b => b.GetRid()));
        var space = _cam.GetWorld3D().DirectSpaceState;
        foreach (var b in BodiesOf(p))
            foreach (var cs in b.GetChildren().OfType<CollisionShape3D>())
            {
                var q = new PhysicsShapeQueryParameters3D { Shape = cs.Shape, CollisionMask = PieceLayer, Exclude = exclude, Transform = tf * cs.Transform };
                if (space.IntersectShape(q, 1).Count > 0) return false;
            }
        return true;
    }

    /// <summary>Nächste Stelle zwischen zwei Stöcken (über alle Stücke): Punkte, Richtungen, Luft dazwischen.</summary>
    private static (Vector3 Pa, Vector3 Pb, Vector3 AxA, Vector3 AxB, float Gap)? ClosestBind(Piece a, Piece b)
    {
        (Vector3, Vector3, Vector3, Vector3, float)? best = null;
        float bg = float.MaxValue;
        for (int ia = 0; ia < a.Segs.Count; ia++)
        for (int ib = 0; ib < b.Segs.Count; ib++)
        {
            var (a0, a1, ra) = a.Segs[ia];
            var (b0, b1, rb) = b.Segs[ib];
            var ta = SegTf(a, ia);
            var tb = SegTf(b, ib);
            var (pa, pb) = ClosestOnSegments(ta * a0, ta * a1, tb * b0, tb * b1);
            float gap = pa.DistanceTo(pb) - ra - rb;
            if (gap >= bg) continue;
            bg = gap;
            best = (pa, pb, ta.Basis * (a1 - a0).Normalized(), tb.Basis * (b1 - b0).Normalized(), gap);
        }
        return best;
    }

    /// <summary>Umschalt+Rechtsklick auf ein Teil der zuletzt gesetzten Reihe: die ganze Reihe weg.</summary>
    private bool UndoRow(Piece p)
    {
        if (!_lastRow.Contains(p)) return false;
        _rowQueue.Clear();
        foreach (var x in _lastRow.ToList()) if (_pieces.Contains(x)) RemovePiece(x);
        _lastRow.Clear();
        return true;
    }
}
