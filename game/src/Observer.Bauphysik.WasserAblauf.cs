using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf "-- --bauphysik=wasser:N" (mit --lichtung): Start auf einem Landfeld am Teich, die Fläche geht in
/// gerader Linie übers Wasser bis ans andere Ufer (Brücke). Auf einem Wasserfeld ein Steg: vier Pfähle im Teichgrund, zwei
/// Längsbalken daran gebunden, zwei Belagstöcke darauf, mit Umschalt + ziehen zur Reihe ergänzt. Daneben fallen Stock, Ast,
/// Blätter und Stein ins Wasser: Was schwimmt, was sinkt. 10 s Ruhe, Physikzeit.
/// </summary>
public partial class Observer
{
    /// <summary>Startfeld fürs Wasser: ein Landfeld, an dem flaches Wasser liegt.</summary>
    private int ShoreField(HexCoord start)
    {
        var w = _host.Sim.World;
        foreach (var (o, _) in HexCoord.SpiralOffsets(12))
        {
            int f = FieldIndex(start + o);
            if (f < 0 || !w.Building.CanPlanForms(w, f)) continue;
            if (NeighborsOf(f).Any(n => WaterDepthOf(n) != null && _host.Sim.World.Building.CanCraftOn(_host.Sim.World, n))) return f;
        }
        return -1;
    }

    private int FieldIndex(HexCoord c)
    {
        var t = _host.Sim.World.Terrain;
        var (col, row) = c.ToOffset();
        return t.InBounds(col, row) ? row * t.Width + col : -1;
    }

    /// <summary>Wie viele Wasserfelder in Folge von <paramref name="s"/> aus in Richtung <paramref name="step"/> liegen.</summary>
    private int WaterRun(HexCoord s, HexCoord step) =>
        Enumerable.Range(1, 5).TakeWhile(k => FieldIndex(s + new HexCoord(step.Q * k, step.R * k)) is var f && f >= 0 && WaterDepthOf(f) != null).Count();

    private IEnumerable<double> WasserScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.3;
        // Brücke: vom Startfeld geradeaus übers Wasser, bis wieder Land kommt
        var t = _host.Sim.World.Terrain;
        var s = t.CoordOf(_bpField);
        var step = NeighborsOf(_bpField).Where(n => WaterDepthOf(n) != null).Select(n => t.CoordOf(n) - s).OrderByDescending(d => WaterRun(s, d)).First();
        bool across = false;
        string stop = "";
        for (int k = 1; k <= 6; k++)
        {
            int f = FieldIndex(s + new HexCoord(step.Q * k, step.R * k));
            if (f < 0) { stop = "rand der welt"; break; }
            if (AddProblem(f) is { } why) { stop = why; break; }
            AddField(f);
            if (WaterDepthOf(f) == null) { across = true; break; }
        }
        var water = _fieldAt.Keys.Where(_surfaceAt.ContainsKey).ToList();
        GD.Print($"MESSUNG-WASSER fläche: {_bpFields.Count} felder, davon wasser {water.Count}, ufer zu ufer {across}{(stop != "" ? $" ({stop})" : "")}, grund {string.Join(" ", _fieldAt.Values.Select(c => c.Y).Distinct().OrderBy(y => y).Select(y => $"{y:0.0}"))} m, oberfläche {string.Join(" ", _surfaceAt.Values.Distinct().Select(v => $"{v:0.00}"))} m, hand {HandMin:0.00} bis {Griff.MaxHand:0.0} m");
        var problems = _bpFields.SelectMany(NeighborsOf).Distinct().Where(f => !_bpFields.Contains(f)).Select(AddProblem).Where(p => p != null).GroupBy(p => p).Select(g => $"{g.Key} ×{g.Count()}");
        GD.Print($"MESSUNG-WASSER rand: {string.Join(", ", problems)}");
        if (water.Count == 0) { StepDone("kein wasser"); yield break; }
        int wf = water[water.Count / 2];
        var c = _fieldAt[wf];
        var c0 = c with { Y = 0 };
        float surf = _surfaceAt[wf];
        GD.Print($"MESSUNG-WASSER stegfeld: grund {c.Y:0.00}, oberfläche {surf:0.00}, tiefe {surf - c.Y:0.00} m");
        StepDone("fläche übers wasser");
        yield return 0.01;

