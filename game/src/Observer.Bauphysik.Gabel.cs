using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Gabelzug (Adrian, 23.12.2026: „dass die quasi immer so leicht magnetisch in diese Astgabeln so reingezogen werden …
/// man soll's nicht zu sehr merken … damit's 'n bisschen mehr flutscht“): Ein gehaltener Ast oder Stock, der ungefähr
/// quer liegt, wird von nahen, nach oben offenen Gabeln anderer Äste sanft in die Kerbe gezogen. Nur quer zur eigenen
/// Achse, längs bleibt er frei. Weiche Zwangsbedingung mit implizitem Schritt wie Hand und Boden, am Rand der Reichweite
/// null und mit gedeckelter Kraft, damit nichts ruckt oder flattert. Keine Anzeige, kein Einrasten.
/// </summary>
public partial class Observer
{
    /// <summary>Alle Stellgrößen des Gabelzugs an einer Stelle.</summary>
    private static class Gabelzug
    {
        /// <summary>Schalter (für den Vergleich im Ablauf).</summary>
        public static bool On = true;
        /// <summary>Reichweite (m): Abstand der Astachse zur Ruhelage in der Gabel, ab dem gezogen wird.</summary>
        public static float Reach = 0.3f;
        /// <summary>Höchste Zugkraft (N) je Gabel, ganz nah an der Ruhelage; zum Rand hin sanft auf null.</summary>
        public static float MaxForce = 45f; // 3 % der Handkraft: Wegziehen kostet nichts
        /// <summary>Eigenfrequenz (1/s) und Dämpfung der Feder zur Ruhelage: so steif, dass meist der Deckel die Kraft bestimmt.</summary>
        public static float Frequency = 20f, Damping = 1f;
        /// <summary>Gezogen wird nur, wer höchstens so steil (Grad gegen die Waagrechte) liegt: senkrecht Gehaltenes nie.</summary>
        public static float MaxSlope = 50f;
        /// <summary>Gabel zählt nur, wenn ihre Öffnung höchstens so weit (Grad) von der Senkrechten weg zeigt.</summary>
        public static float MaxForkTilt = 60f;
        /// <summary>Nach dem Loslassen zieht es noch so lange (s) und klingt dabei aus.</summary>
        public static float AfterRelease = 0.5f;
        /// <summary>Wer schneller (m/s) losgelassen wird, hat geworfen: kein Zug.</summary>
        public static float ThrowSpeed = 1.5f;
    }

    private readonly Dictionary<Piece, double> _forkPullUntil = new();
    private float _forkPullLast; // größte Zugkraft (N) im letzten Schritt, für die Messung
    private int _forkPullCount;  // wie viele Gabeln im letzten Schritt gezogen haben

    /// <summary>Beim Loslassen: langsam abgelegt zieht die Gabel noch kurz weiter.</summary>
    private void ForkPullOnRelease(Piece p)
    {
        if (!p.IsStick || p.IsLeaves) return;
        if (BodiesOf(p).Max(b => b.LinearVelocity.Length()) > Gabelzug.ThrowSpeed) return;
        _forkPullUntil[p] = Now + Gabelzug.AfterRelease;
    }

    private void ProcessForkPull(float dt)
    {
        _forkPullLast = 0f;
        _forkPullCount = 0;
        foreach (var gone in _forkPullUntil.Where(kv => kv.Value < Now || !_pieces.Contains(kv.Key) || kv.Key == _held).Select(kv => kv.Key).ToList())
            _forkPullUntil.Remove(gone);
        if (!Gabelzug.On) return;
        if (_held is { } h && h.IsStick && !h.Stuck && !h.IsLeaves) PullIntoForks(h, 1f, dt);
        foreach (var (p, until) in _forkPullUntil)
            if (!p.Stuck) PullIntoForks(p, (float)((until - Now) / Gabelzug.AfterRelease), dt);
    }

    /// <summary>Ziehende Gabeln: Kerbe und Öffnungsrichtung in der Welt.</summary>
    private IEnumerable<(Piece Fork, Vector3 Crotch, Vector3 Open)> OpenForks(Piece except)
    {
        float minUp = Mathf.Cos(Mathf.DegToRad(Gabelzug.MaxForkTilt));
        foreach (var f in _pieces)
        {
            if (f == except || !f.IsFork || f == _held || _forkPullUntil.ContainsKey(f)) continue;
            if (!f.Stuck && !Asleep(f) && !f.Body.Freeze) continue; // nur Gabeln, die stehen oder ruhen
            var end = EndBody(f, 1);
            var open = end.GlobalBasis.X.Normalized();
            if (open.Y < minUp) continue;
            yield return (f, end.GlobalTransform * f.Crotch, open);
        }
    }

    private void PullIntoForks(Piece p, float fade, float dt)
    {
        if (fade <= 0f) return;
        float maxSin = Mathf.Sin(Mathf.DegToRad(Gabelzug.MaxSlope));
        foreach (var (_, crotch, open) in OpenForks(p))
        {
            // nächster Punkt der Astachse (alle Schaftstücke aller Glieder) zur Ruhelage in der Gabel
            var rest = crotch + open * (p.Radius * 2.2f);
            float best = float.MaxValue;
            Vector3 at = default, axis = default;
            int seg = -1;
            for (int i = 0; i < p.Segs.Count; i++)
            {
                var s = p.Segs[i];
                var dl = s.To - s.From;
                if (Mathf.Abs(dl.Normalized().X) < 0.96f) continue; // Gabelzinken und Abgänge zählen nicht
                var t = SegTf(p, i);
                var (_, q) = ClosestOnSegments(rest, rest, t * s.From, t * s.To);
                float d = q.DistanceSquaredTo(rest);
                if (d < best) { best = d; at = q; axis = (t.Basis * dl).Normalized(); seg = i; }
            }
            if (seg < 0 || Mathf.Abs(axis.Y) > maxSin) continue;
            // nur quer zur Achse: längs bleibt der Balken frei verschiebbar
            var c = at - rest;
            c -= axis * c.Dot(axis);
            float dist = c.Length();
            if (dist >= Gabelzug.Reach || dist < 1e-5f) continue;
            float x = 1f - dist / Gabelzug.Reach;
            float cap = Gabelzug.MaxForce * x * x * (3f - 2f * x) * fade; // am Rand null, nah am Ziel voll: kein Ruck
            var n = c / dist;
            var body = p.Chain is { } ch ? ch.Bodies[ch.SegPart[seg]] : p.Body;
            var sb = new Soft(body);
            var k = sb.KAt(at);
            float kn = n.Dot(k * n);
            if (kn < 1e-9f) continue;
            var soft = Softness.Of(Gabelzug.Frequency, Gabelzug.Damping, dt);
            float jv = n.Dot(sb.VelAt(at));
            float lambda = -soft.MassScale * (jv + soft.BiasRate * dist) / kn;
            lambda = Mathf.Clamp(lambda, -cap * dt, 0f); // zieht nur hin, schiebt nie weg
            if (lambda == 0f) continue;
            sb.Push(at, n * lambda);
            sb.Write();
            body.Sleeping = false;
            _forkPullLast = Mathf.Max(_forkPullLast, -lambda / dt);
            _forkPullCount++;
        }
    }
}
