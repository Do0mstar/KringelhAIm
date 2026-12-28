using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf "-- --bauphysik=reihe:N": Fläche auf sieben Felder, je zwei Musterteile von Hand gesetzt und mit
/// Umschalt + ziehen zur Reihe ergänzt: eingegrabene Äste zu 10, an einen Balken gebundene Stöcke zu 8, lehnende Stangen
/// zu 6, liegende Stöcke zu 10. Abstand, was nach 10 s noch steht oder liegt, Physikzeit, Abbrechen und Zurücknehmen.
/// </summary>
public partial class Observer
{
    private static RowPattern Fake(string kind, float len, Transform3D world, List<Piece>? partners = null) =>
        new(null!, kind, len, false, -1, 0f, Vector3.Up, default, world, default, partners ?? new List<Piece>(), new List<Piece>());

    private Piece FixedBeam(Vector3 local)
    {
        // gerade Stange ohne Abgänge: der Aufbau soll nicht vom Wuchs des Balkens abhängen
        var b = MakeRod(3f, 12f, new List<(Vector3, Vector3, float)> { (new Vector3(-1.5f, 0, 0), new Vector3(1.5f, 0, 0), 0.045f) }, new Color(0.4f, 0.27f, 0.15f));
        b.Kind = "balken";
        AddFixed(b, new Transform3D(Basis.Identity, local));
        return b;
    }

