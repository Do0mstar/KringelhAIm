using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf des Mausrads im Baumodus ("-- --bauphysik=rad"), mit echten Mausereignissen: heben und senken, zoomen
/// mit rechter Taste ohne Klick, Tiefe eines steckenden Asts, leere Hand, Einrasten und Vorschau der Querverbindung.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> TurnWheel(int notches, bool up)
    {
        for (int i = 0; i < notches; i++) { MouseEvent(up ? MouseButton.WheelUp : MouseButton.WheelDown, true); yield return 0.05; }
    }

    /// <summary>Rechte Taste drücken, Rad drehen, loslassen; die Maus steht dabei still.</summary>
    private IEnumerable<double> ZoomHeld(int notches, bool up)
    {
        MouseEvent(MouseButton.Right, true);
        yield return 0.05;
        foreach (var d in TurnWheel(notches, up)) yield return d;
        MouseEvent(MouseButton.Right, false);
        yield return Gerüst.DigTime + 0.4;
    }

    private IEnumerable<double> RadScript()
    {
        const string name = "MESSUNG-RAD";
        _bpLiftMode.ButtonPressed = true; // so, wie man spielt
        foreach (var d in TakeByMouse("ast", 0.42f)) yield return d;
        if (_held is not { } a) { GD.Print($"{name} FEHLER: nichts in der hand"); yield break; }
        float Low() => LowestY(a) - FloorLift; // unteres Ende über dem Boden
        foreach (var d in Move(Vector3.Zero, 1.0f)) yield return d;
        yield return 2.5;

        // 1. heben: sofort, und es bleibt oben, auch nach dem Schieben
        var (hand, low, size) = (_handY, Low(), _cam.Size);
        MouseEvent(MouseButton.WheelUp, true);
        yield return 0.05;
        GD.Print($"{name} eine raste, nach 0,05 s: hand +{(_handY - hand) * 100:0} cm");
        foreach (var d in TurnWheel(4, true)) yield return d;
        yield return 0.4;
        GD.Print($"{name} fünf rasten hoch, nach 0,4 s: hand +{(_handY - hand) * 100:0} cm, teil +{(Low() - low) * 100:0} cm, bildhöhe {size:0.00} → {_cam.Size:0.00}, anzeige {(_heightLabel.Visible ? _heightLabel.Text : "-")}");
        StepDone("angehoben", true);
        yield return 3.0;
        GD.Print($"{name} 3 s später: hand +{(_handY - hand) * 100:0} cm, teil +{(Low() - low) * 100:0} cm");
        var there = _scriptMouse ?? default;
        foreach (var d in Glide(there + new Vector2(120, 0), 0.5f, MouseButtonMask.Left)) yield return d;
        foreach (var d in Glide(there, 0.5f, MouseButtonMask.Left)) yield return d;
        yield return 1.5;
        GD.Print($"{name} hin und her geschoben: hand +{(_handY - hand) * 100:0} cm, teil +{(Low() - low) * 100:0} cm");

        // 2. rechte Taste und Rad: zoomt, gräbt nicht ein, Teil bleibt
        foreach (var d in TurnWheel(5, false)) yield return d;
        yield return 2.0;
        GD.Print($"{name} vor dem zoomen: vorschau {(_spaceLabel.Visible ? _spaceLabel.Text : "-")}, hindernis {DigProblem(a, out _, out _, out _, out _) ?? "keins"}, unteres ende {Low():0.00} m");
        hand = _handY; size = _cam.Size;
        var at = a.Body.GlobalPosition;
        foreach (var d in ZoomHeld(4, true)) yield return d;
        GD.Print($"{name} rechts + rad: bildhöhe {size:0.00} → {_cam.Size:0.00}, hand {(_handY - hand) * 100:0.0} cm, teil {(a.Body.GlobalPosition - at).Length() * 100:0.0} cm verrückt, steckt {a.Stuck}, gehalten {_held == a}, vorschau {(_spaceLabel.Visible ? _spaceLabel.Text : "-")}");
        // zoomen und drehen in einem Druck, in beiden Reihenfolgen
        float yaw = _rig.Yaw; size = _cam.Size;
        MouseEvent(MouseButton.Right, true);
        yield return 0.05;
        foreach (var d in TurnWheel(2, false)) yield return d;
        for (int i = 0; i < 10; i++)
        {
            GetViewport().PushInput(new InputEventMouseMotion { Relative = new Vector2(8, 0), Position = _scriptMouse ?? default, GlobalPosition = _scriptMouse ?? default }, true);
            yield return 1.0 / 60.0;
        }
        foreach (var d in TurnWheel(2, false)) yield return d;
        MouseEvent(MouseButton.Right, false);
        yield return Gerüst.DigTime + 0.4;
        GD.Print($"{name} zoomen, drehen, zoomen in einem druck: gedreht {_rig.Yaw - yaw:0}°, bildhöhe {size:0.00} → {_cam.Size:0.00}, steckt {a.Stuck}, hand {(_handY - hand) * 100:0.0} cm");
        // der nächste kurze Rechtsklick zählt wieder
        foreach (var d in ShortClick(Vector2.Zero)) yield return d;
        float depth = a.Depth;
        foreach (var d in TurnWheel(2, false)) yield return d;
        GD.Print($"{name} kurzer rechtsklick danach: steckt {a.Stuck}, zwei rasten tiefer {depth * 100:0} → {a.Depth * 100:0} cm");
        foreach (var d in ZoomHeld(2, false)) yield return d;
        GD.Print($"{name} steckend rechts + rad: tiefe {a.Depth * 100:0} cm, steckt {a.Stuck}");
        foreach (var d in TurnWheel(10, true)) yield return d;
        GD.Print($"{name} zehn rasten hoch: steckt {a.Stuck}, gehalten {_held == a}");
        yield return 1.0;

        // 3. senken bis zum Aufliegen, danach wirkt die erste Raste hoch wieder
        foreach (var d in TurnWheel(12, false)) yield return d;
        yield return 1.5;
        float rest = Low();
        MouseEvent(MouseButton.WheelUp, true);
        yield return 1.0;
        GD.Print($"{name} zwölf rasten tiefer: unteres ende {rest * 100:0} cm über dem boden, danach eine raste hoch {Low() * 100:0} cm");
        MouseEvent(MouseButton.WheelDown, true);
        yield return 1.0;

        MouseEvent(MouseButton.Left, false);
        yield return 0.3;

        // 4. leere Hand: Rad zoomt; rechts + Rad auf einem leeren Feld nimmt es nicht weg
        ResetPieces();
        FrameArea();
        yield return 0.2;
        size = _cam.Size;
        _scriptMouse = ScreenOf(new Vector3(0, 0, 0.3f));
        foreach (var d in TurnWheel(3, true)) yield return d;
        GD.Print($"{name} leere hand, rad: bildhöhe {size:0.00} → {_cam.Size:0.00}");
        if (NeighborsOf(_bpField).Where(x => AddProblem(x) == null).Select(x => (int?)x).FirstOrDefault() is { } extra)
        {
            AddField(extra);
            FrameArea();
            _scriptMouse = ScreenOf(_fieldAt[extra]);
            yield return 0.2;
            size = _cam.Size;
            foreach (var d in ZoomHeld(1, true)) yield return d;
            GD.Print($"{name} leere hand, rechts + rad auf dem feld: bildhöhe {size:0.00} → {_cam.Size:0.00}, feld noch da {_fieldAt.ContainsKey(extra)}");
            RemoveField(extra);
        }
        FrameArea();
        yield return 0.2;

        // 5. Einrasten und Vorschau
        var posts = StandPosts();
        yield return 1.0;
        Vector2 On(Piece p, float up) => ScreenOf(At(p, new Vector3(-p.Length / 2f + p.Depth + up, 0, 0)) - PhysOrigin);
        foreach (var d in TakeByMouse("stock", 0f)) yield return d;
        foreach (var d in Glide(On(posts[0], 0.9f), 0.8f, MouseButtonMask.Left)) yield return d;
        size = _cam.Size;
        float start = _span?.Start.At.Y ?? 0f;
        foreach (var d in TurnWheel(3, true)) yield return d;
        GD.Print($"{name} eingerastet: noch eingerastet {_span != null}, stelle {((_span?.Start.At.Y ?? 0f) - start) * 100:0.0} cm verrückt, bildhöhe {size:0.00} → {_cam.Size:0.00}");
        foreach (var d in ZoomHeld(1, true)) yield return d;
        GD.Print($"{name} eingerastet, rechts + rad: noch eingerastet {_span is { Fixed: false }}, bindungen {_lashings.Count}, bildhöhe {_cam.Size:0.00}");
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        size = _cam.Size;
        foreach (var d in TurnWheel(2, false)) yield return d;
        float mid = _cam.Size;
        foreach (var d in ZoomHeld(1, true)) yield return d;
        GD.Print($"{name} vorschau: rad {size:0.00} → {mid:0.00}, rechts + rad → {_cam.Size:0.00}, vorschau noch offen {_span is { Fixed: true }}");
        foreach (var d in ShortClick(Vector2.Zero)) yield return d;
        GD.Print($"{name} vorschau, kurzer rechtsklick: vorschau weg {_span == null}");
        _scriptMouse = null;
        StepDone("fertig");
    }
}
