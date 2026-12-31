using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Tragwerk (Adrian, 29.12.2026: Bauen statt Wabbeln): Was eingegraben oder über Bindungen mit dem Boden verbunden ist, steht
/// starr: Der Körper ist eingefroren, seine Bindungen rechnen keine Federn. Ob es hält, folgt aus <see cref="FrameMath"/>. Die
/// Teile färben sich danach; was überlastet ist, zeigt kurz den Grund und bricht dann. Was keinen Halt mehr hat, fällt.
/// </summary>
public partial class Observer
{
    private static class Tragwerk
    {
        /// <summary>So lange (s) steht ein überlastetes Teil rot da, bevor es bricht.</summary>
        public static float BreakAfter = 1.5f;
        /// <summary>So lange (s) nach einer Änderung bleiben die Farben sichtbar.</summary>
        public static float ShowFor = 2.5f;
        /// <summary>So oft (s) wird geprüft, was lose auf dem Tragwerk liegt.</summary>
        public static float LoadEvery = 0.25f;
        /// <summary>Langsamer (m/s) zählt ein loses Teil als aufliegend.</summary>
        public static float LyingSpeed = 0.3f;
        /// <summary>So nah (m) gilt es als Berührung.</summary>
        public static float Touch = 0.02f;
        /// <summary>Wo etwas gebrochen ist, steht der Grund so lange (s).</summary>
        public static float WhyFor = 5f;
        public static readonly Color Green = new(0.25f, 0.8f, 0.3f), Yellow = new(1f, 0.8f, 0.1f), Red = new(1f, 0.15f, 0.1f);
    }

    private readonly Dictionary<Piece, FrameMath.Rating> _frame = new(); // letzte Bewertung
    private readonly Dictionary<Lashing, float> _tieUse = new();
    private readonly HashSet<Piece> _rigid = new();                      // vom Tragwerk eingefroren
    private List<(Piece On, float At, float Force)> _lying = new();
    private int _frameKey;
    private double _frameShownUntil = -1, _lyingAt, _overSince = -1;
    private bool _noFrame;                                              // Vergleich mit den Federn von früher (Ablauf „bruecke:N:alt“)

    /// <summary>Bewegt sich nicht: schläft oder steht starr im Tragwerk.</summary>
    private static bool AtRest(RigidBody3D b) => b.Sleeping || b.Freeze;

    /// <summary>Jeden Physikschritt, vor der Hand: nur wenn sich der Aufbau oder die Last geändert hat, wird neu gerechnet.</summary>
    private void ProcessFrame()
    {
        if (_noFrame) return;
        _rigid.RemoveWhere(p => !_pieces.Contains(p) || !p.Body.Freeze); // entfernt oder beim Übernehmen aufgetaut
        bool loadChanged = Now >= _lyingAt && FindLying();
        var h = new HashCode();
        foreach (var p in _pieces) { h.Add(p.Id); h.Add(p.Stuck); h.Add(p.Depth); h.Add(p.Body.Freeze); }
        foreach (var l in _lashings) h.Add(l.GetHashCode());
        h.Add(_held?.Id ?? -1);
        h.Add(_dig?.Piece.Id ?? -1);
        int key = h.ToHashCode();
        if (key != _frameKey || loadChanged)
        {
            SolveFrame();
            // das Einfrieren selbst ändert den Schlüssel; ändert es noch mehr, rechnet der nächste Schritt weiter
            if (key != _frameKey) _frameShownUntil = Now + Tragwerk.ShowFor;
            _frameKey = key;
        }
        RateWind();
        BreakOverloaded();
    }

    private bool InFrame(Piece p) => p.IsStick && !p.IsLeaves && p.Segs.Count > 0;

    /// <summary>Baut die Eingabe der Regeln auf; das gehaltene Teil stützt weiter, was an ihm hängt, bis man es loslässt.</summary>
    private (List<Piece> Wood, List<FrameMath.Member> Members, List<FrameMath.Tie> Ties, List<Lashing> Lashes, List<FrameMath.Load> Loads) FrameInput()
    {
        var wood = _pieces.Where(InFrame).ToList();
        var index = new Dictionary<Piece, int>();
        for (int i = 0; i < wood.Count; i++) index[wood[i]] = i;
        var members = wood.Select(MemberOf).ToList();
        var ties = new List<FrameMath.Tie>();
        var lashes = new List<Lashing>();
        foreach (var l in _lashings)
        {
            if (!index.TryGetValue(l.A, out int a) || !index.TryGetValue(l.B, out int b)) continue;
            ties.Add(new(a, l.La.X, b, l.Lb.X));
            lashes.Add(l);
        }
        var loads = _lying.Where(x => index.ContainsKey(x.On)).Select(x => new FrameMath.Load(index[x.On], x.At, x.Force)).ToList();
        return (wood, members, ties, lashes, loads);
    }

