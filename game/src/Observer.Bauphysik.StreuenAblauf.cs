using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf fürs Streuen ("-- --bauphysik=streuen") mit echten Mausereignissen: Kachel anklicken, ein Dach auf
/// schrägen Sparren decken (mit einer breiten Lücke), Regenprobe, dünn streuen, daraus ein Bett machen, wegnehmen, Strg+Z,
/// zoomen und drehen mit Pinsel, ein Bündel herausziehen, Sturm. 1 hält beim Streuen an, 2 fertiges Dach,
/// 3 dünn gestreut, 4 Bett, 5 Sturm.
/// Mit "streuen:N:krumm" liegen lose, krumme Äste als Sparren auf zwei Balken, mit "streuen:N:nah" geht
/// die Kamera an den Haltepunkten nah heran.
/// </summary>
public partial class Observer
{
    private void PlayKey(Key key, bool ctrl = false)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = key, Pressed = true, CtrlPressed = ctrl }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = key, Pressed = false, CtrlPressed = ctrl }, true);
    }

    private IEnumerable<double> StreuenScript()
    {
        const string name = "MESSUNG-STREUEN";
        bool crooked = _bpScriptArg == "krumm";
        IEnumerable<double> Shot(string label, Vector3 at)
        {
            var (size, pos) = (_cam.Size, _rig.Position);
            if (_bpScriptArg == "nah") { _rig.MinSize = 0.5f; _rig.SetView(_bpWorld + at / Meters, 1.1f, _rig.Yaw, _rig.Tilt); yield return 0.3; }
            StepDone(label, true);
            yield return 0.05; // hier hält der Ablauf an, noch in dieser Sicht
            if (_bpScriptArg == "nah") { _rig.SetView(pos, size, _rig.Yaw, _rig.Tilt); yield return 0.3; }
        }
        foreach (var f in NeighborsOf(_bpField).ToList()) if (AddProblem(f) == null) AddField(f);
        ShowWholeBuild();
        yield return 1.5;
        var side = Flat(_cam.GlobalBasis.X).Normalized();
        var toCam = Flat(_cam.GlobalBasis.Z).Normalized();
        Vector3 At(float s, float y, float d) => side * s + Vector3.Up * y + toCam * d;
        float slope = Mathf.DegToRad(30f);
        var down = (toCam * Mathf.Cos(slope) + Vector3.Down * Mathf.Sin(slope)).Normalized();
        var n = down.Cross(side).Normalized();
        var along = new Basis(down, n, down.Cross(n)).Orthonormalized();
        var mid = At(-0.6f, 1.15f, -0.6f);
        // Sparren alle 50 cm, dann 1,1 m Lücke, dann noch zwei
        var across = new[] { -1.0f, -0.5f, 0f, 0.5f, 1.6f, 2.1f };
        var rafters = new List<Piece>();
        if (crooked)
            foreach (float u in new[] { -0.7f, 0.7f })
            {
                var beam = MakeStraight(3.8f, 0.05f, 11);
                AddFixed(beam, new Transform3D(new Basis(side, n, side.Cross(n)).Orthonormalized(), mid + down * u - n * 0.1f + side * 0.55f));
            }
        foreach (float s in across)
        {
            var r = crooked ? MakeBranch(new System.Random(90 + (int)(s * 10))) : MakeStraight(1.9f, 0.04f, 60 + (int)(s * 10));
            AddFixed(r, new Transform3D(along, mid + side * s), freeze: !crooked);
            rafters.Add(r);
        }
        yield return crooked ? 5.0 : 0.5;
        var before = rafters.ToDictionary(r => r, LocalOf);
        Vector2 OnRoof(float s, float u) => ScreenOf(mid + side * s + down * u + n * 0.06f);
        string Sheets(bool roof) => string.Join(" + ", _pieces.Where(p => p.Thatch != null && LocalOf(p).Y > 0.4f == roof).Select(p => $"{p.Thatch!.Shingles.Count}"));

        string Fills(bool roof) => string.Join(" + ", _pieces.Where(p => p.Thatch != null && LocalOf(p).Y > 0.4f == roof).Select(p => $"{p.Thatch!.Shingles.Min(s => s.Fill):0.0}/{p.Thatch.Shingles.Average(s => s.Fill):0.0}/{p.Thatch.Shingles.Max(s => s.Fill):0.0}"));

        // 1. Kachel anklicken: Pinsel
        IEnumerable<double> ClickKit()
        {
            MouseTo(_kit.First(s => s.Art.Id == "blaetter").Box.GetGlobalRect().GetCenter());
            yield return 0.1;
            MouseEvent(MouseButton.Left, true);
            yield return 0.05;
            MouseEvent(MouseButton.Left, false);
            yield return 0.1;
        }
        foreach (var d in ClickKit()) yield return d;
        GD.Print($"{name} klick auf die kachel: pinsel {_leafBrush}, in der hand {_held != null}");

        // 2. Dach decken: Zeilen von unten nach oben
        ProfReset();
        _prof = true;
        double phys = 0, worst = 0; int frames = 0;
        void Watch() { double ms = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0; phys += ms; worst = System.Math.Max(worst, ms); frames++; }
        MouseTo(OnRoof(-1.0f, 0.7f));
        yield return 0.1;
        var ring = AimLeaves(_scriptMouse!.Value).Goal;
        MouseEvent(MouseButton.Left, true);
        bool right = true;
        int row = 0;
        double roofTime = Now;
        for (int pass = 0; pass < 2; pass++)
        for (float u = 0.75f; u >= -0.8f; u -= 0.22f, right = !right)
        {
            foreach (var d in Glide(OnRoof(right ? 0.5f : -1.0f, u), 0.7f, MouseButtonMask.Left)) { Watch(); yield return d; }
            foreach (var d in Glide(OnRoof(right ? 0.5f : -1.0f, u - 0.22f), 0.08f, MouseButtonMask.Left)) yield return d;
            if (++row == 11) StepDone("beim streuen", true);
        }
        roofTime = Now - roofTime;
        MouseEvent(MouseButton.Left, false);
        _prof = false;
        string prof = ProfReport();
        GD.Print($"{name} dach: {roofTime:0.0} s gestreut, lagen {Fills(true)}, ring {ring}, flächen (haufen) oben {Sheets(true)}, unten {Sheets(false)}, physik beim streuen mittel {phys / System.Math.Max(1, frames):0.00} ms, größte {worst:0.00} ms");
        GD.Print($"{name} anteile beim streuen: {prof}");
        float y0 = _pieces.Where(p => p.Thatch != null).Select(p => LocalOf(p).Y).DefaultIfEmpty(0).Max();
        float top = 0;
        for (int i = 0; i < 40; i++) { yield return 0.05; top = Mathf.Max(top, _pieces.Where(p => p.Thatch != null).Select(p => p.Body.LinearVelocity.Length()).DefaultIfEmpty(0).Max()); }
        GD.Print($"{name} nach dem loslassen: gesetzt um {(y0 - _pieces.Where(p => p.Thatch != null).Select(p => LocalOf(p).Y).DefaultIfEmpty(0).Max()) * 100:0.0} cm, höchstes tempo {top:0.00} m/s, schlafen {_pieces.Count(Asleep)}/{_pieces.Count}, sparren verrückt bis {before.Max(kv => LocalOf(kv.Key).DistanceTo(kv.Value)) * 100:0.0} cm");

        // 3. Strich über die breite Lücke: dort fällt es zu Boden, drüben trägt es wieder
        int up0 = _pieces.Where(p => p.Thatch != null && LocalOf(p).Y > 0.4f).Sum(p => p.Thatch!.Shingles.Count);
        MouseTo(OnRoof(0.3f, 0.2f));
        MouseEvent(MouseButton.Left, true);
        yield return 0.05;
        foreach (var d in Glide(OnRoof(1.05f, 0.2f), 0.6f, MouseButtonMask.Left)) yield return d;
        var gap = AimLeaves(_scriptMouse!.Value).Goal;
        foreach (var d in Glide(OnRoof(2.1f, 0.2f), 0.8f, MouseButtonMask.Left)) yield return d;
        MouseEvent(MouseButton.Left, false);
        yield return 2.0;
        var hang = _pieces.Where(p => p.Thatch != null && LocalOf(p).Y > 0.4f).SelectMany(p => p.Thatch!.Shingles.Select(s => (p.Body.GlobalTransform * s.Local.Origin - PhysOrigin - mid).Dot(side))).Where(s => s > 0.75f && s < 1.35f).Count();
        GD.Print($"{name} lücke: ring {gap}, oben {up0} → {Sheets(true)}, am boden {Sheets(false)}, bündel in der lücke hängend {hang}");
        PlayKey(Key.Z, true);
        yield return 0.5;
        GD.Print($"{name} strg+z: oben {Sheets(true)}, am boden {Sheets(false)}");
        MouseTo(OnRoof(3.2f, 1.4f));
        yield return 0.5;
        foreach (var d in Shot("dach fertig", mid)) yield return d;

        // 4. Regen unter dem Dach
        _rainBtn.ButtonPressed = true;
        yield return 5.0;
        Vector2 Lo(Vector3 a, Vector3 b) => new(Mathf.Min(a.X, b.X), Mathf.Min(a.Z, b.Z));
        Vector2 Hi(Vector3 a, Vector3 b) => new(Mathf.Max(a.X, b.X), Mathf.Max(a.Z, b.Z));
        var under = Flat(mid) - side * 0.25f;
        GD.Print($"{name} regen 5 s: nass unter dem dach {WetShare(Lo(under - side * 0.4f - toCam * 0.3f, under + side * 0.4f + toCam * 0.3f), Hi(under - side * 0.4f - toCam * 0.3f, under + side * 0.4f + toCam * 0.3f)) * 100:0} %, überall {WetShare(new Vector2(-9, -9), new Vector2(9, 9)) * 100:0} %");
        _rainBtn.ButtonPressed = false;

        // 5. Am Boden: einmal dünn darüber, dann hin und her, bis es ein Bett ist
        var bed = At(-0.4f, 0, 1.5f);
        Vector2 OnBed(float s, float d) => ScreenOf(bed + side * s + toCam * d);
        IEnumerable<double> OverBed(float time)
        {
            bool there = true;
            for (float d0 = -0.3f; d0 <= 0.31f; d0 += 0.2f, there = !there)
            {
                foreach (var d in Glide(OnBed(there ? 0.55f : -0.55f, d0), time, MouseButtonMask.Left)) yield return d;
                foreach (var d in Glide(OnBed(there ? 0.55f : -0.55f, d0 + 0.2f), 0.06f, MouseButtonMask.Left)) yield return d;
            }
        }
        MouseTo(OnBed(-0.55f, -0.3f));
        yield return 0.1;
        ring = AimLeaves(_scriptMouse!.Value).Goal;
        MouseEvent(MouseButton.Left, true);
        yield return 0.05;
        double strewn = Now, thin = 0;
        foreach (var d in OverBed(0.35f)) yield return d;
        thin = Now - strewn;
        MouseEvent(MouseButton.Left, false);
        yield return 1.5;
        GD.Print($"{name} dünn: {thin:0.0} s gestreut, lagen {Fills(false)}, erkannt {_spots.Count}, hinweis {string.Join(" | ", _spotHints.Select(h => h.Text))}");
        foreach (var d in Shot("dünn", bed)) yield return d;
        MouseTo(OnBed(-0.55f, -0.3f));
        MouseEvent(MouseButton.Left, true);
        double first = -1, from = Now;
        while (Now - from < 18 && (first < 0 || Now - from - first < 1.0))
            foreach (var d in OverBed(0.5f))
            {
                if (first < 0 && _spots.Any(s => s.Kind == SpotKind.Bed)) first = Now - from;
                yield return d;
            }
        MouseEvent(MouseButton.Left, false);
        GD.Print($"{name} bett erkannt nach {(first < 0 ? "–" : $"{thin + first:0.0}")} s streuen, gestreut {thin + Now - from:0.0} s, lagen {Fills(false)}");
        yield return 4.0;
        var sheet = _pieces.Where(p => p.Thatch != null && LocalOf(p).Y < 0.4f).OrderByDescending(p => p.Thatch!.Shingles.Count).FirstOrDefault();
        var parts = CraftParts();
        GD.Print($"{name} bett: ring {ring}, flächen {Sheets(false)}, neigung {(sheet == null ? 0 : Mathf.RadToDeg(sheet.Body.GlobalBasis.Y.AngleTo(Vector3.Up))):0.0}°, teile {_pieces.Count}, blätter für die simulation {parts.Count(p => p.Kind == CraftKind.Leaves)} von {LeafCount()}; erkannt: {string.Join(" | ", _spots.Select(Plaetze.Describe))}");
        foreach (var d in Shot("bett", bed)) yield return d;

        // 6. Umschalt + rechts ziehen: ein Streifen Laub weg; die Sicht dreht dabei nicht
        string leaves0 = $"{LeafCount()} haufen, lagen {Fills(false)}";
        float yaw = _rig.Yaw;
        MouseTo(OnBed(-0.7f, 0.25f));
        var at0 = _scriptMouse ?? default;
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, ShiftPressed = true, Position = at0, GlobalPosition = at0, ButtonMask = MouseButtonMask.Right }, true);
        yield return 0.1;
        foreach (var d in Glide(OnBed(0.0f, 0.25f), 0.4f, MouseButtonMask.Right)) yield return d;
        MouseEvent(MouseButton.Right, false);
        yield return 0.3;
        GD.Print($"{name} wegnehmen: {leaves0} → {LeafCount()}, {Fills(false)}, gedreht {_rig.Yaw - yaw:0.0}°, pinsel noch da {_leafBrush}");

        // 7. Rad zoomt, rechts ziehen dreht, beides ohne den Pinsel wegzulegen; kurzer Rechtsklick ins Leere legt ihn weg
        float size = _cam.Size;
        int leaves1 = LeafCount();
        foreach (var d in TurnWheel(2, true)) yield return d;
        float z1 = _cam.Size;
        foreach (var d in ZoomHeld(2, false)) yield return d;
        bool still = _leafBrush;
        foreach (var d in DragRight(new Vector2(60, 0), 10)) yield return d;
        GD.Print($"{name} sicht mit pinsel: rad {size:0.00} → {z1:0.00}, rechts + rad → {_cam.Size:0.00} (pinsel {still}), rechts ziehen {_rig.Yaw - yaw:0}° (pinsel {_leafBrush}), bündel {leaves1} → {LeafCount()}");
        MouseTo(ScreenOf(At(1.9f, 0, 1.6f)));
        yield return 0.1;
        MouseEvent(MouseButton.Right, true);
        yield return 0.05;
        MouseEvent(MouseButton.Right, false);
        yield return 0.2;
        bool away = !_leafBrush;
        foreach (var d in ClickKit()) yield return d;
        bool on = _leafBrush;
        PlayKey(Key.Escape);
        yield return 0.1;
        bool esc = !_leafBrush && BauPhysikAktiv && _finishAt < 0;
        foreach (var d in ClickKit()) yield return d;
        foreach (var d in ClickKit()) yield return d;
        GD.Print($"{name} weglegen: rechtsklick ins leere {away}, kachel nimmt wieder {on}, esc {esc}, kachel zweimal {!_leafBrush}");
        foreach (var d in TakeByMouse("blaetter", 0f)) yield return d;
        GD.Print($"{name} kachel herausziehen: bündel in der hand {_held is { IsLeaves: true, Thatch: null }}, pinsel {_leafBrush}");
        foreach (var d in Move(At(2.2f, 0, 1.3f), 0.6f)) yield return d;
        MouseEvent(MouseButton.Left, false);
        yield return 3.0;

        // 8. Ruhe messen, dann Sturm: ohne Beschwerung fliegt das Dach davon
        ProfReset();
        _prof = true;
        phys = worst = 0; frames = 0;
        for (int i = 0; i < 30; i++) { yield return 0.1; Watch(); }
        _prof = false;
        GD.Print($"{name} ruhe mit fertigem dach: physik mittel {phys / frames:0.00} ms, größte {worst:0.00} ms, schlafen {_pieces.Count(Asleep)}/{_pieces.Count}; {ProfReport()}");
        string calm = Sheets(true);
        _torn = 0;
        _windBtn.ButtonPressed = true;
        yield return 1.0;
        while (_blowing) yield return 0.1;
        GD.Print($"{name} sturm: dach {calm} → {Sheets(true)}, abgerissen {_torn}");
        StepDone("sturm");
    }
}
