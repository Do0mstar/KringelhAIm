using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf „-- --lichtung --bauphysik=sturm:N[:streben][-dick][-welt]“: ein Laubdach auf vier dünnen Pfosten geht
/// durch die Windprobe, auf Wunsch mit Streben oder dicken Pfosten. „streben-welt-stufen“ steigert den Sturm. Mit „welt“ weht stattdessen im laufenden Spiel ein Sturm:
/// Es bricht, was die Simulation sagt, und Laub ohne Halt fällt mit. 1 gebaut, 2 überlastet oder gebrochen, 3 vorbei,
/// 4 wieder geöffnet.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> SturmScript()
    {
        const string name = "MESSUNG-STURM";
        bool braced = _bpScriptArg.Contains("streben"), world = _bpScriptArg.Contains("welt");
        float r = _bpScriptArg.Contains("dick") ? 0.05f : 0.028f;
        ShowWholeBuild();
        yield return 1.5;
        var x = Flat(_cam.GlobalBasis.X).Normalized(); // so weht die Windprobe
        var z = Flat(_cam.GlobalBasis.Z).Normalized();
        Vector3 P(float a, float y, float b) => x * a + Vector3.Up * y + z * b;
        Piece Post(Vector3 foot, Vector3 up, float above, int seed)
        {
            float ground = GroundBelow(foot + PhysOrigin + Vector3.Up * 2f) is { } g ? g - PhysOrigin.Y : 0f;
            foot.Y = ground;
            const float deep = 0.4f;
            var p = MakeStraight(above + deep, r, seed);
            AddFixed(p, new Transform3D(new Basis(up, z.Cross(up), z).Orthonormalized(), foot + up * ((above - deep) / 2f)), freeze: false);
            Bury(p, new Buried(-1, up, foot + PhysOrigin, deep));
            return p;
        }
        const float half = 0.6f, deepZ = 0.7f;
        float Top(int i) => i < 0 ? 0.95f : 1.6f;
        var posts = new Dictionary<(int, int), Piece>();
        foreach (int i in new[] { -1, 1 })
            foreach (int k in new[] { -1, 1 }) posts[(i, k)] = Post(P(i * half, 0, k * deepZ), Vector3.Up, Top(i) + 0.1f, 10 + i + 2 * k);
        yield return 0.4;
        var beams = new Dictionary<int, Piece>();
        foreach (int i in new[] { -1, 1 })
        {
            var b = MakeStraight(1.8f, 0.035f, 20 + i);
            if (SpanBetween(b, posts[(i, -1)], P(i * half, Top(i), -deepZ), posts[(i, 1)], P(i * half, Top(i), deepZ))) beams[i] = b;
            yield return 0.3;
        }
        if (beams.Count < 2) yield break;
        int rafters = 0;
        for (int k = 0; k < 6; k++)
        {
            float b = -0.6f + 0.24f * k;
            if (SpanBetween(MakeStraight(1.7f, 0.025f, 30 + k), beams[-1], P(-half, Top(-1), b), beams[1], P(half, Top(1), b))) rafters++;
            yield return 0.3;
        }
        int braces = 0;
        if (braced)
            foreach (int k in new[] { -1, 1 })
            {
                // im Dreieck: vom Fuß des hohen Pfostens nach oben zum niedrigen und umgekehrt
                if (SpanBetween(MakeStraight(2.1f, r, 40 + k), posts[(-1, k)], P(-half, 0.15f, k * deepZ), posts[(1, k)], P(half, 1.25f, k * deepZ))) braces++;
                yield return 0.3;
            }
        yield return 1.0;
        var slope = (P(half, Top(1), 0) - P(-half, Top(-1), 0)).Normalized();
        for (int round = 0; round < 8; round++)
            for (float a = -0.45f; a <= 0.46f; a += 0.3f)
                for (float b = -0.45f; b <= 0.46f; b += 0.3f)
                {
                    // wie mit dem Pinsel von oben
                    var aim = AimLeaves(ScreenOf(P(0, (Top(1) + Top(-1)) / 2f + 0.06f, b) + slope * a));
                    if (aim.Goal == LeafGoal.Roof) Strew(aim, 1f);
                    yield return 0.02;
                }
        yield return 3.0;
        int Leaves() => CraftParts().Count(p => p.Kind == Sim.Bauen.CraftKind.Leaves && p.Center.Y > 0.5f);
        GD.Print($"{name} gebaut: pfosten {r * 200:0.0} cm, sparren {rafters}/6, streben {braces}, starr {_rigid.Count}/{_pieces.Count}, laub oben {Leaves()} haufen; ohne wind bis {_frame.Values.Max(f => f.Use) * 100:0} %");
        StepDone("gebaut");
        yield return 0.05;

        if (!world)
        {
            SetWind(true);
            int stage = -1, broken = 0;
            while (_blowing)
            {
                if (_windStage != stage)
                {
                    yield return 0.4; // die neue Stufe ist gerechnet
                    stage = _windStage;
                    var worst = _rigid.OrderByDescending(UseOf).FirstOrDefault();
                    if (stage >= 0 && worst != null) GD.Print($"{name} {Wind.Stages[stage].Speed:0} m/s: am stärksten {worst.Kind} {worst.Length:0.0} m {(worst.Stuck ? "(pfosten) " : "")}{UseOf(worst) * 100:0} %, laub oben {Leaves()}, starr {_rigid.Count}");
                }
                if (_bpScriptStep + 1 >= _bpScriptStop && _overSince >= 0 && Now - _overSince > 1.0) { StepDone("überlastet"); yield return 0.05; }
                if (_windBroken.Count > broken) { broken = _windBroken.Count; GD.Print($"{name} bruch {broken} bei {WindSpeed:0} m/s: „{_noteLabel.Text}“"); }
                yield return 0.02;
            }
            GD.Print($"{name} {_weatherLabel.Text} Gerechnet {_windRates}-mal, längstens {_windRateMs:0} ms");
            yield return 2.0;
            GD.Print($"{name} danach: starr {_rigid.Count}/{_pieces.Count}, laub oben {Leaves()}");
            StepDone("vorbei");
            yield break;
        }

        int field = _bpField;
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        var w = _host.Sim.World;
        var site = w.Building.CraftAt(field)!;
        int parts = site.Parts.Count, leaves = site.Parts.Count(p => p.Kind == Sim.Bauen.CraftKind.Leaves);
        _rig.MinSize = 1.2f;
        _rig.SetView(InWorld(w, site, default) + _terrain.Position, 1.8f, _rig.Yaw, _rig.Tilt);
        // Auf der Lichtung rechnet kein Wetter: Der Sturm wird von Hand ins Feld gesetzt, 17 m/s, Böen 22
        // „stufen“: wie in der Windprobe erst zwei Stunden mit Böen von 16
        bool stages = _bpScriptArg.Contains("stufen");
        long start = w.Tick, hour = Math.Max(1, w.Calendar.TicksPerDay / 24);
        // neun Stunden; jede bricht höchstens ein Holz
        var gone = new HashSet<int>();
        int Left(bool leaf) => !w.Building.Crafts.Contains(site) ? 0 : site.Parts.Count(p => p.Kind == Sim.Bauen.CraftKind.Leaves == leaf);
        var last = site.LastBreak;
        for (double t0 = Now; w.Tick - start < 9 * hour && w.Building.Crafts.Contains(site) && Now - t0 < 40;)
        {
            Array.Fill(w.Ecology.Wind, (stages && w.Tick - start < 2 * hour ? 16f : 22f) / Sim.Bauen.BuildingState.GustFactor);
            yield return 0.02;
            if (site.LastBreak is not { } br || ReferenceEquals(br, last)) continue;
            last = br;
            gone.UnionWith(br.Parts);
            yield return 0.35;
            if (_bpScriptStep + 1 >= _bpScriptStop && br.Why.StartsWith("Laub")) break; // fürs Bild
            GD.Print($"{name} welt nach {(w.Tick - start) / hour} h: „{br.Why}“, {br.Parts.Count} teile weg, holz {parts - leaves} → {Left(false)}, laub {leaves} → {Left(true)}, bau zeigt {StandAt(field)?.Pieces.Count ?? 0} stücke, fallende bilder {_falling.Sum(f => f.Parts.Count)}");
        }
        if (_bpScriptStep + 1 < _bpScriptStop) Array.Fill(w.Ecology.Wind, 0f);
        if (last == null) GD.Print($"{name} welt: nichts gebrochen");
        if (_bpScriptStep + 1 >= _bpScriptStop) _host.Sim.Paused = true;
        StepDone("gebrochen");
        yield return 0.05;
        yield return 7.0;
        StepDone("vorbei");
        if (!w.Building.Crafts.Contains(site)) { GD.Print($"{name} alles eingestürzt: bau noch da {StandAt(field) != null}"); yield break; }
        StartBauPhysik(field);
        yield return 2.0;
        GD.Print($"{name} wieder geöffnet: {_pieces.Count} stücke, gebrochene darunter {CraftParts().Count(p => gone.Contains(p.Id))}, starr {_rigid.Count}");
        StepDone("wieder geöffnet");
    }
}