    private FrameMath.Member MemberOf(Piece p) => new(
        p.Segs.Min(s => Mathf.Min(s.From.X, s.To.X)), p.Segs.Max(s => Mathf.Max(s.From.X, s.To.X)), FlatShare((EndAt(p, 1) - EndAt(p, -1)).Normalized()),
        p.Radius, MassOf(p) * 9.8f, p.Stuck ? p.BuriedSign * (p.Length / 2f - p.Depth) : null, p.Body.Freeze && !_rigid.Contains(p));

    private static float FlatShare(Vector3 dir) => Mathf.Sqrt(Mathf.Max(0f, 1f - dir.Y * dir.Y));

    private void SolveFrame()
    {
        var (wood, members, ties, lashes, loads) = FrameInput();
        var (ratings, use) = FrameMath.Solve(members, ties, loads);
        _frame.Clear();
        _tieUse.Clear();
        for (int i = 0; i < lashes.Count; i++) _tieUse[lashes[i]] = use[i];
        bool fell = false;
        for (int i = 0; i < wood.Count; i++)
        {
            var p = wood[i];
            _frame[p] = ratings[i];
            bool stand = ratings[i].Holds && p != _held && p != _dig?.Piece;
            if (stand && !p.Body.Freeze) MakeRigid(p);
            else if (!stand && _rigid.Remove(p))
            {
                foreach (var b in BodiesOf(p)) { b.Freeze = false; b.LinearVelocity = b.AngularVelocity = Vector3.Zero; }
                fell |= p != _held;
            }
        }
        // was lose auf dem lag, das jetzt fällt, muss es merken
        if (fell) foreach (var p in _pieces) if (!p.Body.Freeze) SetSleeping(p, false);
    }

    /// <summary>Ab jetzt starr. Lag eine Bindung noch nicht an, rückt das Teil heran.</summary>
    private void MakeRigid(Piece p)
    {
        var own = _lashings.Where(l => l.A == p || l.B == p).ToList();
        var gaps = own.Where(l => (l.A == p ? l.B : l.A).Body.Freeze).Select(l => (At(l.B, l.Lb) - At(l.A, l.La)) * (l.A == p ? 1f : -1f)).ToList();
        if (!p.Stuck && gaps.Count > 0)
        {
            var step = gaps.Aggregate(Vector3.Zero, (s, g) => s + g) / gaps.Count;
            if (step.Length() > 0.002f) ShiftAll(p, step);
        }
        foreach (var b in BodiesOf(p)) { b.LinearVelocity = b.AngularVelocity = Vector3.Zero; b.Freeze = true; }
        _rigid.Add(p);
        foreach (var l in own)
        {
            if (l.Firm != null) { l.Tension = l.Load = Vector3.Zero; continue; }
            // die Bindung gilt so, wie die Hölzer jetzt liegen: Löst sich später etwas, zerrt nichts
            var (ba, bb) = (BodyAt(l.A, l.La), BodyAt(l.B, l.Lb));
            var (ta, tb) = (ba.GlobalTransform, bb.GlobalTransform);
            l.Gap0 = (tb * l.Lb) - (ta * l.La);
            l.PullFrom = Now;
            l.WasHeld = false;
            l.OverSince = -1;
            l.Rel = ta.Basis.Orthonormalized().Inverse() * tb.Basis.Orthonormalized();
        }
    }

    // ---------------- Lose Last ----------------