        if (_bpScriptArg == "trocken") _surfaceAt.Clear(); // Vergleich: derselbe Steg ohne Wasserkräfte
        // Pfähle: senkrecht, 40 cm tief im Grund (so tief, wie das Rad geht)
        var up = Vector3.Up;
        var poleBasis = new Basis(Vector3.Up, Vector3.Back, Vector3.Right);
        var poles = new List<Piece>();
        foreach (var (x, z) in new[] { (-0.35f, -0.5f), (0.35f, -0.5f), (-0.35f, 0.5f), (0.35f, 0.5f) })
        {
            var hole = PhysOrigin + c + new Vector3(x, 0, z);
            var pat = new RowPattern(null!, "ast", 2.3f, true, -1, 0.4f, up, hole, new Transform3D(poleBasis, hole), hole - up * 0.4f, new List<Piece>(), new List<Piece>());
            if (PlaceLike(pat, Vector3.Zero, 900 + poles.Count) is { } p) poles.Add(p);
        }
        yield return 1.0;
        // Längsbalken längs z, außen an den Pfählen, 30 cm über dem Wasser, an beide Pfähle gebunden
        float barY = surf + 0.3f;
        var barBasis = new Basis(Vector3.Back, Vector3.Up, Vector3.Left);
        var bars = new List<Piece>();
        foreach (float sx in new[] { -1f, 1f })
        {
            var pair = poles.Where(p => Mathf.Sign(At(p, p.Com).X - (PhysOrigin + c).X) == sx).ToList();
            if (PlaceLike(Fake("ast", 2.2f, new Transform3D(barBasis, PhysOrigin + c0 + new Vector3(sx * 0.46f, barY, 0f)), pair), Vector3.Zero, 950 + bars.Count) is { } b) bars.Add(b);
        }
        yield return 1.0;
        int lash0 = _lashings.Count;
        // Belag: zwei Stöcke quer auf die Balken, dann mit Umschalt + ziehen zur Reihe
        var deck = new List<Piece>();
        foreach (float z in new[] { -0.25f, -0.05f })
            if (PlaceLike(Fake("stock", 1.05f, new Transform3D(Basis.Identity, PhysOrigin + c0 + new Vector3(0, barY + 0.16f, z))), Vector3.Zero, 980 + deck.Count) is { } d) deck.Add(d);
        GD.Print($"MESSUNG-WASSER belag muster: {deck.Count}/2, balken unruhig bis {bars.Max(b => b.Body.LinearVelocity.Length()) * 100:0.0} cm/s");
        yield return 2.0;
        _lastRow.Clear();
        if (deck.Count == 2)
        {
            foreach (var d in DragRow(deck[1], 3, "steg-belag")) yield return d;
            deck.AddRange(_lastRow);
            GD.Print($"MESSUNG-WASSER belag gezogen: {_lastRow.Count} dazu, ausgelassen {_rowSkipped}");
            _rowSkipped = 0;
        }
        yield return 2.0;
        GD.Print($"MESSUNG-WASSER steg gesetzt: pfähle {poles.Count}/4 (stecken {poles.Count(p => p.Stuck)}), balken {bars.Count}/2, bindungen {lash0}, belag {deck.Count}");
        StepDone("steg gebaut");
        yield return 0.01;