    /// <summary>Mit Umschalt das Musterteil packen und um <paramref name="extra"/> Schritte weiterziehen, dann loslassen.</summary>
    private IEnumerable<double> DragRow(Piece p, int extra, string name)
    {
        var n = PatternOf(p);
        var step = n != null ? RowRef(p) - RowRef(n) : Vector3.Right * 0.3f;
        var mouse = ScreenOf(RowRef(p) - PhysOrigin);
        _scriptMouse = mouse;
        yield return 0.05;
        StartRow(p, mouse);
        var drag = Flat(step) * extra;
        for (int i = 1; i <= 12; i++)
        {
            _scriptMouse = mouse + PixelsFor(drag * (i / 12f), RowRef(p));
            yield return 1.0 / 30.0;
        }
        yield return 0.1;
        int slots = _row?.Slots.Count ?? 0, ok = _row?.Slots.Count(s => s.Ok) ?? 0;
        GD.Print($"MESSUNG-REIHE {name}: muster {(n != null ? $"{Flat(step).Length() * 100:0} cm" : "keins")}, vorschau {slots}, frei {ok}, geister {_row?.Ghosts.Count ?? 0}");
        HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = _scriptMouse ?? default });
        while (_rowQueue.Count > 0) yield return 0.05;
        yield return 0.6;
    }

    private IEnumerable<double> ReiheScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.3;
        foreach (var f in NeighborsOf(_bpField).ToList()) if (AddProblem(f) == null) AddField(f);
        FrameArea();
        GD.Print($"MESSUNG-REIHE fläche: {_bpFields.Count} felder");
        var up = Vector3.Up;
        // A: zwei eingegrabene Äste (Wand), 25 cm auseinander, Gabel quer zur Reihe
        var wallBasis = new Basis(Vector3.Up, Vector3.Back, Vector3.Right);
        var wall = new List<Piece>();
        foreach (float x in new[] { -1.1f, -0.85f })
        {
            var hole = PhysOrigin + new Vector3(x, 0, -1.9f);
            var pat = new RowPattern(null!, "ast", 2.3f, true, -1, 0.25f, up, hole, new Transform3D(wallBasis, hole), hole - up * 0.25f, new List<Piece>(), new List<Piece>());
            wall.Add(PlaceLike(pat, Vector3.Zero, 500 + wall.Count)!);
        }
        // B: Balken auf 0,6 m, zwei senkrechte Stöcke daran gebunden (Zaun)
        var beamB = FixedBeam(new Vector3(0, 0.6f, -0.9f));
        var fence = new List<Piece>();
        foreach (float x in new[] { -1.1f, -0.85f })
            fence.Add(PlaceLike(Fake("stock", 0.9f, new Transform3D(wallBasis, PhysOrigin + new Vector3(x, 0.47f, -0.81f)), new List<Piece> { beamB }), Vector3.Zero, 600 + fence.Count)!);
        // C: Balken auf 1,1 m, zwei Äste lehnen daran
        FixedBeam(new Vector3(0, 1.1f, 0.9f)); // knapp unter der Linie der Stangen: sie lehnen darauf
        var dir = new Vector3(0, 1.3f, 0.6f).Normalized();
        var leanBasis = new Basis(dir, Vector3.Right.Cross(dir), Vector3.Right).Orthonormalized();
        var lean = new List<Piece>();
        foreach (float x in new[] { -1.1f, -0.75f })
            lean.Add(PlaceLike(Fake("ast", 2.3f, new Transform3D(leanBasis, PhysOrigin + new Vector3(x, 0.02f, 0.3f) + dir * 1.15f)), Vector3.Zero, 700 + lean.Count)!);
        // D: zwei liegende Stöcke quer zur Reihe
        var lyBasis = new Basis(Vector3.Back, Vector3.Up, Vector3.Left);
        var floor = new List<Piece>();
        foreach (float x in new[] { -1.1f, -0.85f })
            floor.Add(PlaceLike(Fake("stock", 0.9f, new Transform3D(lyBasis, PhysOrigin + new Vector3(x, 0.045f, 2.0f))), Vector3.Zero, 800 + floor.Count)!);
        _lastRow.Clear();
        yield return 4.0;
        GD.Print($"MESSUNG-REIHE muster: wand stecken {wall.Count(p => p.Stuck)}/2, zaun bindungen {_lashings.Count}, teile {_pieces.Count}");
        GD.Print($"MESSUNG-REIHE muster schlafen: wand {wall.Count(Asleep)}/2, zaun {fence.Count(Asleep)}/2, tempo wand {wall.Max(p => BodiesOf(p).Max(b => b.LinearVelocity.Length())) * 100:0.0} cm/s, zaun {fence.Max(p => BodiesOf(p).Max(b => b.LinearVelocity.Length())) * 100:0.0} cm/s");
        foreach (var l in lean) { var r = RowRef(l) - PhysOrigin; GD.Print($"MESSUNG-REIHE stange: schwerpunkt ({r.X:0.00} {r.Y:0.00} {r.Z:0.00}), neigung {90f - TiltOf(l):0}°, unten {LowestY(l):0.00}"); }
        StepDone("muster gesetzt");

        var rows = new List<(string Name, List<Piece> Parts, int Want)>();
        foreach (var (name, pair, want) in new[] { ("wand", wall, 10), ("zaun", fence, 8), ("stangen", lean, 6), ("belag", floor, 10) })
        {
            foreach (var d in DragRow(pair[1], want - 2, name)) yield return d;
            var parts = pair.Concat(_lastRow).ToList();
            GD.Print($"MESSUNG-REIHE {name}: gesetzt {_lastRow.Count}, ausgelassen {_rowSkipped}, weg {pair.Concat(_lastRow).Count(p => !_pieces.Contains(p))}");
            _rowSkipped = 0;
            rows.Add((name, parts, want));
            StepDone($"{name} gezogen");
            yield return 0.01;
        }
        // Lage nach dem Setzen, dann 10 s stehen lassen
        var before = rows.SelectMany(r => r.Parts).Distinct().Where(_pieces.Contains).ToDictionary(p => p, RowRef);
        double ms = 0;
        int n = 0;
        ProfReset();
        _prof = true;
        // Godots Wert ist der längste Schritt der letzten vollen Sekunde: erst ab der zweiten Sekunde zählen, sonst misst er das Setzen
        for (double t0 = Now; Now - t0 < 10.0; ) { if (Now - t0 > 1.1) { ms += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0; n++; } yield return 0.1; }
        _prof = false;
        GD.Print($"MESSUNG-REIHE abschnitte: {ProfReport()}");
        foreach (var (name, parts, want) in rows)
        {
            var alive = parts.Where(p => _pieces.Contains(p) && before.ContainsKey(p)).ToList();
            var refs = alive.Select(RowRef).OrderBy(v => v.X).ToList();
            float gap = refs.Count > 1 ? Enumerable.Range(1, refs.Count - 1).Average(i => Flat(refs[i] - refs[i - 1]).Length()) : 0f;
            int stay = alive.Count(p => (p.Stuck || !before[p].IsEqualApprox(Vector3.Zero)) && RowRef(p).DistanceTo(before[p]) < 0.1f && (!p.Stuck || p.Stuck));
            int stuck = alive.Count(p => p.Stuck);
            int bound = alive.Count(p => _lashings.Any(l => l.A == p || l.B == p));
            GD.Print($"MESSUNG-REIHE {name}: {alive.Count} von {want}, abstand {gap * 100:0} cm, nach 10 s an ort {stay}, stecken {stuck}, gebunden {bound}, schlafen {alive.Count(Asleep)}, tempo bis {alive.Max(p => BodiesOf(p).Max(b => b.LinearVelocity.Length())) * 100:0.0} cm/s, dreh bis {alive.Max(p => BodiesOf(p).Max(b => b.AngularVelocity.Length())):0.00}");
        }
        GD.Print($"MESSUNG-REIHE physik: {_pieces.Count} teile, {ms / n:0.00} ms je schritt, schlafen {_pieces.Count(Asleep)}/{_pieces.Count}, unruhig: {_restless}, beruhigt {_settleCount}x");
        StepDone("10 s gestanden");
        yield return 0.01;
        // Abbrechen: ziehen, dann Rechtsklick
        int count0 = _pieces.Count;
        var lastFloor = rows[3].Parts.OrderBy(p => RowRef(p).X).Last();
        StartRow(lastFloor, ScreenOf(RowRef(lastFloor) - PhysOrigin));
        _scriptMouse = ScreenOf(RowRef(lastFloor) - PhysOrigin) + PixelsFor(Vector3.Left * 0.6f, RowRef(lastFloor));
        yield return 0.2;
        int shown = _row?.Slots.Count ?? 0;
        HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = _scriptMouse ?? default });
        yield return 0.5;
        GD.Print($"MESSUNG-REIHE abbrechen: vorschau {shown}, danach zieht {(_row != null)}, teile {count0} → {_pieces.Count}");
        // Zurücknehmen: Umschalt+Rechtsklick auf ein Teil der letzten Reihe (Belag)
        var victim = _lastRow.FirstOrDefault(_pieces.Contains);
        int last = _lastRow.Count;
        if (victim != null)
        {
            var at = ScreenOf(At(victim, victim.Com) - PhysOrigin);
            _scriptMouse = at;
            yield return 0.1;
            bool hit = PieceHit(at)?.Piece == victim;
            HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, ShiftPressed = true, Position = at });
            yield return 0.5;
            GD.Print($"MESSUNG-REIHE zurück: letzte reihe {last} teile, maus traf {hit}, teile {count0} → {_pieces.Count}");
        }
        StepDone("abbrechen und zurück");
    }
}