    /// <summary>Was lose und ruhig auf dem Tragwerk liegt (auch gestapelt), drückt mit seinem Gewicht darauf.</summary>
    /// <returns>true, wenn sich die Last merklich geändert hat.</returns>
    private bool FindLying()
    {
        _lyingAt = Now + Tragwerk.LoadEvery;
        var found = new List<(Piece On, float At, float Force)>();
        if (_rigid.Count > 0)
        {
            var space = _cam.GetWorld3D().DirectSpaceState;
            var owner = new Dictionary<Rid, Piece>();
            foreach (var p in _pieces) foreach (var b in BodiesOf(p)) owner[b.GetRid()] = p;
            var press = new Dictionary<Piece, float>();
            // von oben nach unten: Ein Stapel gibt sein Gewicht nach unten weiter
            var loose = _pieces.Where(p => !p.Body.Freeze && p != _held && !(p.IsLeaves && p.Thatch == null) && !_lashings.Any(l => l.A == p || l.B == p)
                && Motion(p).V < Tragwerk.LyingSpeed).OrderByDescending(p => p.Body.GlobalPosition.Y).ToList();
            foreach (var p in loose)
            {
                float weight = MassOf(p) * 9.8f + press.GetValueOrDefault(p);
                var own = RidsOf(BodiesOf(p)).ToList();
                var below = new HashSet<Piece>();
                bool floor = false;
                foreach (var b in BodiesOf(p))
                    foreach (var cs in b.GetChildren().OfType<CollisionShape3D>())
                    {
                        if (cs.Disabled) continue;
                        var at = b.GlobalTransform * cs.Transform;
                        at.Origin += Vector3.Down * Tragwerk.Touch;
                        foreach (var rid in space.Touching(cs.Shape, at, FloorLayer | PieceLayer, 8, exclude: own))
                        {
                            if (!owner.TryGetValue(rid, out var o)) floor = true;
                            else if (_rigid.Contains(o) || !o.Body.Freeze && o.Body.GlobalPosition.Y < p.Body.GlobalPosition.Y) below.Add(o);
                        }
                    }
                int shares = below.Count + (floor ? 1 : 0);
                foreach (var o in below)
                {
                    if (!_rigid.Contains(o)) { press[o] = press.GetValueOrDefault(o) + weight / shares; continue; }
                    if (!InFrame(o)) continue;
                    var c = p.Body.GlobalPosition;
                    int seg = Enumerable.Range(0, o.Segs.Count).OrderBy(i => ClosestOnSegments(c, c, SegTf(o, i) * o.Segs[i].From, SegTf(o, i) * o.Segs[i].To).Item2.DistanceTo(c)).First();
                    var on = ClosestOnSegments(c, c, SegTf(o, seg) * o.Segs[seg].From, SegTf(o, seg) * o.Segs[seg].To).Item2;
                    found.Add((o, (SegTf(o, seg).AffineInverse() * on).X, weight / shares));
                }
            }
        }
        bool same = found.Count == _lying.Count && !found.Where((x, i) => x.On != _lying[i].On || Mathf.Abs(x.At - _lying[i].At) > 0.03f || Mathf.Abs(x.Force - _lying[i].Force) > 5f).Any();
        if (!same) _lying = found;
        return !same;
    }

    // ---------------- Bruch ----------------

    /// <summary>Das am stärksten überlastete Teil steht kurz rot da, mit dem Grund; dann bricht es, und nur es.</summary>
    private void BreakOverloaded()
    {
        var over = _rigid.Where(p => UseOf(p) > 1f).OrderByDescending(UseOf).FirstOrDefault();
        bool windy = over != null && WindUse(over) > 1f && _frame.GetValueOrDefault(over).Use <= 1f;
        var tie = over == null ? _tieUse.Where(x => x.Value > 1f && _rigid.Contains(x.Key.A) && _rigid.Contains(x.Key.B)).OrderByDescending(x => x.Value).Select(x => x.Key).FirstOrDefault() : null;
        // solange man etwas in der Hand hat, wartet der Bruch: Man kann noch eine Stütze setzen
        if (over == null && tie == null || _held != null || _dig != null) { _overSince = -1; return; }
        if (_overSince < 0) _overSince = Now;
        string why = windy ? $"Dem Wind nicht gewachsen ({WindSpeed:0} m/s)" : over != null ? FrameMath.Text(_frame[over].Why, _frame[over].Amount) : FrameMath.Text(FrameMath.Reason.Tie, 0f);
        var p = over ?? tie!.A;
        Note(p, why);
        _noteUntil = Now + Tragwerk.WhyFor;
        if (Now - _overSince < Tragwerk.BreakAfter) return;
        _overSince = -1;
        if (_bpScript != null) GD.Print($"MESSUNG-TRAGWERK bruch: {p.Kind} {p.Length:0.0} m, {why}");
        if (_blowing) _windBroken.Add(p);
        if (tie != null) { Unbind(tie, true); }
        else if (windy)
        {
            // das Holz selbst bricht: Es löst sich überall, auch aus dem Boden
            foreach (var l in _lashings.Where(l => l.A == p || l.B == p).ToList()) if (_lashings.Contains(l)) Unbind(l, true);
            Unstick(p, true);
        }
        else if (p.Stuck && !_lashings.Any(l => l.A == p || l.B == p)) Unstick(p, true);
        else { foreach (var l in _lashings.Where(l => l.A == p || l.B == p).ToList()) if (_lashings.Contains(l)) Unbind(l, true); }
        Note(p, "Gebrochen: " + why);
        _noteUntil = Now + Tragwerk.WhyFor;
    }