        // Treibgut auf einem anderen Wasserfeld (sonst neben dem Steg), aus 40 cm über dem Wasser
        int ff = water.Where(f => f != wf).OrderByDescending(f => _fieldAt[f].DistanceTo(c)).FirstOrDefault(wf);
        var fc = (_fieldAt[ff] with { Y = 0 }) + (ff == wf ? new Vector3(0, 0, 0.9f) : Vector3.Zero);
        float fsurf = SurfaceAt(fc) ?? surf;
        var drift = new List<(string Kind, Piece P)>();
        int k2 = 0;
        foreach (var kind in new[] { "stock", "ast", "blaetter", "stein" })
        {
            var at = PhysOrigin + fc + new Vector3(0, fsurf + 0.4f, -0.75f + 0.5f * k2++);
            if (PlaceLike(Fake(kind, 0f, new Transform3D(Basis.Identity, at)), Vector3.Zero, 1000 + k2) is { } p) drift.Add((kind, p));
            else GD.Print($"MESSUNG-WASSER treibgut {kind}: passt nicht hin");
        }
        var before = poles.Concat(bars).Concat(deck).Where(_pieces.Contains).ToDictionary(p => p, p => At(p, p.Com));
        double ms = 0;
        int n = 0;
        for (double t0 = Now; Now - t0 < 10.0; n++) { ms += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0; yield return 0.1; }
        float Moved(IEnumerable<Piece> ps) => ps.Where(_pieces.Contains).Select(p => At(p, p.Com).DistanceTo(before[p])).DefaultIfEmpty(0f).Max() * 100f;
        GD.Print($"MESSUNG-WASSER steg nach 10 s: pfähle bewegt bis {Moved(poles):0.0} cm (stecken {poles.Count(p => p.Stuck)}), balken {Moved(bars):0.0} cm, belag {Moved(deck):0.0} cm, belag oben (über 15 cm überm wasser) {deck.Count(p => _pieces.Contains(p) && At(p, p.Com).Y - PhysOrigin.Y > surf + 0.15f)}/{deck.Count}, balken auf {bars.Where(_pieces.Contains).Select(b => At(b, b.Com).Y - PhysOrigin.Y - surf).DefaultIfEmpty(0f).Average():0.00} m über dem wasser, bindungen {_lashings.Count}");
        foreach (var (kind, p) in drift)
        {
            if (!_pieces.Contains(p)) { GD.Print($"MESSUNG-WASSER treibgut {kind}: weg"); continue; }
            var lp = At(p, p.Com) - PhysOrigin;
            float gnd = GroundBelow(At(p, p.Com)) is { } g ? g - PhysOrigin.Y : float.NaN;
            GD.Print($"MESSUNG-WASSER treibgut {kind}: schwerpunkt {lp.Y - fsurf:+0.00;-0.00} m zur oberfläche, {lp.Y - gnd:0.00} m über grund, eingetaucht {SubmergedShare(p, BodiesOf(p).First()) * 100:0} %, tempo {BodiesOf(p).Max(b => b.LinearVelocity.Length()) * 100:0.0} cm/s, schläft {Asleep(p)}");
        }
        GD.Print($"MESSUNG-WASSER physik: {_pieces.Count} teile, {ms / n:0.00} ms je schritt, schlafen {_pieces.Count(Asleep)}/{_pieces.Count}, still {_pieces.Count(IsStill)}, beruhigt {_settleCount}x, unruhig zuletzt: {_restless}");
        foreach (var p in _pieces.Where(p => !IsStill(p))) GD.Print($"MESSUNG-WASSER unruhig: {p.Kind} steckt {p.Stuck} v {Motion(p).V * 100:0.0} cm/s w {Motion(p).W:0.00} eingetaucht {SubmergedShare(p, BodiesOf(p).First()) * 100:0} %");
        StepDone("10 s im wasser");
        yield return 0.01;
        // Fertig: an die Simulation, dann wieder öffnen, die Teile stehen wie vorher
        int field = _bpField, count = _pieces.Count;
        float lowest = _pieces.Min(p => At(p, p.Com).Y - PhysOrigin.Y);
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        var w = _host.Sim.World;
        var site = w.Building.CraftAt(field);
        GD.Print($"MESSUNG-WASSER fertig: bau {(site != null)}, teile {count} → {site?.Parts.Count ?? 0}, tiefstes teil {lowest:0.00} m, in der simulation {(site != null && site.Parts.Count > 0 ? site.Parts.Min(p => p.Center.Y) : float.NaN):0.00} m, felder {site?.Fields.Count ?? 0}, wieder im spiel {_stands.Count}");
        StepDone("fertig");
        yield return 1.0;
        StartBauPhysik(field);
        yield return 0.2;
        var again = _pieces.ToDictionary(p => p, p => p.Body.GlobalPosition);
        yield return 3.0;
        GD.Print($"MESSUNG-WASSER wieder geöffnet: {_pieces.Count} teile, {_bpFields.Count} felder, wasser {_surfaceAt.Count}, größte bewegung {(again.Count > 0 ? again.Where(x => _pieces.Contains(x.Key)).Max(x => (x.Key.Body.GlobalPosition - x.Value).Length()) * 100 : 0):0.0} cm");
        StepDone("wieder geöffnet");
    }
}
