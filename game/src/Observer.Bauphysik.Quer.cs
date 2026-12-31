using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Querverbindung mit Stock und Ast (Adrian, 24.12.2026: „die höhe stimmt nicht und es fühlt sich super klunky an“): Kommt
/// der Zeiger mit dem Teil in der Hand an ein stehendes oder festes Holz, rastet dort sein Anfang ein, auf der Höhe unter dem
/// Zeiger statt auf der Höhe der Hand. Loslassen setzt den Anfang fest; danach ist das Teil nur noch eine durchscheinende
/// Vorschau vom Anfang zum Zeiger. Am zweiten Holz oder am Boden setzt ein Klick das Teil genau so hin, wie die Vorschau
/// liegt, und bindet beide Enden (am Boden: gräbt ein). Solange die Vorschau offen ist, steht der ganze Physikraum still.
/// Umschalt halten: freie Hand wie vorher. Die Rechnung steht in <see cref="SpanMath"/>.
/// </summary>
public partial class Observer
{
    /// <summary>Alle Stellgrößen der Querverbindung an einer Stelle.</summary>
    private static class Quer
    {
        /// <summary>So nah (Bildpunkte neben dem Holz) rastet der Punkt ein, und so weit muss der Zeiger weg, damit er wieder löst.</summary>
        public static float Snap = 34f, Leave = 50f;
        /// <summary>Ab hier (Bildpunkte) zeigt ein kleiner Punkt schon, wo er einrasten würde.</summary>
        public static float Near = 90f;
        /// <summary>Um so viele Bildpunkte zieht eine offene Astgabel den Punkt eher an als der Schaft darunter.</summary>
        public static float ForkPull = 16f;
        /// <summary>So weit (Bildpunkte) muss der Zeiger seit dem Greifen gewandert sein, bevor etwas einrastet.</summary>
        public static float MinWay = 14f;
        /// <summary>Höchstens so verschieden hoch (m): Das Ende rastet genau waagrecht ein.</summary>
        public static float Level = 0.10f;
        /// <summary>So viel Holz (m) steht an jeder Seite mindestens über, sonst ist das Teil zu kurz.</summary>
        public static float Overhang = 0.05f;
        /// <summary>Boden weiter weg als so viele Längen des Teils: Der Zeiger meint ihn nicht (er ist gerade zwischen zwei Hölzern).</summary>
        public static float GroundFar = 1.4f;
        /// <summary>Aufleuchten beim Einrasten (s).</summary>
        public static float Flash = 0.25f;
        /// <summary>So groß ist der Punkt (m Halbmesser).</summary>
        public static float Dot = 0.05f;
        /// <summary>Härte (1/s) der beiden Bindungen. Härter (120) sackt es ohne Nachspannen kaum ab, aber drei verbundene Teile schaukeln sich auf.</summary>
        public static float Hold = 40f;
        /// <summary>So schnell (1/s) spannt sich die Schnur kurz nach dem Setzen nach, höchstens um so viel (m).</summary>
        public static float Tighten = 25f, MaxTighten = 0.03f;
        /// <summary>Gibt sie später unter neuer Last mehr als so viel (m) nach, spannt sie sich so schnell (1/s) nach.</summary>
        public static float Give = 0.015f, TightenLater = 5f;
        /// <summary>Bewegen sich die beiden Hölzer an der Stelle schneller (m/s) als so gegeneinander, spannt sie nur noch gegen das Gewicht nach.</summary>
        public static float StillPull = 0.1f;
        /// <summary>Kippt das Holz um mehr als so viel (rad), dreht sich die feste Bindung mit.</summary>
        public static float FirmTurn = 0.15f;
        /// <summary>Hat sich in so vielen Sekunden an einem gebundenen Gerüst nichts weiter als so viel (m) und so viel (rad)
        /// bewegt, ruht es bis zur nächsten Berührung.</summary>
        public static float RestTime = 0.35f, RestMove = 0.002f, RestTurn = 0.02f;
        /// <summary>Schneller (m/s) als so kippt ein Teil noch; ein Gerüst, das nur schwingt, bleibt unter 0,12.</summary>
        public static float StillMoving = 0.15f;
        /// <summary>So stark (1/s) wird das Gerüst kurz nach dem Setzen beruhigt.</summary>
        public static float Calm = 30f;
        /// <summary>Nur jeden so vielten Physikschritt wird geprüft, an welchen Hölzern das gehaltene Teil vorbeigeht.</summary>
        public static int PassEvery = 6;
        /// <summary>Liegt ein losgelassenes Holz höchstens so weit (m) von einer Kerbe weg in der Gabel, wird es höchstens so weit in sie hineingehoben.</summary>
        public static float IntoFork = 0.3f;
        /// <summary>Ist der alte Platz besetzt, kommt das Teil höchstens so weit (m) darüber zu liegen, in solchen Schritten gesucht.</summary>
        public static float HomeLift = 3f, HomeStep = 0.05f;
    }

    /// <summary>Stelle an einem Holz oder am Boden, an der ein Ende sitzt.</summary>
    private sealed record SpanJoint(Piece? Wood, int Seg, Vector3 At, Vector3 Axis, float R, bool Notch);

    /// <summary>Gerechnete Lage: fertig zum Setzen, wenn <see cref="Why"/> null ist.</summary>
    private sealed class SpanPlan
    {
        public Transform3D Pose;            // Lage des Teils (alle Glieder)
        public Vector3 Q0, Q1;              // Stellen auf der Achse des Teils an Anfang und Ende (Physikraum)
        public SpanJoint? End;              // null: Zeiger auf nichts
        public bool Level;
        public string? Why = "";            // Grund, warum ein Klick nichts setzt
        public bool Bad;                    // rot zeigen
        public Vector3 Up;                  // Strebe: Richtung nach oben; der Eintrittspunkt steht in Q1
        public float Depth;
        public int Sign;
        public List<Piece> Through = new(); // Hölzer, die das Teil streift: stoßen danach nicht mit ihm
    }

    private sealed class SpanDrag
    {
        public Piece Piece = null!;
        public SpanJoint Start = null!;
        public bool Fixed;                  // Anfang gesetzt (losgelassen)
        public SpanPlan Plan = new();
        public Node3D Ghost = null!;
        public double Since, StartFlash, EndFlash;
        public Piece? EndWood;
    }