    // ---------------- Greifen ----------------

    /// <summary>
    /// Fest verbaut (an zwei Stellen gebunden, oder etwas anderes hängt daran): Ein Klick reißt es nicht heraus. Erst die
    /// Bindung mit der rechten Maustaste lösen.
    /// </summary>
    private bool BuiltIn(Piece p)
    {
        if (!_rigid.Contains(p) || !_frame.TryGetValue(p, out var own)) return false;
        var ties = _lashings.Where(l => l.A == p || l.B == p).ToList();
        if (ties.Count == 0 || !ties.Any(l => _rigid.Contains(l.A == p ? l.B : l.A))) return false;
        if (p.Stuck || ties.Count(l => l.Twin == null || l.GetHashCode() < l.Twin.GetHashCode()) > 1) { Note(p, "Fest verbaut: Rechtsklick auf die Bindung löst sie"); return true; }
        return false;
    }

    // ---------------- Farben und Vorschau ----------------

    private static Color FrameColor(float use) => use > 1f ? Tragwerk.Red : use > FrameMath.Warn ? Tragwerk.Yellow : Tragwerk.Green;

    /// <summary>Umriss: grün hält, gelb ist nahe an der Grenze, rot bricht. Zu sehen beim Bauen und kurz danach; Rot immer.</summary>
    private Color? FrameTint(Piece p)
    {
        if (!_rigid.Contains(p) || !_frame.TryGetValue(p, out var r)) return null;
        float use = Mathf.Max(r.Use, WindUse(p));
        foreach (var (l, u) in _tieUse) if (u > use && (l.A == p || l.B == p)) use = u;
        bool building = _held != null && InFrame(_held) || _span != null || Now < _frameShownUntil || _blowing;
        return building || use > 1f ? FrameColor(use) : null;
    }

    private double _planRatedAt;
    private (Vector3, Vector3) _planRatedFor;
    private (float Use, string? Why) _planRating;

    /// <summary>Hielte die Querverbindung aus der Vorschau, und hielte dann noch alles andere? Gerechnet mit denselben Regeln.</summary>
    private (float Use, string? Why) RatePlan(SpanDrag s)
    {
        var plan = s.Plan;
        if (_noFrame || plan.Why != null || plan.End == null || s.Start.Wood == null) return (0f, null);
        if (_planRatedFor == (plan.Q0, plan.Q1) && Now - _planRatedAt < 1f) return _planRating;
        (_planRatedFor, _planRatedAt) = ((plan.Q0, plan.Q1), Now);
        var (wood, members, ties, _, loads) = FrameInput();
        int self = wood.IndexOf(s.Piece);
        if (self < 0) return _planRating = (0f, null);
        float On(Vector3 q) => (plan.Pose.AffineInverse() * q).X;
        members[self] = members[self] with { Flat = FlatShare(plan.Pose.Basis.X.Normalized()), Ground = plan.End.Wood == null ? plan.Sign * (s.Piece.Length / 2f - plan.Depth) : null };
        void Join(SpanJoint j, Vector3 q)
        {
            int w = j.Wood == null ? -1 : wood.IndexOf(j.Wood);
            if (w >= 0) ties.Add(new(self, On(q), w, (SegTf(j.Wood!, j.Seg).AffineInverse() * q).X));
        }
        Join(s.Start, plan.Q0);
        Join(plan.End, plan.Q1);
        var (ratings, use) = FrameMath.Solve(members, ties, loads);
        var worst = ratings.OrderByDescending(r => r.Use).First();
        float tie = use.DefaultIfEmpty(0f).Max();
        return _planRating = tie > worst.Use ? (tie, FrameMath.Text(FrameMath.Reason.Tie, 0f)) : (worst.Use, FrameMath.Text(worst.Why, worst.Amount));
    }
}
