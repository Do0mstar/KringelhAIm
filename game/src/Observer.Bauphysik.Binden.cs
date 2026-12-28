using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Binden mit Bast (Adrian, 23.12.2026: „befestigen Stöcker an Stöcker mit Flachs, Pflanzenfasern … dass sie das so ein
/// bisschen rumwickeln wie so ein Seil … erstmal so ein bisschen fixiert … dann aber weiterhin noch so ein bisschen
/// verschieben“): Berührt der gehaltene Stock einen anderen (oder fast), bindet ein kurzer Rechtsklick (oder die Leertaste) die beiden dort zusammen.
/// Die Bindung ist eine weiche Feder mit Reibung: Losgelassen hält sie Lage und Winkel bis zu einer Grenzkraft und einem
/// Grenzmoment; darüber rutscht sie (die neue Lage gilt dann). Hält man eines der Teile, ist sie viel weicher: man schiebt
/// es am anderen entlang und ändert den Winkel. Reißt man sehr schnell, reißt der Bast. Die beiden gebundenen Teile stoßen
/// weiter aneinander; die Feder zieht sie 3 mm ineinander, der Kontakt hält dagegen.
/// </summary>
public partial class Observer
{
    /// <summary>Stellgrößen des Bindens.</summary>
    private static class Bast
    {
        /// <summary>Binden geht bis zu diesem Abstand der Oberflächen (m); die Teile werden dann sanft herangezogen.</summary>
        public static float Reach = 0.1f;
        /// <summary>So weit (m) zieht die Schnur die beiden ineinander; der Kontakt hält dagegen.</summary>
        public static float Squeeze = 0f; // gebundene Teile stoßen sich nicht (Kollisionsausnahme)
        /// <summary>Eine zweite Bindung zwischen denselben Teilen braucht so viel Abstand (m) zur ersten.</summary>
        public static float MinApart = 0.2f;
        /// <summary>Eigenfrequenz (1/s) der Feder, die die Bindestelle zusammenhält, und Dämpfungsgrad.</summary>
        public static float Frequency = 40f, Damping = 1.0f;
        /// <summary>Mindestmasse (kg) für die Härte: auch leichte Stöcke halten.</summary>
        public static float MinMass = 3f;
        /// <summary>Reibung (N) gegen Rutschen entlang des Asts, losgelassen und wenn eines der Teile gehalten wird; mehr lässt die Bindung rutschen.</summary>
        public static float Force = 700f, HeldForce = 60f;
        /// <summary>Zieht etwas die beiden quer zum Ast länger als <see cref="RipHold"/> s mit mehr als dieser Kraft (N) auseinander, reißt der Bast.
        /// Liegt unter der größten Handkraft (<see cref="Griff.MaxForce"/>, 1400 N): mit einem anderen Teil kräftig dagegen drücken
        /// reißt ihn, ein Stoß gegen den First (25 Ns) auch. 1500 N und mehr hielt selbst einen Stoß von 120 Ns aus.</summary>
        public static float RipForce = 1100f, RipHold = 0.12f;
        /// <summary>Gehalten gibt die Bindung quer ab dieser Kraft (N) nach; reißt erst, wenn man das Teil so weit (m) wegzieht
        /// (vorher 0,15 m).</summary>
        public static float HeldCross = 40f, HeldRipStretch = 0.45f;
        /// <summary>Haftreibung gegen Verdrehen: größtes Moment (Nm), losgelassen und gehalten.</summary>
        public static float Torque = 80f, HeldTorque = 4f;
        /// <summary>Rutscht die Bindung (losgelassen) in <see cref="BreakWindow"/> s weiter als das (m), reißt der Bast.</summary>
        public static float BreakSlip = 0.5f, BreakWindow = 0.3f;
        /// <summary>Wickel-Animation (s).</summary>
        public static float WrapTime = 0.3f;
        /// <summary>Faserschnur: Farbe, Dicke (m).</summary>
        public static Color Color = new(0.86f, 0.78f, 0.55f);
        public static float Cord = 0.009f;
        /// <summary>Rechtsklick löst eine Bindung, wenn der Mauszeiger so nah (Bildpunkte) an ihr ist.</summary>
        public static float PickPixels = 18f;
    }

    private sealed class Lashing
    {
        public Piece A = null!, B = null!;
        public Vector3 La, Lb;        // Bindestelle auf A und auf B (lokal)
        public float Ra, Rb;          // Halbmesser an der Stelle
        public Vector3 Na, Nb;        // Richtung von A zu B an der Stelle (lokal in A und in B)
        public double OverSince = -1;
        public double PullFrom;      // seit dann wird Gap0 zugezogen
        public bool WasHeld;
        public Vector3? DigAt;        // während ein Teil sich eingräbt: die Stelle bleibt in der Welt, das Teil gleitet durch die Schnur
        public Vector3 Gap0;          // Abstand beim Binden (Welt): wird über die Wickelzeit sanft zugezogen
        public Basis Rel;             // Soll-Drehung von B gegenüber A
        public Vector3 AxisA, AxisB;  // Richtung des Stücks an der Stelle (lokal)
        public double Made;
        public Lashing? Twin;         // in einer Gabel: die Schnur um die andere Zinke, beide gehören zusammen
        /// <summary>
        /// Feste Bindung einer Querverbindung: Abstand der beiden Achsen (Welt, und so, wie er am Holz B sitzt). Gehalten wird
        /// dieser Abstand selbst, nicht die Stellen auf der Rinde: Die drehen sich mit, während die Kraft an den Achsen
        /// angreift, und das schaukelt ein Gerüst bei großer Härte auf. Fasst man das Teil an oder rutscht es, wird daraus
        /// eine gewöhnliche Bindung.
        /// </summary>
        public Vector3? Firm;
        public Vector3 FirmB;
        public Vector3 Tension;       // so weit (m) ist die Schnur vorgespannt
        public Vector3 Load;          // wirkliche Kraft (N) der Schnur im letzten Schritt
        public bool Span;             // gehört zu einer Querverbindung (bleibt wahr, auch wenn sie einmal gerutscht ist)
        public readonly Queue<(double T, float D)> Slips = new();
        public Node3D View = null!;
        public StandardMaterial3D Mat = null!;
    }

    private readonly List<Lashing> _lashings = new();
    private Lashing? _lashHover;
    private MeshInstance3D _spaceMark = null!;
    private Label3D _spaceLabel = null!;

    // ---------------- Rechtsklick oder Leertaste: binden oder eingraben ----------------

    /// <summary>Was Rechtsklick oder Leertaste mit dem gehaltenen Teil tun würden: binden (mit Stelle), eingraben, oder nichts (mit Grund).</summary>
    private (string Action, Vector3 At, Piece? Other, Vector3 PointA, Vector3 PointB, Vector3 AxisA, Vector3 AxisB, string? Why) SpaceAction(Piece h)
    {
        if (!h.IsStick || h.Segs.Count == 0) return ("", default, null, default, default, default, default, h.IsLeaves ? "Blätter werden nicht gebunden" : "Steine werden nicht gebunden");
        // schon gebunden und unten eingrabbar: jetzt eingraben (erst binden, beim zweiten Druck eingraben)
        bool bound = _lashings.Any(l => l.A == h || l.B == h);
        Vector3 lo0 = default, up0 = default;
        float g0 = 0f;
        string? digWhy = h.Stuck ? "steckt" : DigProblem(h, out lo0, out up0, out _, out g0);
        if (bound && digWhy == null) return ("eingraben", lo0 - up0 * ((lo0.Y - g0) / up0.Y), null, default, default, default, default, null);
        if (BindSpot(h) is { } b) return ("binden", (b.Pa + b.Pb) / 2f, b.Other, b.Pa, b.Pb, b.AxA, b.AxB, null);
        string? why = DigProblem(h, out var lower, out var up, out _, out float ground);
        if (why == null) return ("eingraben", lower - up * ((lower.Y - ground) / up.Y), null, default, default, default, default, null);
        return ("", default, null, default, default, default, default, why);
    }

    private void SpacePressed(Piece h)
    {
        if (_dig != null || _span != null) return;
        var a = SpaceAction(h);
        if (a.Action == "binden") Bind(h, a.Other!, a.PointA, a.PointB, a.AxisA, a.AxisB);
        else if (a.Action == "eingraben") DigIn(h);
        else Note(h, a.Why ?? "");
    }

    /// <summary>Nächste Stelle, an der der gehaltene Stock einen anderen berührt (bis <see cref="Bast.Reach"/>), am nächsten zur Hand.</summary>
    private (Piece Other, Vector3 Pa, Vector3 Pb, Vector3 AxA, Vector3 AxB)? BindSpot(Piece h)
    {
        var hand = At(h, _grabLocal);
        (Piece, Vector3, Vector3, Vector3, Vector3)? best = null;
        float bestScore = float.MaxValue;
        foreach (var o in _pieces)
        {
            if (o == h || !o.IsStick || o.Segs.Count == 0) continue;
            if (h.Body.GlobalPosition.DistanceTo(o.Body.GlobalPosition) > (h.Length + o.Length) / 2f + 1f) continue;
            // biegsamer Ast: jedes Stück liegt dort, wo sein Glied liegt
            for (int ia = 0; ia < h.Segs.Count; ia++)
            for (int ib = 0; ib < o.Segs.Count; ib++)
            {
                var (a0, a1, ra) = h.Segs[ia];
                var (b0, b1, rb) = o.Segs[ib];
                var ta = SegTf(h, ia);
                var tb = SegTf(o, ib);
                var (pa, pb) = ClosestOnSegments(ta * a0, ta * a1, tb * b0, tb * b1);
                float gap = pa.DistanceTo(pb) - ra - rb;
                if (gap > Bast.Reach) continue;
                // schon gebunden in der Nähe? Dann nicht noch einmal (der zweite Druck gräbt ein)
                if (_lashings.Any(l => (l.A == h && l.B == o || l.A == o && l.B == h)
                    && At(l.A, l.La).DistanceTo(pa) < Bast.MinApart)) continue;
                float score = pa.DistanceTo(hand) + gap * 3f;
                if (score >= bestScore) continue;
                bestScore = score;
                best = (o, pa, pb, ta.Basis * (a1 - a0).Normalized(), tb.Basis * (b1 - b0).Normalized());
            }
        }
        return best;
    }

    /// <summary>Nächste Punkte zweier Strecken.</summary>
    private static (Vector3, Vector3) ClosestOnSegments(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        var d1 = q1 - p1; var d2 = q2 - p2; var r = p1 - p2;
        float a = d1.Dot(d1), e = d2.Dot(d2), f = d2.Dot(r);
        float s, t;
        if (a < 1e-9f && e < 1e-9f) return (p1, p2);
        if (a < 1e-9f) { s = 0; t = Mathf.Clamp(f / e, 0, 1); }
        else
        {
            float c = d1.Dot(r);
            if (e < 1e-9f) { t = 0; s = Mathf.Clamp(-c / a, 0, 1); }
            else
            {
                float b = d1.Dot(d2), den = a * e - b * b;
                s = den > 1e-9f ? Mathf.Clamp((b * f - c * e) / den, 0, 1) : 0;
                t = (b * s + f) / e;
                if (t < 0) { t = 0; s = Mathf.Clamp(-c / a, 0, 1); }
                else if (t > 1) { t = 1; s = Mathf.Clamp((b - c) / a, 0, 1); }
            }
        }
        return (p1 + d1 * s, p2 + d2 * t);
    }

    private void Bind(Piece a, Piece b, Vector3 pa, Vector3 pb, Vector3 axA, Vector3 axB)
    {
        var ta = BodyNear(a, pa).GlobalTransform;
        var tb = BodyNear(b, pb).GlobalTransform;
        // pa, pb liegen auf den Achsen; gebunden wird Oberfläche an Oberfläche (weiter weg wird sanft herangezogen)
        var d = pb - pa;
        var dir = d.Length() > 1e-4f ? d.Normalized() : axA.Cross(axB).Normalized();
        if (dir.LengthSquared() < 0.5f) dir = Vector3.Up;
        var la = ta.AffineInverse() * (pa + dir * a.Radius);
        var lb = tb.AffineInverse() * (pb - dir * b.Radius);
        var gap0 = (tb * lb) - (ta * la);
        var l = new Lashing
        {
            A = a, B = b, La = la, Lb = lb, Rel = ta.Basis.Orthonormalized().Inverse() * tb.Basis.Orthonormalized(),
            Ra = a.Radius, Rb = b.Radius, Na = ta.Basis.Inverse() * dir, Nb = tb.Basis.Inverse() * dir, AxisA = ta.Basis.Inverse() * axA, AxisB = tb.Basis.Inverse() * axB, Made = Now, PullFrom = Now, Gap0 = gap0,
        };
        SetSleeping(a, false);
        SetSleeping(b, false);
        foreach (var x in BodiesOf(a)) foreach (var y in BodiesOf(b)) { x.AddCollisionExceptionWith(y); y.AddCollisionExceptionWith(x); }
        MakeLashView(l);
        _lashings.Add(l);
        _bpShown = "";
    }

    private void Unbind(Lashing l, bool snapped)
    {
        _lashings.Remove(l);
        if (l.Twin is { } twin && _lashings.Contains(twin)) Unbind(twin, false);
        if (!_lashings.Any(o => o.A == l.A && o.B == l.B || o.A == l.B && o.B == l.A) && IsInstanceValid(l.A.Body) && IsInstanceValid(l.B.Body))
        {
            foreach (var x in BodiesOf(l.A)) foreach (var y in BodiesOf(l.B)) { x.RemoveCollisionExceptionWith(y); y.RemoveCollisionExceptionWith(x); }
        }
        foreach (var x in BodiesOf(l.A).Concat(BodiesOf(l.B))) if (IsInstanceValid(x)) x.Sleeping = false;
        if (snapped && _bpView != null)
        {
            // kleiner Effekt: Fasern fliegen
            var at = l.View.Position;
            var fibers = new CpuParticles3D
            {
                OneShot = true, Emitting = true, Amount = 14, Lifetime = 0.7f, Explosiveness = 0.9f,
                Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.008f, 0.008f) }, Direction = Vector3.Up, Spread = 90f,
                InitialVelocityMin = 0.6f, InitialVelocityMax = 1.4f, Gravity = new Vector3(0, -4f, 0), AngularVelocityMin = -360, AngularVelocityMax = 360,
                Position = at, MaterialOverride = new StandardMaterial3D { AlbedoColor = Bast.Color },
            };
            _bpView.AddChild(fibers);
            GetTree().CreateTimer(1.2).Timeout += fibers.QueueFree;
            Note(l.A, "Bast gerissen");
        }
        l.View.QueueFree();
        _bpShown = "";
    }

    private void UnbindPiece(Piece p)
    {
        foreach (var l in _lashings.Where(l => l.A == p || l.B == p).ToList()) Unbind(l, false);
    }

    // ---------------- Physik der Bindung ----------------

    private void ProcessLashings(float dt)
    {
        foreach (var l in _lashings.ToList())
        {
            var A = BodyAt(l.A, l.La); var B = BodyAt(l.B, l.Lb); // biegsamer Ast: das Glied an der Bindung
            if (A.Sleeping && B.Sleeping) continue;
            if (_dig is { } dg && (dg.Piece == l.A || dg.Piece == l.B))
            {
                var ta0 = A.GlobalTransform; var tb0 = B.GlobalTransform;
                l.DigAt ??= ((ta0 * l.La) + (tb0 * l.Lb)) / 2f;
                if (dg.Piece == l.A) l.La = ta0.AffineInverse() * l.DigAt.Value;
                else l.Lb = tb0.AffineInverse() * l.DigAt.Value;
                l.Rel = ta0.Basis.Orthonormalized().Inverse() * tb0.Basis.Orthonormalized();
                l.Gap0 = Vector3.Zero;
                continue;
            }
            if (l.DigAt != null)
            {
                // fertig eingegraben: die Stelle wieder aufs Holz legen und sanft zuziehen
                var ta1 = A.GlobalTransform; var tb1 = B.GlobalTransform;
                l.La = OnWood(l.A, l.La, out l.Ra);
                l.Lb = OnWood(l.B, l.Lb, out l.Rb);
                l.Gap0 = (tb1 * l.Lb) - (ta1 * l.La);
                l.PullFrom = Now;
                l.DigAt = null;
            }
            bool held = l.A == _held || l.B == _held;
            if (held) l.Firm = null;
            var ta = A.GlobalTransform; var tb = B.GlobalTransform;
            var wa = ta * l.La; var wb = tb * l.Lb;

            // Lage: Feder zieht die beiden Stellen zusammen, bis zur Grenzkraft; darüber rutscht die Stelle auf A mit
            float ma = A.Freeze ? 1e6f : A.Mass, mb = B.Freeze ? 1e6f : B.Mass;
            float m = Mathf.Max(Bast.MinMass, ma * mb / (ma + mb));
            float w = l.Firm != null ? Quer.Hold : Bast.Frequency;
            float k = m * w * w;
            // beim Binden lag die Stelle bis 10 cm weg: über die Wickelzeit sanft heranziehen
            // losgelassen: was die Hand verzogen hat, sanft zuziehen statt zurückschnappen
            if (l.WasHeld && !held)
            {
                // losgelassen: die Bindung hält die Teile dort, wo die Hand sie hingeschoben hat
                l.Lb = tb.AffineInverse() * (wa + (wb - wa) * 0.5f);
                l.La = ta.AffineInverse() * (wa + (wb - wa) * 0.5f);
                l.Rel = ta.Basis.Orthonormalized().Inverse() * tb.Basis.Orthonormalized();
                l.Gap0 = Vector3.Zero;
                wa = ta * l.La; wb = tb * l.Lb;
            }
            l.WasHeld = held;
            float pull = Mathf.Clamp((float)((Now - l.PullFrom) / (Bast.WrapTime * 2f)), 0f, 1f);
            var err = wb - wa - l.Gap0 * (1f - pull);
            if (l.Firm is { } apart)
            {
                // kippt das Gerüst wirklich, dreht sich der Abstand mit; kleine Neigungen lassen ihn stehen
                var turned = tb.Basis * l.FirmB;
                if (apart.AngleTo(turned) > Quer.FirmTurn) l.Firm = apart = apart.Lerp(turned, 1f - Mathf.Exp(-10f * dt));
                err = wb + (tb.Basis * l.Nb).Normalized() * l.Rb - (wa - (ta.Basis * l.Na).Normalized() * l.Ra) - apart;
                // Die Schnur wird beim Setzen nachgespannt, bis sie das Gewicht trägt. Später spannt sie sich nur nach, wenn eine
                // neue Last sie dehnt, höchstens bis sie reißen würde; nicht an Gabel und Strebe: Dort halten zwei Stellen
                // dagegen und zögen das Gerüst schief.
                if (Now < _spanCalmUntil) l.Tension = (l.Tension + err * (Quer.Tighten * dt)).LimitLength(Mathf.Max(Quer.MaxTighten, l.Tension.Length()));
                else if (l.Twin == null && !l.A.Stuck && err.Length() > Quer.Give && l.Load.Length() < Bast.RipForce)
                {
                    // In Bewegung nur gegen das Gewicht, solange die Stelle sackt oder steigt: Beim Schwingen hinkte das Nachspannen
                    // hinterher, schob jedes Mal nach und hielt ein Querholz endlos am Pendeln (Adrians Video vom 28.12.2026, Ablauf
                    // „schaukel“).
                    var rush = B.LinearVelocity + B.AngularVelocity.Cross(wb - B.GlobalPosition) - A.LinearVelocity - A.AngularVelocity.Cross(wa - A.GlobalPosition);
                    if (rush.Length() < Quer.StillPull) l.Tension += err * (Quer.TightenLater * dt);
                    else if (Mathf.Abs(rush.Y) > 0.7f * rush.Length()) l.Tension.Y += err.Y * (Quer.TightenLater * dt);
                }
                err += l.Tension;
            }
            // Kraft gegen Rutschen und Reißen: bei der Querverbindung die wirkliche, sonst aus dem Abstand geschätzt
            // (sie überschätzt leichte Stöcke: dort rutschten schon 15 kg ab)
            var pullOf = l.Firm != null ? l.Load : err * k;
            // entlang des Asts A: Reibung bis zur Grenze, darüber rutscht die Stelle an A entlang (die neue Lage gilt)
            var ax = (ta.Basis * l.AxisA).Normalized();
            float along = err.Dot(ax);
            float fric = held ? Bast.HeldForce : Bast.Force;
            if (Mathf.Abs(pullOf.Dot(ax)) > fric)
            {
                if (l.Firm != null) { Loosen(l); continue; }
                float shift = along - Mathf.Sign(along) * fric / k;
                var newLa = ta.AffineInverse() * (wa + ax * shift);
                // vom Ende gerutscht?
                // auf das nächste Stück des Asts legen (er ist gebogen, hat Gabel und Abgänge): die Schnur folgt dem Holz
                var seg = l.A.Segs.OrderBy(s => ClosestOnSegments(newLa, newLa, s.From, s.To).Item2.DistanceTo(newLa)).First();
                var c = ClosestOnSegments(newLa, newLa, seg.From, seg.To).Item2;
                if (c.DistanceTo(newLa) > seg.R + 0.05f) { Unbind(l, false); Note(l.B, "Bast abgerutscht"); continue; }
                var radial = newLa - c;
                l.La = c + (radial.LengthSquared() > 1e-8f ? radial.Normalized() : (l.Na)) * seg.R;
                l.Ra = seg.R;
                l.AxisA = (seg.To - seg.From).Normalized();
                wa = ta * l.La;
                err = wb - wa;
                if (!held) l.Slips.Enqueue((Now, Mathf.Abs(shift)));
            }
            // ebenso entlang B: die Schnur rutscht an beiden Hölzern (ein First lässt sich an angelehnten Ästen entlang schieben)
            var bx = (tb.Basis * l.AxisB).Normalized();
            float alongB = err.Dot(bx);
            if (Mathf.Abs(pullOf.Dot(bx)) > fric)
            {
                if (l.Firm != null) { Loosen(l); continue; }
                float shiftB = alongB - Mathf.Sign(alongB) * fric / k;
                var newLb = tb.AffineInverse() * (wb - bx * shiftB);
                var segB = l.B.Segs.OrderBy(s => ClosestOnSegments(newLb, newLb, s.From, s.To).Item2.DistanceTo(newLb)).First();
                var cB = ClosestOnSegments(newLb, newLb, segB.From, segB.To).Item2;
                if (cB.DistanceTo(newLb) > segB.R + 0.05f) { Unbind(l, false); Note(l.A, "Bast abgerutscht"); continue; }
                var radialB = newLb - cB;
                l.Lb = cB + (radialB.LengthSquared() > 1e-8f ? radialB.Normalized() : -l.Nb) * segB.R;
                l.Rb = segB.R;
                l.AxisB = (segB.To - segB.From).Normalized();
                wb = tb * l.Lb;
                err = wb - wa;
                if (!held) l.Slips.Enqueue((Now, Mathf.Abs(shiftB)));
            }
            while (l.Slips.Count > 0 && Now - l.Slips.Peek().T > Bast.BreakWindow) l.Slips.Dequeue();
            if (l.Slips.Sum(s => s.D) > Bast.BreakSlip) { Unbind(l, true); continue; }
            // quer zum Ast: zu viel Zug reißt den Bast
            var perp = l.Firm != null ? pullOf / k : err - ax * err.Dot(ax);
            if (held)
            {
                if (perp.Length() > Bast.HeldRipStretch) { Unbind(l, true); continue; }
                l.OverSince = -1;
            }
            else if (k * perp.Length() > Bast.RipForce)
            {
                if (l.OverSince < 0) l.OverSince = Now;
                else if (Now - l.OverSince > Bast.RipHold) { Unbind(l, true); continue; }
            }
            else l.OverSince = -1;
            err += (ta.Basis * l.Na).Normalized() * Bast.Squeeze; // leicht ins Holz ziehen: der Kontakt drückt dagegen, nichts zittert
            // Kraft an der Achse angreifen lassen, nicht an der Oberfläche: sonst dreht sie den dünnen Ast um sich selbst
            var ca = wa - (ta.Basis * l.Na).Normalized() * l.Ra;
            var cb = wb + (tb.Basis * l.Nb).Normalized() * l.Rb;
            var va = A.LinearVelocity + A.AngularVelocity.Cross(ca - A.GlobalPosition);
            var vb = B.LinearVelocity + B.AngularVelocity.Cross(cb - B.GlobalPosition);
            // weiche Zwangsbedingung zwischen beiden Körpern, implizit (wie Boden und Hand)
            float fcap = held ? Bast.HeldCross : Bast.RipForce * 1.2f;
            var sa = new Soft(A);
            var sbb = new Soft(B);
            var acc = Vector3.Zero;
            var sLash = Softness.Of(w, Bast.Damping, dt);
            for (int it = 0; it < 2; it++) SolvePoint(sa, sbb, ca, cb, Vector3.Zero, sLash, ref acc, fcap * dt, -err);
            l.Load = acc / dt;
            sa.Write();
            sbb.Write();

            // Winkel: Haftreibung gegen Verdrehen. Kein Federwinkel (der kippte steckende Äste um): Jeden Schritt wird die
            // gegenseitige Drehung abgebremst, bis zu einem Grenzmoment; was darüber geht, dreht die Bindung (sie rutscht).
            var invA = A.Freeze ? new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero) : A.GetInverseInertiaTensor();
            var invB = B.Freeze ? new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero) : B.GetInverseInertiaTensor();
            var rel = B.AngularVelocity - A.AngularVelocity;
            // Steckende hält der Boden in ihrer Neigung (doppelt gehalten kippte es): dort bremst die Bindung nur das Drehen um
            // die eigene Achse, das der Boden frei lässt
            if (l.A.Stuck || l.B.Stuck)
            {
                var shaft = ((l.A.Stuck ? ta.Basis : tb.Basis) * Vector3.Right).Normalized();
                var roll = (ta.Basis * l.AxisA).Normalized();
                roll = l.Firm != null ? (roll - shaft * roll.Dot(shaft)).Normalized() : Vector3.Zero; // fest gebunden rollt der Balken auch nicht um sich selbst
                rel = shaft * rel.Dot(shaft) + roll * rel.Dot(roll);
            }
            if (rel.LengthSquared() > 1e-8f)
            {
                var u = rel.Normalized();
                float s = u.Dot(invA * u) + u.Dot(invB * u);
                if (s > 1e-6f)
                {
                    float need = rel.Length() / s;                       // Drehstoß, der die gegenseitige Drehung ganz aufhebt
                    float most = (held ? Bast.HeldTorque : Bast.Torque) * dt;
                    var j = -u * Mathf.Min(need, most);
                    if (!B.Freeze) B.AngularVelocity += invB * j;
                    if (!A.Freeze) A.AngularVelocity -= invA * j;
                }
            }
        }
    }

    /// <summary>Nächster Punkt auf der Oberfläche des Stocks (lokal) und der Halbmesser dort.</summary>
    private static Vector3 OnWood(Piece p, Vector3 local, out float r)
    {
        var seg = p.Segs.OrderBy(s => ClosestOnSegments(local, local, s.From, s.To).Item2.DistanceTo(local)).First();
        var c = ClosestOnSegments(local, local, seg.From, seg.To).Item2;
        var radial = local - c;
        r = seg.R;
        if (radial.LengthSquared() < 1e-8f) radial = Vector3.Up;
        return c + radial.Normalized() * seg.R;
    }

    // ---------------- Aussehen ----------------

    private void MakeLashView(Lashing l)
    {
        var rng = new Random(_lashings.Count * 31 + 7);
        var node = new Node3D();
        l.Mat = new StandardMaterial3D { AlbedoColor = Bast.Color, Roughness = 1f };
        // je Ast drei Windungen, leicht schief und versetzt, dazu zwei Kreuzwindungen
        for (int s = 0; s < 2; s++)
        {
            float r = (s == 0 ? l.Ra : l.Rb) * 1.15f + Bast.Cord;
            var side = new Node3D { Name = s == 0 ? "A" : "B" };
            for (int n = 0; n < 3; n++)
            {
                side.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = r - Bast.Cord, OuterRadius = r + Bast.Cord, Rings = 10, RingSegments = 4 },
                    MaterialOverride = l.Mat, Position = new Vector3(0, (n - 1) * 0.028f + Rnd(rng, -0.006f, 0.006f), 0),
                    Rotation = new Vector3(Rnd(rng, -0.25f, 0.25f), 0, Rnd(rng, -0.25f, 0.25f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
            node.AddChild(side);
        }
        _bpView!.AddChild(node);
        l.View = node;
    }

    /// <summary>Schnur an ihre Stelle setzen, Windung für Windung; liefert die Mitte des Knotens.</summary>
    private Vector3 PlaceLashView(Lashing l)
    {
        var ta = BodyAt(l.A, l.La).GlobalTransform; var tb = BodyAt(l.B, l.Lb).GlobalTransform;
        var wa = ta * l.La; var wb = tb * l.Lb;
        var mid = (wa + wb) / 2f - PhysOrigin;
        l.View.Position = mid;
        float grow = Mathf.Clamp((float)((Now - l.Made) / Bast.WrapTime), 0f, 1f);
        for (int s = 0; s < 2; s++)
        {
            var side = l.View.GetChild<Node3D>(s);
            var ax = (s == 0 ? ta.Basis * l.AxisA : tb.Basis * l.AxisB).Normalized();
            var x = Mathf.Abs(ax.Y) < 0.95f ? ax.Cross(Vector3.Up).Normalized() : ax.Cross(Vector3.Right).Normalized();
            var z = x.Cross(ax);
            // die Windungen sitzen um den jeweiligen Ast, der Knoten in der Mitte
            var center = (s == 0 ? wa - (ta.Basis * l.Na).Normalized() * l.Ra : wb + (tb.Basis * l.Nb).Normalized() * l.Rb) - PhysOrigin - mid;
            side.Transform = new Transform3D(new Basis(x, ax, z), center);
            for (int n = 0; n < 3; n++)
            {
                float g = Mathf.Clamp(grow * 3f - n - s * 0.5f, 0f, 1f); // Windung für Windung
                side.GetChild<Node3D>(n).Scale = Vector3.One * Mathf.Max(0.001f, g);
            }
        }
        return mid;
    }

    /// <summary>Bindungen an ihre Stellen setzen, Wickel-Animation, Hervorhebung beim Überfahren.</summary>
    private void UpdateLashViews()
    {
        var mouse = Pointer;
        _lashHover = null;
        float bestPx = Bast.PickPixels;
        foreach (var l in _lashings)
        {
            var mid = PlaceLashView(l);
            if (_held == null && _span == null && _bpView != null)
            {
                var screen = _cam.UnprojectPosition(_bpWorld + mid / Meters);
                float px = screen.DistanceTo(mouse);
                if (px < bestPx) { bestPx = px; _lashHover = l; }
            }
        }
        foreach (var l in _lashings) l.Mat.AlbedoColor = l == _lashHover ? new Color(1f, 0.6f, 0.15f) : Bast.Color;

        // Vorschau des Rechtsklicks: Markierung und Wort an der Stelle
        if (_held is { } h && _dig == null && _span == null && SpaceAction(h) is { Action.Length: > 0 } a)
        {
            _spaceMark.Visible = _spaceLabel.Visible = true;
            _spaceMark.Position = a.At - PhysOrigin;
            _spaceLabel.Position = a.At - PhysOrigin + new Vector3(0, 0.16f, 0);
            _spaceLabel.Text = $"Rechtsklick: {a.Action}";
        }
        else _spaceMark.Visible = _spaceLabel.Visible = false;
    }

    private void CreateBindAnzeige()
    {
        _spaceMark = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.045f, Height = 0.09f, RadialSegments = 10, Rings = 5 },
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.85f, 0.35f, 0.85f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, NoDepthTest = true },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
        };
        _spaceLabel = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FontSize = 56, OutlineSize = 18, PixelSize = 0.0035f,
            Modulate = new Color(1f, 0.92f, 0.7f), OutlineModulate = new Color(0.12f, 0.08f, 0.04f), Visible = false,
        };
        _bpView!.AddChild(_spaceMark);
        _bpView.AddChild(_spaceLabel);
    }
}