    /// <summary>Woher das Teil kam: aus dem Baukasten oder von einem Platz auf dem Feld, dort vielleicht eingegraben.</summary>
    private sealed record PieceHome(bool FromKit, List<Transform3D> Bodies, Buried? Buried = null);

    /// <summary>So steckte ein Holz im Boden.</summary>
    private sealed record Buried(int Sign, Vector3 Axis0, Vector3 Hole, float Depth);

    private static Buried? BuriedOf(Piece p) => p.Stuck ? new Buried(p.BuriedSign, p.Axis0, p.Hole, p.Depth) : null;

    private SpanDrag? _span;
    private PieceHome? _home;               // des gehaltenen Teils
    private Vector2 _grabPointer;           // Zeiger beim Greifen
    private readonly List<(Piece Piece, PieceHome Home)> _spansSet = new();
    private bool _freeHand;                 // Abläufe der freien Hand: nichts rastet ein
    private MeshInstance3D _spanDotA = null!, _spanDotB = null!, _spanNear = null!, _spanLevel = null!;
    private Label3D _spanLabel = null!;

    private void CreateQuerAnzeige()
    {
        static StandardMaterial3D Mat(Color c) => new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = c, NoDepthTest = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        MeshInstance3D Add(Mesh mesh, Color c)
        {
            var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = Mat(c), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            _bpView!.AddChild(mi);
            return mi;
        }
        var dot = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 12, Rings = 6 };
        _spanDotA = Add(dot, new Color(1f, 0.85f, 0.35f, 0.9f));
        _spanDotB = Add(dot, new Color(1f, 0.85f, 0.35f, 0.9f));
        _spanNear = Add(dot, new Color(1f, 0.9f, 0.6f, 0.45f));
        _spanLevel = Add(new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = 1f, RadialSegments = 4, Rings = 1 }, new Color(0.75f, 0.95f, 1f, 0.6f));
        _spanLabel = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FontSize = 56, OutlineSize = 18, PixelSize = 0.0035f,
            Modulate = new Color(1f, 0.92f, 0.7f), OutlineModulate = new Color(0.12f, 0.08f, 0.04f), Visible = false,
        };
        _spanLabel.Offset = new Vector2(0, -110); // unter dem Punkt, damit er die Vorschau nicht verdeckt
        _bpView!.AddChild(_spanLabel);
    }

    /// <summary>Freie Hand wie vorher: Umschalt gehalten.</summary>
    private bool FreeHand => _freeHand || Input.IsKeyPressed(Key.Shift);

    /// <summary>Lässt sich mit dem gehaltenen Teil gerade eine Querverbindung anfangen?</summary>
    private bool CanSpan(Piece p) =>
        p.IsStick && !p.IsLeaves && p.Segs.Count > 0 && !p.Stuck && _dig == null && !FreeHand && !_lashings.Any(l => l.A == p || l.B == p);

    /// <summary>Holz, an dem etwas halten kann: steckt im Boden, ist gebunden oder steht fest.</summary>
    private bool Holds(Piece p) => p.IsStick && p.Segs.Count > 0 && (p.Stuck || p.Body.Freeze || _lashings.Any(l => l.A == p || l.B == p));

    // ---------------- Punkt am Holz ----------------

    /// <summary>Anzahl der Schaftstücke; dahinter kommen Gabelzinken und Abgänge.</summary>
    private static int ShaftSegs(Piece p)
    {
        int n = 1;
        while (n < p.Segs.Count && p.Segs[n].From.IsEqualApprox(p.Segs[n - 1].To) && !(p.IsFork && p.Segs[n].From.IsEqualApprox(p.Crotch))) n++;
        return n;
    }

    /// <summary>Kerbe einer nach oben offenen Gabel: Mitte eines Balkens mit Halbmesser <paramref name="r"/>, der auf beiden Zinken liegt.</summary>
    private static SpanJoint? NotchOf(Piece w, float r)
    {
        if (!w.IsFork) return null;
        int n = ShaftSegs(w);
        if (w.Segs.Count < n + 2) return null;
        var t = SegTf(w, n);
        var (a, b) = (w.Segs[n], w.Segs[n + 1]);
        var da = (t.Basis * (a.To - a.From)).Normalized();
        var db = (t.Basis * (b.To - b.From)).Normalized();
        var open = (da + db).Normalized();
        if (open.Y < Mathf.Cos(Mathf.DegToRad(Gabelzug.MaxForkTilt))) return null;
        float sin = Mathf.Max(0.2f, Mathf.Sin(da.AngleTo(db) / 2f));
        float up = Mathf.Min((r + a.R) / sin, 0.8f * Mathf.Min((a.To - a.From).Length(), (b.To - b.From).Length()));
        return new SpanJoint(w, n, t * w.Crotch + open * up, open, a.R, true);
    }

    /// <summary>Stelle am festen Holz unter dem Zeiger, höchstens <paramref name="reach"/> Bildpunkte daneben.</summary>
    private SpanJoint? WoodAt(Vector2 screen, Piece self, Piece? not, float reach)
    {
        var (o, d) = PhysRay(screen);
        SpanJoint? best = null;
        float bestScore = float.MaxValue;
        void Try(SpanJoint j, Vector3 seen, float r, float bonus)
        {
            float depth = (seen - o).Dot(d);
            if (depth <= 0.1f) return;
            float px = Mathf.Max(0f, ScreenOf(seen - PhysOrigin).DistanceTo(screen) - r / (UnitsPerPixel(WorldOf(seen)) * Meters));
            float score = px - bonus + depth * 0.5f; // gleich nah am Zeiger: das vordere Holz
            if (px > reach || score >= bestScore) return;
            (best, bestScore) = (j, score);
        }
        foreach (var w in _pieces)
        {
            if (w == self || w == not || !Holds(w)) continue;
            int n = ShaftSegs(w);
            var notch = NotchOf(w, self.Radius);
            for (int i = 0; i < Mathf.Min(w.Segs.Count, notch != null || w.IsFork ? n + 2 : n); i++)
            {
                var s = w.Segs[i];
                var t = SegTf(w, i);
                var (a, b) = (t * s.From, t * s.To);
                var at = SpanMath.AlongWood(o, d, a, b);
                if (w.Stuck && at.Y < w.Hole.Y + self.Radius)
                {
                    // was im Boden steckt, zählt nicht: tiefer als knapp über dem Loch geht es nicht
                    if (SpanMath.AtHeight(a, b, w.Hole.Y + self.Radius) is not { } low) continue;
                    at = low;
                }
                if (i >= n && notch != null) Try(notch, at, s.R, 0f); // Zeiger auf einer Zinke meint die Kerbe
                else Try(new SpanJoint(w, i, at, (b - a).Normalized(), s.R, false), at, s.R, 0f);
            }
            if (notch != null) Try(notch, notch.At, notch.R, Quer.ForkPull);
        }
        return best;
    }

    /// <summary>Achse eines Balkens (Richtung <paramref name="dir"/>), der an dieser Stelle anliegt.</summary>
    private Vector3 Rest(SpanJoint j, Vector3 dir, float r)
    {
        var toCam = (PhysOrigin + (_cam.GlobalPosition - _bpWorld) * Meters - j.At).Normalized();
        if (j.Wood == null) return j.At;
        if (!j.Notch) return j.At + SpanMath.Side(dir, j.Axis, toCam) * (r + j.R);
        // liegt der Balken in der Ebene der Gabel, ginge er durch die Zinken: dann daneben an der Kerbe
        var w = j.Wood;
        var t = SegTf(w, j.Seg);
        var (a, b) = (w.Segs[j.Seg], w.Segs[j.Seg + 1]);
        var n = (t.Basis * (a.To - a.From).Cross(b.To - b.From)).Normalized();
        if (Mathf.Abs(n.Dot(dir)) > 0.45f) return j.At;
        return t * w.Crotch + (n.Dot(toCam) < 0f ? -n : n) * (r + w.Radius);
    }

    // ---------------- Lage rechnen ----------------

    /// <summary>Schaftlinie des Teils (lokal), <paramref name="flip"/>: vom anderen Ende her.</summary>
    private static List<Vector3> ShaftLine(Piece p, bool flip)
    {
        var line = new List<Vector3> { p.Segs[0].From };
        line.AddRange(p.Segs.Take(ShaftSegs(p)).Select(s => s.To));
        if (flip) line.Reverse();
        return line;
    }

    private static int SegNear(Piece p, Vector3 local, int count)
    {
        int best = 0;
        float bd = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            float d = ClosestOnSegments(local, local, p.Segs[i].From, p.Segs[i].To).Item2.DistanceTo(local);
            if (d < bd - 1e-5f) (bd, best) = (d, i);
        }
        return best;
    }

    /// <summary>Balken zwischen zwei Hölzern, das Ende rastet waagrecht ein, wenn es fast so hoch ist wie der Anfang.</summary>
    private SpanPlan PlanBeam(Piece p, SpanJoint start, SpanJoint end, bool flip)
    {
        var line = ShaftLine(p, flip);
        int shaft = ShaftSegs(p);
        float r0 = p.Radius, r1 = p.Radius;
        Vector3 q0 = start.At, q1 = end.At;
        bool level = false;
        (float From, float To)? fit = null;
        for (int it = 0; it < 8; it++)
        {
            var dir = (q1 - q0).Normalized();
            q0 = Rest(start, dir, r0);
            q1 = Rest(end, dir, r1);
            float dy = q0.Y - q1.Y;
            if (it == 1) level = Mathf.Abs(dy) <= Quer.Level;
            if (it >= 1 && level && !end.Notch)
            {
                if (Slide(end, end.At.Y + dy) is { } moved) { end = moved; q1 = Rest(end, dir, r1); }
                else level = false;
            }
            fit = SpanMath.Fit(line, q0.DistanceTo(q1), Quer.Overhang);
            if (fit is { } f)
            {
                r0 = p.Segs[SegNear(p, SpanMath.At(line, f.From), shaft)].R;
                r1 = p.Segs[SegNear(p, SpanMath.At(line, f.To), shaft)].R;
            }
        }
        var plan = new SpanPlan { End = end, Level = level && Mathf.Abs(q0.Y - q1.Y) < 0.005f, Q0 = q0, Q1 = q1 };
        if (fit is { } g)
        {
            plan.Pose = SpanMath.Pose(SpanMath.At(line, g.From), SpanMath.At(line, g.To), q0, q1, p.Com);
            plan.Why = null;
        }
        else
        {
            Stretch(p, line, plan, q0, q1);
            plan.Bad = true;
            plan.Why = TooShort(p);
        }
        return plan;
    }

    private static string TooShort(Piece p) => p.IsFork ? "Ast zu kurz: näher heran" : "Stock zu kurz, nimm einen Ast";

    /// <summary>Teil in voller Länge vom Anfang in Richtung <paramref name="to"/>, ohne dass es dort ankommt.</summary>
    private static void Stretch(Piece p, List<Vector3> line, SpanPlan plan, Vector3 from, Vector3 to)
    {
        var p0 = SpanMath.At(line, Quer.Overhang);
        var dir = to - from;
        dir = dir.Length() < 0.01f ? Vector3.Right : dir.Normalized();
        plan.Pose = SpanMath.Pose(p0, line[^1], from, from + dir * p0.DistanceTo(line[^1]), p.Com);
    }

    /// <summary>Dieselbe Stelle am Holz auf einer anderen Höhe, auch über die Stücke des Schafts hinweg.</summary>
    private static SpanJoint? Slide(SpanJoint j, float y)
    {
        var w = j.Wood!;
        SpanJoint? best = null;
        float bd = float.MaxValue;
        for (int i = 0; i < ShaftSegs(w); i++)
        {
            var s = w.Segs[i];
            var t = SegTf(w, i);
            var (a, b) = (t * s.From, t * s.To);
            if (SpanMath.AtHeight(a, b, y) is not { } at || at.DistanceTo(j.At) >= bd) continue;
            bd = at.DistanceTo(j.At);
            best = new SpanJoint(w, i, at, (b - a).Normalized(), s.R, false);
        }
        // fast waagrechtes Holz: ein kleiner Höhenunterschied wäre ein weiter Weg, dann lieber stehen lassen
        return bd > Quer.Level * 3f ? null : best;
    }

    /// <summary>Strebe: vom Anfang zum Boden, das untere Ende eingegraben wie mit dem Rechtsklick.</summary>
    private SpanPlan PlanBrace(Piece p, SpanJoint start, SpanJoint ground)
    {
        // unten steckt das Schaftende ohne Gabel; die Fassung im Boden rechnet mit der Achse des Teils, nicht mit seiner Biegung
        var line = ShaftLine(p, false);
        float depth = Mathf.Min(Gerüst.DigDepth, Gerüst.MaxDepthShare * p.Length);
        var entry = new Vector3(-p.Length / 2f + depth, 0, 0);
        float r = p.Radius, total = SpanMath.Length(line);
        var q1 = ground.At;
        var q0 = start.At;
        float? s = null;
        for (int it = 0; it < 6; it++)
        {
            q0 = Rest(start, (q1 - q0).Normalized(), r);
            s = SpanMath.Reach(line, entry, depth, q0.DistanceTo(q1));
            if (s is { } v) r = p.Segs[SegNear(p, SpanMath.At(line, v), ShaftSegs(p))].R;
        }
        var plan = new SpanPlan { End = ground, Q0 = q0, Q1 = q1, Depth = depth, Sign = -1 };
        if (s is not { } u || u > total - Quer.Overhang)
        {
            Stretch(p, ShaftLine(p, true), plan, q0, q1);
            (plan.Bad, plan.Why) = (true, TooShort(p));
            return plan;
        }
        plan.Pose = SpanMath.Pose(entry, SpanMath.At(line, u), q1, q0, p.Com);
        plan.Up = plan.Pose.Basis.X.Normalized();
        plan.Why = null;
        if (Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(plan.Up.Y, -1f, 1f))) < Gerüst.DigMinSlope) (plan.Bad, plan.Why) = (true, "Zu flach: näher ans Holz");
        return plan;
    }

    /// <summary>Was liegt an der gerechneten Lage im Weg? Hölzer streift das Teil nur, alles andere sperrt.</summary>
    private void CheckRoom(Piece p, SpanPlan plan, SpanJoint start)
    {
        var free = BodiesOf(p).Concat(new[] { start.Wood, plan.End?.Wood }.OfType<Piece>().SelectMany(BodiesOf));
        var exclude = RidsOf(free).ToList();
        var space = _cam.GetWorld3D().DirectSpaceState;
        foreach (var b in BodiesOf(p))
            foreach (var cs in b.GetChildren().OfType<CollisionShape3D>())
            {
                var at = plan.Pose * cs.Transform;
                bool buried = plan.Sign != 0 && b == EndBody(p, plan.Sign);
                if (!buried && space.Touching(cs.Shape, at, FloorLayer, 1).Count > 0) { (plan.Bad, plan.Why) = (true, "Zu tief: stößt an den Boden"); return; }
                foreach (var rid in space.Touching(cs.Shape, at, PieceLayer, 8, exclude: exclude))
                {
                    var o = _pieces.FirstOrDefault(x => BodiesOf(x).Any(y => y.GetRid() == rid));
                    if (o == null || o.IsLeaves || plan.Through.Contains(o)) continue;
                    if (!o.IsStick) { (plan.Bad, plan.Why) = (true, "Da ist etwas im Weg"); return; }
                    plan.Through.Add(o);
                }
            }
    }

    /// <summary>Lage für das Ende unter dem Zeiger; passt sie so herum nicht, wird das Teil umgedreht.</summary>
    private SpanPlan PlanSpan(SpanDrag s, Vector2 mouse)
    {
        var p = s.Piece;
        SpanPlan? first = null;
        var end = FreeHand ? null : WoodAt(mouse, p, s.Start.Wood, s.EndWood != null ? Quer.Leave : Quer.Snap);
        // der Zeiger liegt auf dem ersten Holz: noch kein Ende
        if (end != null && s.EndWood == null && WoodAt(mouse, p, null, Quer.Snap)?.Wood == s.Start.Wood) end = null;
        if (end != null)
        {
            foreach (bool flip in new[] { false, true })
            {
                var plan = PlanBeam(p, s.Start, end, flip);
                if (plan.Why == null) CheckRoom(p, plan, s.Start);
                if (plan.Why == null && plan.Through.Count == 0) return plan;
                if (first == null || first.Why != null && plan.Why == null) first = plan;
            }
            return first!;
        }
        var (o, d) = PhysRay(mouse);
        if (_cam.GetWorld3D().DirectSpaceState.Ray(o, o + d * 400f, FloorLayer) is { } hit && OnArea(hit.Position - PhysOrigin)
            && hit.Position.DistanceTo(s.Start.At) < p.Length * Quer.GroundFar)
        {
            var plan = PlanBrace(p, s.Start, new SpanJoint(null, 0, hit.Position, Vector3.Up, 0f, false));
            if (plan.Why == null) CheckRoom(p, plan, s.Start);
            return plan;
        }
        // Zeiger auf nichts: Das Teil zeigt zum Zeiger, in der Bildebene durch den Anfang
        var to = o + d * ((s.Start.At - o).Dot(_cam.GlobalBasis.Z) / d.Dot(_cam.GlobalBasis.Z));
        var loose = new SpanPlan { Why = "Auf ein zweites Holz oder den Boden zeigen", Q1 = to };
        loose.Q0 = Rest(s.Start, (to - s.Start.At).Normalized(), p.Radius);
        Stretch(p, ShaftLine(p, false), loose, loose.Q0, to);
        return loose;
    }

    // ---------------- Ablauf: einrasten, Anfang, Ende, setzen ----------------

    /// <summary>Jedes Bild: Rastet der Anfang ein, wandert er, folgt das Ende dem Zeiger?</summary>
    private void UpdateSpan()
    {
        SpanJoint? near = null;
        var mouse = Pointer;
        // auf einem Knopf klickt man nicht in den Bau; beim Herausziehen hält das Feld im Baukasten die Maus fest, dann zählt die Tafel
        bool overPanel = _held == null && _scriptMouse == null && GetViewport().GuiGetHoveredControl() != null || _bpPanel.GetGlobalRect().HasPoint(mouse);
        if (_span is { } s && !_pieces.Contains(s.Piece)) { CloseSpan(); return; }
        if (!_rig.Busy)
        {
            if (_span is not { Fixed: true } && _held is { } h)
            {
                bool may = CanSpan(h) && !overPanel && mouse.DistanceTo(_grabPointer) >= Quer.MinWay;
                var at = may ? WoodAt(mouse, h, null, _span != null ? Quer.Leave : Quer.Snap) : null;
                if (at != null)
                {
                    if (_span == null) OpenSpan(h, at);
                    else
                    {
                        if (_span.Start.Wood != at.Wood || _span.Start.Notch != at.Notch) _span.StartFlash = Now;
                        _span.Start = at;
                    }
                    PreviewStart(_span!);
                }
                else if (_span != null) BackToHand();
                else if (may) near = WoodAt(mouse, h, null, Quer.Near);
            }
            else if (_span is { Fixed: true } f && !overPanel)
            {
                var plan = PlanSpan(f, mouse);
                var wood = plan.End?.Wood;
                if (wood != f.EndWood || plan.End?.Notch != f.Plan.End?.Notch || plan.Level && !f.Plan.Level) f.EndFlash = Now;
                (f.Plan, f.EndWood) = (plan, wood);
                if (wood == null) near = FreeHand ? null : WoodAt(mouse, f.Piece, f.Start.Wood, Quer.Near);
            }
        }
        ShowSpan(near);
    }

    /// <summary>Vor dem Loslassen liegt die Vorschau waagrecht am Holz, zum nächsten anderen Holz hin.</summary>
    private void PreviewStart(SpanDrag s)
    {
        var dir = _cam.GlobalBasis.X;
        float bd = float.MaxValue;
        foreach (var w in _pieces)
        {
            if (w == s.Piece || w == s.Start.Wood || !Holds(w)) continue;
            var way = Flat(At(w, w.Com) - s.Start.At);
            if (way.Length() < 0.1f || way.Length() >= bd) continue;
            (bd, dir) = (way.Length(), way);
        }
        dir = Flat(dir).Normalized();
        s.Plan = new SpanPlan { Why = "Loslassen: hier anfangen", Q0 = Rest(s.Start, dir, s.Piece.Radius) };
        s.Plan.Q1 = s.Plan.Q0 + dir;
        Stretch(s.Piece, ShaftLine(s.Piece, false), s.Plan, s.Plan.Q0, s.Plan.Q1);
    }

    private void OpenSpan(Piece p, SpanJoint start)
    {
        CancelRow();
        _span = new SpanDrag { Piece = p, Start = start, Ghost = MakeGhost(p), Since = Now, StartFlash = Now, EndFlash = -1 };
        // die Vorschau zeigt den Ast, wie er gewachsen ist, nicht wie er gerade in der Hand durchhängt
        foreach (var skel in _span.Ghost.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>()) skel.ResetBonePoses();
        p.View.Visible = false;
        _hovered = null;
        _seeThrough.Clear();
        _seeKey = default;
        HoldStill(true);
        _bpShown = "";
    }

    /// <summary>Hält den Physikraum an: Alles bleibt mit seinem Schwung, wo es ist, bis die Vorschau weg ist.</summary>
    private void HoldStill(bool still) => PhysicsServer3D.SpaceSetActive(_cam.GetWorld3D().Space, !still);

    /// <summary>Vorschau weg, der Bau läuft weiter.</summary>
    private void CloseSpan()
    {
        if (_span is not { } s) return;
        s.Ghost.QueueFree();
        if (IsInstanceValid(s.Piece.View)) s.Piece.View.Visible = true;
        // die Pause zählt für keine Bindung als Zeit
        double pause = Now - s.Since;
        foreach (var l in _lashings) { l.PullFrom += pause; l.OverSince = -1; }
        _windFrom += pause; // ebenso wenig für die Windprobe
        // Was gerade noch kippte, hat in der Pause nicht geruht. Für alles, was nur noch schwingt, zählt sie: Bleibt das Gerüst
        // länger wach, geben die Schnüre weiter nach (gemessen 28.12.2026: der Stock sackt unter 600 N 80 statt 5 cm).
        foreach (var p in _restAt.Keys.Where(p => Motion(p).V > Quer.StillMoving).ToList()) _restAt.Remove(p);
        _span = null;
        HoldStill(false);
        _spanDotA.Visible = _spanDotB.Visible = _spanNear.Visible = _spanLevel.Visible = _spanLabel.Visible = false;
        _mouseLast = Pointer;
        _rig.TakePan();
        _bpShown = "";
    }

    /// <summary>Zeiger vom Holz weg, bevor losgelassen wurde: Das Teil hängt wieder an der Hand, unter dem Zeiger.</summary>
    private void BackToHand(Vector3? at = null)
    {
        var p = _span!.Piece;
        CloseSpan();
        var to = at ?? MouseOnHandPlane(Pointer);
        ShiftAll(p, to - (at == null ? _hand : At(p, _grabLocal)));
        _hand = _handLast = to;
        _handVel = Vector3.Zero;
        _still = null;
        Placed(p);
    }

    /// <summary>Nach einem Versetzen: Die Anzeige springt mit, statt vom alten Platz herzugleiten.</summary>
    private static void Placed(Piece p)
    {
        p.Prev = p.Curr = p.Body.GlobalTransform;
        if (p.Chain is { } c) for (int k = 0; k < c.Bodies.Length; k++) c.Prev[k] = c.Curr[k] = c.Bodies[k].GlobalTransform;
    }

    private static void PlaceBodies(Piece p, IReadOnlyList<Transform3D> at)
    {
        int k = 0;
        foreach (var b in BodiesOf(p))
        {
            b.GlobalTransform = at[at.Count == 1 ? 0 : k++];
            b.ForceUpdateTransform(); // siehe ShiftAll
            b.LinearVelocity = b.AngularVelocity = Vector3.Zero;
        }
        Placed(p);
    }

    /// <summary>Linke Taste losgelassen, während der Anfang eingerastet ist: Er bleibt fest.</summary>
    /// <returns>true, wenn das Loslassen dafür verbraucht wurde.</returns>
    private bool FixSpanStart()
    {
        if (_span is not { Fixed: false } s) return false;
        ReleasePiece();
        _forkPullUntil.Remove(s.Piece);
        s.Fixed = true;
        s.StartFlash = Now;
        _bpShown = "";
        return true;
    }

    /// <summary>Klick: das Teil genau in die Lage der Vorschau setzen, beide Enden binden oder unten eingraben.</summary>
    private void SetSpan()
    {
        if (_span is not { Fixed: true } s) return;
        s.Plan = PlanSpan(s, Pointer);
        if (s.Plan.Why != null) { s.EndFlash = Now; return; }
        var (p, plan, start) = (s.Piece, s.Plan, s.Start);
        PlaceBodies(p, new[] { plan.Pose });
        SetSleeping(p, false);
        CloseSpan();
        p.FloorPending = false;
        foreach (var b in BodiesOf(p)) b.CollisionMask = FloorLayer | PieceLayer;
        TieAt(p, start, plan.Q0);
        if (plan.End!.Wood != null) TieAt(p, plan.End, plan.Q1);
        else
        {
            Bury(p, new Buried(plan.Sign, plan.Up, plan.Q1, plan.Depth));
            Crumbs(p.Hole);
        }
        foreach (var o in plan.Through) LetPass(p, o);
        _spanCalmUntil = Now + Reihe.SettleTime;
        _allStillSince = -1;
        _spansSet.RemoveAll(x => x.Piece == p);
        if (_home != null) _spansSet.Add((p, _home));
    }

    /// <summary>Bindet das Teil an seiner Stelle <paramref name="q"/> an das Holz, ohne etwas zu bewegen: Die Schnur sitzt dort, wo sich beide berühren.</summary>
    private void TieAt(Piece p, SpanJoint j, Vector3 q)
    {
        if (!j.Notch) { Tie(p, j.Wood!, j.Seg, q); return; }
        if (!q.IsEqualApprox(j.At)) { Tie(p, j.Wood!, j.Seg - 1, q); return; } // liegt neben der Gabel: an den Schaft
        // in der Kerbe an beide Zinken: an nur einer zöge das Gewicht den Pfosten schief
        var a = Tie(p, j.Wood!, j.Seg, q);
        var b = Tie(p, j.Wood!, j.Seg + 1, q);
        (a.Twin, b.Twin) = (b, a);
    }

    private Lashing Tie(Piece p, Piece w, int sw, Vector3 q)
    {
        int sp = SegNear(p, SegTf(p, 0).AffineInverse() * q, ShaftSegs(p)); // gerade gesetzt: alle Glieder liegen gleich
        Vector3 On(Piece x, int i) => ClosestOnSegments(q, q, SegTf(x, i) * x.Segs[i].From, SegTf(x, i) * x.Segs[i].To).Item2;
        var pa = On(p, sp);
        var pb = On(w, sw);
        Bind(p, w, pa, pb, (SegTf(p, sp).Basis * (p.Segs[sp].To - p.Segs[sp].From)).Normalized(), (SegTf(w, sw).Basis * (w.Segs[sw].To - w.Segs[sw].From)).Normalized());
        var l = _lashings[^1];
        var dir = (pb - pa).Normalized();
        var at = (pa + dir * p.Segs[sp].R + pb - dir * w.Segs[sw].R) / 2f;
        Vector3 Local(Piece x, int i)
        {
            var v = SegTf(x, i).AffineInverse() * at;
            return BodyAt(x, v).GlobalTransform.AffineInverse() * at; // an einem Stoß kann das Nachbarglied zuständig sein
        }
        (l.La, l.Lb, l.Ra, l.Rb, l.Gap0) = (Local(p, sp), Local(w, sw), p.Segs[sp].R, w.Segs[sw].R, Vector3.Zero);
        var (ba, bb) = (BodyAt(p, l.La).GlobalTransform, BodyAt(w, l.Lb).GlobalTransform);
        (l.Na, l.Nb) = (ba.Basis.Inverse() * dir, bb.Basis.Inverse() * dir);
        l.Firm = bb * l.Lb + dir * l.Rb - (ba * l.La - dir * l.Ra);
        l.Span = true;
        l.FirmB = bb.Basis.Inverse() * l.Firm.Value;
        return l;
    }

    /// <summary>Überlastet: Ab jetzt hält die Schnur nur noch wie eine gewöhnliche Bindung und rutscht am Holz entlang.</summary>
    private static void Loosen(Lashing l)
    {
        l.Firm = null;
        l.Tension = l.Load = Vector3.Zero;
    }

    /// <summary>Abbrechen: Das Teil geht zurück in den Baukasten oder an seinen alten Platz.</summary>
    private void CancelSpan()
    {
        if (_span is not { } s) return;
        if (_held == s.Piece) ReleasePiece();
        _forkPullUntil.Remove(s.Piece);
        CloseSpan();
        if (_home is { FromKit: false } home) ReturnHome(s.Piece, home);
        else RemovePiece(s.Piece);
    }

    /// <summary>
    /// Zurück an den alten Platz; was dort eingegraben war, steckt wieder. Liegt dort inzwischen etwas, kommt das Teil
    /// darüber zu liegen, statt den Bau auseinanderzudrücken.
    /// </summary>
    private void ReturnHome(Piece p, PieceHome home)
    {
        float up = 0f;
        while (up < Quer.HomeLift && !HomeFree(p, home, up)) up += Quer.HomeStep;
        PlaceBodies(p, home.Bodies.Select(t => t with { Origin = t.Origin + Vector3.Up * up }).ToList());
        SetSleeping(p, false);
        if (up > 0f || home.Buried is not { } at) return;
        Bury(p, at);
    }

    /// <summary>Das Teil liegt schon richtig: Ab jetzt hält es der Boden.</summary>
    private void Bury(Piece p, Buried at)
    {
        p.FloorPending = false;
        foreach (var b in BodiesOf(p)) b.CollisionMask = FloorLayer | PieceLayer;
        p.Stuck = true;
        (p.BuriedSign, p.Axis0, p.Hole, p.Depth) = (at.Sign, at.Axis0, at.Hole, at.Depth);
        EndBody(p, at.Sign).CollisionMask = PieceLayer;
        UpdateHole(p);
    }

    /// <summary>
    /// Kurzer Rechtsklick, während der Anfang eingerastet, aber noch nicht losgelassen ist: Das Teil hängt wieder an der Hand,
    /// genau an der gezeigten Stelle, und wird dort gebunden oder eingegraben wie sonst auch.
    /// </summary>
    private void SpanStartPressed()
    {
        var (p, to) = (_span!.Piece, _span.Plan.Q0);
        BackToHand(to);
        _handY = to.Y - PhysOrigin.Y;
        SpacePressed(p);
    }

    /// <summary>Strg+Z: die letzte Querverbindung zurücknehmen, wenn nichts anderes daran hängt.</summary>
    private void UndoSpan()
    {
        // gelöst und anders verbaut (zum Beispiel als Pfosten eingegraben): keine Querverbindung mehr
        _spansSet.RemoveAll(x => !_pieces.Contains(x.Piece) || !_lashings.Any(l => l.Span && l.A == x.Piece));
        if (_held != null) return;
        if (_spansSet.Count == 0)
        {
            (_kitNote, _kitNoteUntil) = ("Keine Querverbindung zum Zurücknehmen.", Now + 3);
            return;
        }
        var (p, home) = _spansSet[^1];
        // seine eigenen Bindungen sind die, an denen es als erstes Teil steht; bindet sich etwas an ihm fest, steht es hinten
        if (_lashings.Any(l => l.B == p)) { Note(p, "Daran ist schon etwas gebunden"); return; }
        if (!home.FromKit && !HomeFree(p, home)) { Note(p, "Der alte Platz ist besetzt"); return; }
        _spansSet.RemoveAt(_spansSet.Count - 1);
        if (home.FromKit) { RemovePiece(p); return; }
        UnbindPiece(p);
        Unstick(p, false);
        ReturnHome(p, home);
    }

    private bool HomeFree(Piece p, PieceHome home, float up = 0f)
    {
        var own = RidsOf(BodiesOf(p)).ToList();
        var space = _cam.GetWorld3D().DirectSpaceState;
        int k = 0;
        foreach (var b in BodiesOf(p))
        {
            var at = home.Bodies[k++];
            at.Origin += Vector3.Up * up;
            foreach (var cs in b.GetChildren().OfType<CollisionShape3D>())
                if (space.Touching(cs.Shape, at * cs.Transform, PieceLayer, 1, exclude: own).Count > 0) return false;
        }
        return true;
    }

    // ---------------- Ruhe ----------------

    private double _spanCalmUntil;
    private readonly Dictionary<Piece, (double Since, List<Transform3D> At)> _restAt = new();

    /// <summary>
    /// Ein Gerüst mit Querverbindungen schläft ein, sobald sich seine Teile nicht mehr von der Stelle bewegen, auch während
    /// man schon das nächste Teil hält. Gemessen wird der Weg, nicht das Tempo: Boden, Bindungen und Astgelenke geben und
    /// nehmen in jedem Schritt ein wenig Tempo, das Gerüst steht trotzdem. Wach schwankte es dadurch langsam um einige
    /// Zentimeter. Was wirklich kippt, legt in der Zeit mehr Weg zurück und fällt.
    /// </summary>
    private void SettleSpans(float dt)
    {
        if (_noSleep || !_lashings.Any(l => l.Span)) { _restAt.Clear(); return; }
        var seen = new HashSet<Piece>();
        foreach (var first in _lashings.Where(l => l.Span).Select(l => l.A).ToList())
        {
            if (!seen.Add(first)) continue;
            var group = new List<Piece> { first };
            for (int i = 0; i < group.Count; i++)
                foreach (var l in _lashings)
                {
                    var o = l.A == group[i] ? l.B : l.B == group[i] ? l.A : null;
                    if (o != null && seen.Add(o)) group.Add(o);
                }
            if (group.Contains(_held!) || _dig != null && group.Contains(_dig.Piece) || group.All(Asleep)) continue;
            // frisch gesetzt: Das ganze Gerüst nimmt die neue Last gedämpft auf, statt nachzuschwingen
            if (Now < _spanCalmUntil)
            {
                float calm = Mathf.Exp(-Quer.Calm * dt);
                foreach (var p in group) foreach (var b in BodiesOf(p)) { b.LinearVelocity *= calm; b.AngularVelocity *= calm; }
            }
            if (group.Count(Rested) == group.Count) foreach (var p in group) { SetSleeping(p, true); _restAt.Remove(p); } // geweckt zählt die Zeit von vorn
        }
    }

    /// <summary>Steht das Teil seit <see cref="Quer.RestTime"/> an derselben Stelle?</summary>
    private bool Rested(Piece p)
    {
        var now = BodiesOf(p).Select(b => b.GlobalTransform).ToList();
        if (_restAt.TryGetValue(p, out var r) && r.At.Count == now.Count
            && !now.Where((t, i) => t.Origin.DistanceTo(r.At[i].Origin) > Quer.RestMove || t.Basis.X.AngleTo(r.At[i].Basis.X) > Quer.RestTurn).Any())
            return Now - r.Since >= Quer.RestTime;
        _restAt[p] = (Now, now);
        return false;
    }

    // ---------------- Am Gerüst vorbei ----------------

    private readonly List<(Piece A, Piece B)> _passing = new(); // diese beiden stoßen gerade nicht aneinander
    private int _passStep;

    private void LetPass(Piece a, Piece b)
    {
        if (_passing.Contains((a, b))) return;
        _passing.Add((a, b));
        foreach (var x in BodiesOf(a)) foreach (var y in BodiesOf(b)) { x.AddCollisionExceptionWith(y); y.AddCollisionExceptionWith(x); }
    }

    /// <summary>
    /// Ein Stock in der Hand geht an stehenden Hölzern vorbei, statt sie umzustoßen oder über sie gehoben zu werden: Er soll
    /// dort einrasten. Danach stoßen beide wieder, sobald sie sich nicht mehr durchdringen.
    /// </summary>
    private void UpdatePassing()
    {
        if (_passStep++ % Quer.PassEvery != 0) return;
        var h = _held != null && CanSpan(_held) ? _held : null;
        if (h != null) foreach (var w in _pieces) if (w != h && Holds(w)) LetPass(h, w);
        for (int i = _passing.Count - 1; i >= 0; i--)
        {
            var (a, b) = _passing[i];
            if (a == h && Holds(b)) continue;
            bool bound = _lashings.Any(l => l.A == a && l.B == b || l.A == b && l.B == a);
            if (!bound && Overlap(a, b)) continue;
            _passing.RemoveAt(i);
            if (!bound) Collide(a, b); // gebunden stoßen sie ohnehin nicht (Bind)
        }
    }

    private static void Collide(Piece a, Piece b)
    {
        foreach (var x in BodiesOf(a)) foreach (var y in BodiesOf(b)) { x.RemoveCollisionExceptionWith(y); y.RemoveCollisionExceptionWith(x); }
    }

    /// <summary>
    /// Von Hand in eine Gabel gelegt: Solange das Holz in der Hand war, ging es durch die Zinken hindurch. Beim Loslassen kommt
    /// es knapp darüber und stößt gleich wieder an sie, sonst fiele es durch die Gabel.
    /// </summary>
    private void LayIntoForks(Piece p)
    {
        if (!p.IsStick || p.IsLeaves || p.Segs.Count == 0 || p.Stuck || _lashings.Any(l => l.A == p || l.B == p)) return;
        if (BodiesOf(p).Max(b => b.LinearVelocity.Length()) > Gabelzug.ThrowSpeed) return;
        var line = SegTf(p, 0);
        var axis = (line.Basis * (p.Segs[0].To - p.Segs[0].From)).Normalized();
        if (Mathf.Abs(axis.Y) > Mathf.Sin(Mathf.DegToRad(Gabelzug.MaxSlope))) return;
        bool InFork(Piece w) => NotchOf(w, p.Radius) is { } n && Overlap(p, w) && Enumerable.Range(0, ShaftSegs(p)).Any(i =>
            ClosestOnSegments(n.At, n.At, SegTf(p, i) * p.Segs[i].From, SegTf(p, i) * p.Segs[i].To).Item2.DistanceTo(n.At) < Quer.IntoFork);
        var forks = _passing.Where(x => x.A == p && InFork(x.B)).Select(x => x.B).ToList();
        if (forks.Count == 0) return;
        var rids = RidsOf(forks.SelectMany(BodiesOf)).ToHashSet();
        var space = _cam.GetWorld3D().DirectSpaceState;
        var own = RidsOf(BodiesOf(p)).ToList();
        bool Free(float up) => BodiesOf(p).All(b => b.GetChildren().OfType<CollisionShape3D>().All(cs =>
        {
            var at = b.GlobalTransform * cs.Transform;
            at.Origin += Vector3.Up * up;
            return !space.Touching(cs.Shape, at, PieceLayer, 8, exclude: own).Any(rids.Contains);
        }));
        for (float up = 0f; up <= Quer.IntoFork; up += 0.01f)
        {
            if (!Free(up)) continue;
            ShiftAll(p, Vector3.Up * up);
            _passing.RemoveAll(x => x.A == p && forks.Contains(x.B));
            foreach (var w in forks) Collide(p, w);
            return;
        }
    }

    private bool Overlap(Piece a, Piece b)
    {
        for (int i = 0; i < a.Segs.Count; i++)
        for (int k = 0; k < b.Segs.Count; k++)
        {
            var (ta, tb) = (SegTf(a, i), SegTf(b, k));
            var (p, q) = ClosestOnSegments(ta * a.Segs[i].From, ta * a.Segs[i].To, tb * b.Segs[k].From, tb * b.Segs[k].To);
            if (p.DistanceTo(q) < a.Segs[i].R + b.Segs[k].R + 0.005f) return true;
        }
        return false;
    }

    // ---------------- Eingabe ----------------

    /// <summary>Maus und Tasten der Querverbindung.</summary>
    /// <returns>true, wenn das Ereignis verbraucht ist.</returns>
    private bool HandleSpan(InputEvent e)
    {
        switch (e)
        {
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Z, CtrlPressed: true } when _span == null:
                UndoSpan();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } when _span is { Fixed: false }:
                return FixSpanStart();
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } when _span != null:
                SetSpan();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } when _span is { Fixed: false }:
                SpanStartPressed();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } when _span != null:
            case InputEventKey { Pressed: true, Keycode: Key.Escape } when _span != null:
                CancelSpan();
                return true;
        }
        return false;
    }

    // ---------------- Anzeige ----------------

    private void ShowSpan(SpanJoint? near)
    {
        _spanNear.Visible = near != null;
        if (near != null)
        {
            _spanNear.Position = near.At - PhysOrigin;
            _spanNear.Scale = Vector3.One * Quer.Dot * 0.6f;
        }
        if (_span is not { } s) return;
        var plan = s.Plan;
        s.Ghost.Transform = new Transform3D(plan.Pose.Basis, plan.Pose.Origin - PhysOrigin);
        SetGhost(s.Ghost, plan.Bad ? _ghostBad! : _ghostOk!);
        float Size(double since) => Quer.Dot * (1f + 1.2f * Mathf.Clamp(1f - (float)((Now - since) / Quer.Flash), 0f, 1f));
        _spanDotA.Visible = true;
        _spanDotA.Position = plan.Q0 - PhysOrigin;
        _spanDotA.Scale = Vector3.One * Size(s.StartFlash);
        _spanDotB.Visible = plan.End != null;
        _spanDotB.Position = plan.Q1 - PhysOrigin;
        _spanDotB.Scale = Vector3.One * Size(s.EndFlash);
        _spanLevel.Visible = false;
        if (plan.Level)
        {
            var over = (plan.Q1 - plan.Q0).Normalized() * 0.35f;
            Span(_spanLevel, plan.Q0 - over - PhysOrigin, plan.Q1 + over - PhysOrigin);
        }
        _spanLabel.Visible = true;
        _spanLabel.Text = plan.Why ?? (plan.End?.Wood == null ? "Klick: Strebe eingraben" : plan.Level ? "Klick: setzen (waagrecht)" : "Klick: setzen");
        _spanLabel.Modulate = plan.Bad ? new Color(1f, 0.6f, 0.5f) : new Color(1f, 0.92f, 0.7f);
        // schon vor dem Klick: Hält es, wird es knapp, oder bräche es?
        if (RatePlan(s) is { Why: not null } rated)
        {
            if (rated.Use > FrameMath.Warn) _spanLabel.Text += rated.Use > 1f ? $"\nbricht: {rated.Why}" : "\nhält gerade so";
            if (!plan.Bad) _spanLabel.Modulate = FrameColor(rated.Use).Lightened(0.35f);
        }
        _spanLabel.Position = (s.Fixed ? plan.End != null ? plan.Q1 : plan.Q0 : plan.Q0) - PhysOrigin;
    }

    /// <summary>Hinweis in der Tafel, solange die Vorschau offen ist.</summary>
    private string SpanHint() => _span!.Fixed
        ? "Zweites Holz oder Boden: Klick setzt · Rechtsklick oder Esc: abbrechen · Sicht drehen, zoomen und verschieben geht dabei"
        : "Loslassen setzt den Anfang · Rechtsklick bindet nur hier · weg vom Holz: wieder frei · Umschalt halten: freie Hand";
}
