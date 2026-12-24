using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf fürs Dachdecken ("-- --bauphysik=dach"): Dach A aus 10 Bündeln auf vier schrägen Sparren (30°), Dach B
/// aus 6 Bündeln mit zwei Steinen und einer Querstange darauf, dazu ein Bett aus 6 Bündeln am Boden. Misst die Zahl der
/// Körper vorher und nachher, ein Bündel aus dem Baukasten dazu, Regen unter dem Dach, Herausnehmen, Umschalt + ziehen,
/// Sturm mit und ohne Beschwerung, das erkannte Bett und die Physikzeit. Kein Spieltest.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> DachScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.3;
        foreach (var f in NeighborsOf(_bpField).ToList()) if (AddProblem(f) == null) AddField(f);
        yield return 0.3;
        var side = Flat(_cam.GlobalBasis.X).Normalized();
        var toCam = Flat(_cam.GlobalBasis.Z).Normalized();
        Vector3 At(float s, float y, float d) => side * s + Vector3.Up * y + toCam * d;
        // Sparren fallen zur Kamera hin ab (30°)
        float slope = Mathf.DegToRad(30f);
        var down = (toCam * Mathf.Cos(slope) + Vector3.Down * Mathf.Sin(slope)).Normalized();
        var n = down.Cross(side).Normalized();
        var rafterBasis = new Basis(down, n, down.Cross(n)).Orthonormalized();
        var rng = new System.Random(5);

        var roofA = new List<Piece>();
        var roofB = new List<Piece>();
        IEnumerable<double> Roof(List<Piece> into, float d, float y, float[] across, int seed)
        {
            var mid = At(0, y, d);
            float span = across.Max() - across.Min() + 0.6f;
            for (float s = across.Min() - 0.1f; s <= across.Max() + 0.11f; s += span / 3.5f)
            {
                var r = MakeRod(1.6f, 3f, new List<(Vector3, Vector3, float)> { (new Vector3(-0.8f, 0, 0), new Vector3(0.8f, 0, 0), 0.03f) }, new Color(0.45f, 0.31f, 0.18f));
                r.Kind = "sparren";
                AddFixed(r, new Transform3D(rafterBasis, mid + side * s));
            }
            // Latten quer über den Sparren, damit kein Bündel zwischen ihnen durchfällt
            float lath = span + 1.6f;
            foreach (float u in new[] { -0.45f, -0.2f, 0.05f, 0.3f, 0.55f })
            {
                var l = MakeRod(lath, 1f, new List<(Vector3, Vector3, float)> { (new Vector3(-lath / 2f, 0, 0), new Vector3(lath / 2f, 0, 0), 0.02f) }, new Color(0.5f, 0.36f, 0.2f));
                l.Kind = "latte";
                AddFixed(l, new Transform3D(new Basis(side, n, side.Cross(n)).Orthonormalized(), mid + down * u + n * 0.05f + side * ((across.Max() + across.Min()) / 2f)));
            }
            // erst die untere Reihe, dann die obere
            foreach (float u in new[] { 0.22f, -0.2f })
                foreach (float s in across)
                {
                    var leaf = MakeLeaves(new System.Random(seed++));
                    leaf.Kind = "blaetter"; // wie aus dem Baukasten (für die Reihe)
                    var b = rafterBasis * new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Pi);
                    AddFixed(leaf, new Transform3D(b, mid + side * s + down * u + n * 0.16f), freeze: false);
                    into.Add(leaf);
                    yield return 0.2;
                }
        }
        foreach (var w in Roof(roofA, -0.9f, 0.95f, new[] { -0.86f, -0.43f, 0f, 0.43f, 0.86f }, 600)) yield return w;
        foreach (var w in Roof(roofB, 1.0f, 0.95f, new[] { -0.43f, 0f, 0.43f }, 700)) yield return w;
        // Bett am Boden, rechts daneben
        var bedAt = At(1.9f, 0, 0.1f);
        var bed = new List<Piece>();
        for (int i = 0; i < 6; i++)
        {
            var leaf = MakeLeaves(new System.Random(800 + i));
            leaf.Kind = "blaetter";
            AddFixed(leaf, new Transform3D(new Basis(Vector3.Up, 0.2f * i), bedAt + new Vector3((i % 3 - 1) * 0.34f, 0.12f, (i / 3 - 0.5f) * 0.3f)), freeze: false);
            bed.Add(leaf);
        }
        int bodies0 = _pieces.Count(p => p.IsLeaves);
        yield return 3.0;
        Piece? RoofOf(IEnumerable<Piece> leaves) => _pieces.FirstOrDefault(p => p.Thatch != null && p.Thatch.Shingles.Any(s => leaves.Contains(s.P)));
        var ra = RoofOf(roofA); var rb = RoofOf(roofB); var rbed = RoofOf(bed);
        string Desc(Piece? r) => r == null ? "keine fläche" : $"{r.Thatch!.Shingles.Count} bündel, {r.Body.GetChildren().OfType<CollisionShape3D>().Count()} kästen, reihen {r.Thatch.Shingles.Select(s => s.Slot.Y).Distinct().Count()}, {r.Body.Mass:0.0} kg";
        GD.Print($"MESSUNG-DACH gedeckt: körper (blätter) vorher {bodies0}, nachher {_pieces.Count(p => p.IsLeaves)}; dach A {Desc(ra)}; dach B {Desc(rb)}; bett {Desc(rbed)}; lose bündel {_pieces.Count(p => p.IsLeaves && p.Thatch == null)}");
        StepDone("gedeckt", true);

        // Steine und eine Querstange auf Dach B
        if (rb != null)
        {
            var tf = rb.Body.GlobalTransform;
            foreach (float s in new[] { -0.3f, 0.3f })
                AddFixed(MakeStone(new System.Random(40 + (int)(s * 10)), new Color(StoneColors[1])), new Transform3D(Basis.Identity, At(s, 0, 1.0f) + Vector3.Up * (tf.Origin.Y - PhysOrigin.Y + 0.25f)), freeze: false);
            var bar = MakeStraight(1.6f, 0.03f, 77);
            AddFixed(bar, new Transform3D(new Basis(side, Vector3.Up, side.Cross(Vector3.Up)).Orthonormalized(), tf * (rb.Thatch!.Shingles.Where(x => x.Slot.Y == rb.Thatch.Shingles.Max(y => y.Slot.Y)).Select(x => x.Local.Origin).Aggregate(Vector3.Zero, (a, b) => a + b) / 3f) - PhysOrigin + n * 0.12f), freeze: false);
        }
        yield return 3.0;

        // ein Bündel aus dem Baukasten an den Rand von Dach A legen
        int a0 = ra?.Thatch?.Shingles.Count ?? 0;
        foreach (var d in Take("blaetter")) yield return d;
        var kitLeaf = _taken;
        foreach (var d in Lift(1.4f)) yield return d;
        foreach (var d in Move(At(1.29f, 0, -0.9f), 0.6f)) yield return d;
        foreach (var d in Lift(1.15f)) yield return d;
        ScriptButton(MouseButton.Left, false);
        yield return 3.0;
        ra = RoofOf(roofA.Append(kitLeaf));
        GD.Print($"MESSUNG-DACH aus dem baukasten: dach A {a0} → {ra?.Thatch?.Shingles.Count ?? 0} bündel, das neue liegt drauf {ra?.Thatch?.Shingles.Any(s => s.P == kitLeaf) == true}");
        StepDone("baukasten", true);

        // Leistung, Teile für die Simulation, erkanntes Bett
        ProfReset();
        _prof = true;
        yield return 3.0;
        _prof = false;
        var parts = CraftParts();
        GD.Print($"MESSUNG-DACH physik: schlafen {_pieces.Count(Asleep)}/{_pieces.Count}; {ProfReport()}");
        GD.Print($"MESSUNG-DACH craftparts: blätter {parts.Count(p => p.Kind == CraftKind.Leaves)} (bündel im versuch {LeafCount()}), teile {parts.Count}; erkannt: {string.Join(" | ", _spots.Select(Plaetze.Describe))}");
        StepDone("leistung", true);

        // Regen 5 s: unter Dach A trocken?
        _rainBtn.ButtonPressed = true;
        yield return 5.0;
        Vector2 Lo(Vector3 a, Vector3 b) => new(Mathf.Min(a.X, b.X), Mathf.Min(a.Z, b.Z));
        Vector2 Hi(Vector3 a, Vector3 b) => new(Mathf.Max(a.X, b.X), Mathf.Max(a.Z, b.Z));
        var u0 = At(0, 0, -0.9f) - new Vector3(0.3f, 0, 0.3f); var u1 = At(0, 0, -0.9f) + new Vector3(0.3f, 0, 0.3f); // achsparallel: nur was sicher unter dem Dach liegt
        GD.Print($"MESSUNG-DACH regen 5 s: nass unter dach A {WetShare(Lo(u0, u1), Hi(u0, u1)) * 100:0} %, auf dem ganzen feld {WetShare(new Vector2(-9, -9), new Vector2(9, 9)) * 100:0} %");
        _rainBtn.ButtonPressed = false;
        StepDone("regen", true);

        // Herausnehmen: das mittlere Bündel der unteren Reihe packen und zur Seite legen
        int before = ra?.Thatch?.Shingles.Count ?? 0;
        if (ra != null)
        {
            var tf = ra.Body.GlobalTransform;
            var pick = ra.Thatch!.Shingles.OrderBy(s => new Vector2((tf * s.Local.Origin).Dot(side), 0).Length()).ThenByDescending(s => s.Slot.Y).First();
            var at = tf * (pick.Local.Origin + Vector3.Up * 0.05f) - PhysOrigin;
            _scriptMouse = ScreenOf(at);
            yield return 0.1;
            ScriptButton(MouseButton.Left, true);
            bool held = _held is { IsLeaves: true, Thatch: null };
            var pulled = _held;
            foreach (var d in Lift(1.4f)) yield return d;
            foreach (var d in Move(At(-1.9f, 0, 0.2f), 0.8f)) yield return d;
            ScriptButton(MouseButton.Left, false);
            yield return 2.5;
            GD.Print($"MESSUNG-DACH herausnehmen: gehalten ein loses bündel {held}, dach A {before} → {ra.Thatch?.Shingles.Count ?? 0}, das bündel liegt jetzt lose {pulled != null && _pieces.Contains(pulled) && pulled.Thatch == null} auf {(pulled != null ? LocalOf(pulled).Y : -1):0.00} m");
        }
        StepDone("herausnehmen", true);

        // Umschalt + ziehen am Rand von Dach A: zwei Bündel weiter
        if (ra != null && _pieces.Contains(ra))
        {
            int r0 = ra.Thatch!.Shingles.Count;
            var tf = ra.Body.GlobalTransform;
            var edge = ra.Thatch.Shingles.OrderBy(s => (tf * s.Local.Origin).Dot(side)).First();
            var mouse = ScreenOf(tf * (edge.Local.Origin + Vector3.Up * 0.05f) - PhysOrigin);
            _scriptMouse = mouse;
            yield return 0.1;
            HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, ShiftPressed = true, Position = mouse });
            for (int i = 1; i <= 12; i++)
            {
                _scriptMouse = mouse + PixelsFor(-side * 1.0f * (i / 12f), tf * edge.Local.Origin);
                yield return 1.0 / 30.0;
            }
            yield return 0.1;
            int slots = _row?.Slots.Count(s => s.Ok) ?? 0;
            HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = _scriptMouse ?? default });
            while (_rowQueue.Count > 0) yield return 0.05;
            yield return 3.0;
            GD.Print($"MESSUNG-DACH reihe: vorschau frei {slots}, dach A {r0} → {(_pieces.Contains(ra) ? ra.Thatch.Shingles.Count : 0)} bündel, lose bündel {_pieces.Count(p => p.IsLeaves && p.Thatch == null)}");
        }
        StepDone("reihe", true);

        // Sturm: Dach A ohne, Dach B mit Beschwerung
        int sa0 = ra != null && _pieces.Contains(ra) ? ra.Thatch!.Shingles.Count : 0, sb0 = rb != null && _pieces.Contains(rb) ? rb.Thatch!.Shingles.Count : 0;
        _torn = 0;
        _windBtn.ButtonPressed = true;
        int stage = -1;
        while (_blowing)
        {
            yield return 0.1;
            if (_windStage != stage && _windStage >= 0)
            {
                stage = _windStage;
                GD.Print($"MESSUNG-DACH {Wind.Stages[stage].Name}: dach A {(ra != null && _pieces.Contains(ra) ? ra.Thatch!.Shingles.Count : 0)}, dach B {(rb != null && _pieces.Contains(rb) ? rb.Thatch!.Shingles.Count : 0)}, abgerissen {_torn}");
            }
        }
        var (gone, moved, tilted, of) = LastWindResult;
        GD.Print($"MESSUNG-DACH sturm: dach A (ohne) {sa0} → {(ra != null && _pieces.Contains(ra) ? ra.Thatch!.Shingles.Count : 0)}, dach B (beschwert) {sb0} → {(rb != null && _pieces.Contains(rb) ? rb.Thatch!.Shingles.Count : 0)}, abgerissen {_torn}, weggeweht {gone}, verschoben {moved} von {of}; bett {(rbed != null && _pieces.Contains(rbed) ? rbed.Thatch!.Shingles.Count : 0)} bündel");
        StepDone("sturm", true);
        yield return 6.0;
        GD.Print($"MESSUNG-DACH danach: schlafen {_pieces.Count(Asleep)}/{_pieces.Count}, körper {_pieces.Count}, bündel {LeafCount()}");
        StepDone("ruhe");
    }
}
