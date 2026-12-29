using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf „-- --bauphysik=bruecke:N“ (Adrian, 29.12.2026: Eine Brücke wabbelte, und Querstreben machten es
/// schlimmer statt besser): vier Pfosten, zwei Balken, Bretter; dann Streben, die Ringe schließen; anstoßen und messen.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> BrueckeScript()
    {
        _noFrame |= _bpScriptArg.Contains("ohnespann"); // die Federn von früher zum Vergleich
        if (_bpScriptArg.Contains("ohnespann")) Quer.TightenLater = 0f;
        int seed0 = int.TryParse(new string(_bpScriptArg.Where(char.IsDigit).ToArray()), out int sv) ? sv * 100 : 0;
        const float x0 = 1.0f, z0 = 0.3f, h = 0.75f;
        Piece[] posts = { StandPost(new(-x0, 0, -z0), 11), StandPost(new(x0, 0, -z0), 12), StandPost(new(-x0, 0, z0), 14), StandPost(new(x0, 0, z0), 16) };
        yield return 0.5;
        Vector3 On(Piece b, float x) { var f = At(b, b.Segs[0].From) - PhysOrigin; var t = At(b, b.Segs[ShaftSegs(b) - 1].To) - PhysOrigin; return f.Lerp(t, (x - f.X) / (t.X - f.X)); }
        var beams = new List<Piece>();
        for (int k = 0; k < 2; k++)
        {
            float z = k == 0 ? -z0 : z0;
            var b = MakeBranch(new Random(30 + k + seed0));
            if (SpanBetween(b, posts[k * 2], new(-x0, h, z), posts[k * 2 + 1], new(x0, h, z))) beams.Add(b);
            yield return 0.4;
        }
        if (beams.Count < 2) yield break;
        for (int i = 0; i < 7; i++)
        {
            float x = -0.75f + 0.25f * i;
            SpanBetween(MakeStick(new Random(50 + i + seed0)), beams[0], On(beams[0], x), beams[1], On(beams[1], x));
            yield return 0.3;
        }
        yield return 2.0;
        foreach (var d in Push("ohne streben")) yield return d;
        StepDone("ohne streben");
        // Streben wie von Hand: kreuz und quer zwischen Pfosten und Balken, jede schließt einen Ring
        void Brace(int seed, Piece a, Vector3 pa, Piece b, Vector3 pb, bool branch) => SpanBetween(MakeStraight(branch ? 2.6f : 1.1f, 0.035f, seed), a, pa, b, pb);
        Brace(70, posts[0], new(-x0, 0.25f, -z0), posts[2], new(-x0, 0.6f, z0), false);
        yield return 0.4;
        Brace(71, posts[1], new(x0, 0.25f, -z0), posts[3], new(x0, 0.6f, z0), false);
        yield return 0.4;
        Brace(72, posts[0], new(-x0, 0.2f, -z0), posts[1], new(x0, 0.6f, -z0), true);
        yield return 0.4;
        Brace(73, posts[2], new(-x0, 0.6f, z0), posts[3], new(x0, 0.2f, z0), true);
        yield return 2.0;
        foreach (var d in Push("mit streben")) yield return d;
        // fest verbaut lässt sich nicht herausreißen; gelöst fällt, was keinen Halt mehr hat, und nur das
        if (!_noFrame)
        {
            var plank = _pieces.First(p => _lashings.Any(l => l.A == p && beams.Contains(l.B)) && _lashings.All(l => l.B != p));
            GD.Print($"MESSUNG-BRUECKE greifen: balken fest {BuiltIn(beams[0])}, pfosten fest {BuiltIn(posts[0])}, querholz fest {BuiltIn(plank)}");
            int before = _rigid.Count;
            float y = plank.Body.GlobalPosition.Y;
            UnbindPiece(plank);
            yield return 1.0;
            GD.Print($"MESSUNG-BRUECKE querholz gelöst: fällt {(y - plank.Body.GlobalPosition.Y) * 100:0} cm, starr {before} → {_rigid.Count}");
            RemovePiece(plank);
            _noteUntil = 0;
            _rig.SetView(_bpWorld + new Vector3(0, 0.2f, 0), 1.25f, _rig.Yaw, _rig.Tilt);
            if (_bpScriptStop <= 3) (_frameShownUntil, Tragwerk.BreakAfter) = (Now + 60, 60f); // fürs Bild stehen lassen
        }
        StepDone("mit streben");
        yield return 0.05;
        if (_noFrame) yield break;
        // Steine auf die Mitte, bis der Balken bricht: Grund und wer fällt
        for (int i = 0; i < 12 && beams.All(b => _lashings.Any(l => l.A == b || l.B == b)); i++)
        {
            var stone = MakeStraight(0.5f, 0.09f, i);
            stone.Body.Mass = 40f;
            AddFixed(stone, new Transform3D(Basis.Identity, new Vector3(-0.3f + 0.2f * (i % 4), h + 0.35f + 0.2f * (i / 4), 0)), freeze: false);
            yield return 1.0;
            GD.Print($"MESSUNG-BRUECKE {(i + 1) * 40} kg: {_lying.Sum(x => x.Force) / 9.8f:0} kg liegen auf, stein auf {stone.Body.GlobalPosition.Y - PhysOrigin.Y:0.00} m; balken bis {beams.Where(_frame.ContainsKey).Max(b => _frame[b].Use) * 100:0} %, starr {_rigid.Count}, bindungen {_lashings.Count}");
            if (_frame.Values.Any(r => r.Use > 1f)) { StepDone("überlastet"); yield return 0.05; }
        }
        yield return 3.0;
        GD.Print($"MESSUNG-BRUECKE nach dem bruch: starr {_rigid.Count}/{_pieces.Count}, bindungen {_lashings.Count}, hinweis „{_noteLabel.Text}“");
        StepDone("bruch");

        IEnumerable<double> Push(string when)
        {
            var start = _pieces.ToDictionary(p => p, p => p.Body.GlobalPosition);
            int ties = _lashings.Count;
            foreach (var p in _pieces) SetSleeping(p, false);
            foreach (var b in beams) b.Body.ApplyImpulse(new Vector3(8f, 0, 12f));
            float early = 0f, late = 0f, sway = 0f, load = 0f;
            for (double t0 = Now; Now - t0 < 6;)
            {
                float v = _pieces.Where(p => !Asleep(p) && !p.Body.Freeze).Select(p => Motion(p).V).DefaultIfEmpty(0f).Max();
                if (Now - t0 < 1) early = Mathf.Max(early, v);
                if (Now - t0 > 4)
                {
                    late = Mathf.Max(late, v);
                    load = Mathf.Max(load, _lashings.Select(l => l.Load.Length()).DefaultIfEmpty(0f).Max());
                }
                sway = Mathf.Max(sway, beams.Max(b => b.Body.GlobalPosition.DistanceTo(start[b])));
                yield return 0.02;
            }
            float moved = _pieces.Where(start.ContainsKey).Max(p => p.Body.GlobalPosition.DistanceTo(start[p]));
            GD.Print($"MESSUNG-BRUECKE {when}: nach dem stoß bis {early:0.00} m/s, nach 4 bis 6 s noch {late:0.000} m/s; balken schwankt bis {sway * 100:0.0} cm, am ende verschoben {moved * 100:0.0} cm; "
                + $"größte schnurkraft in ruhe {load:0} N, vorspannung summe {_lashings.Sum(l => l.Tension.Length()) * 100:0.0} cm; bindungen {ties} → {_lashings.Count}, wach {_pieces.Count(p => !Asleep(p) && !p.Body.Freeze)}/{_pieces.Count}");
        }
    }
}
