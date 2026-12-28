using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf der Kamera im Baumodus ("-- --bauphysik=kamera"). Die Maustasten laufen durch die ganze Eingabe des
/// Spiels: mit einem Ast in der Hand drehen, zoomen, verschieben und mit D schwenken (Teil bleibt stehen, Punkt bleibt unter
/// dem Zeiger), kurzer Rechtsklick gegen Ziehen an einem Randfeld, Taste F, zurück ins normale Spiel.
/// "kamera:1" hält flach an, "kamera:2" steil.
/// </summary>
public partial class Observer
{
    private MouseButtonMask _playedDown; // welche gespielten Tasten unten sind

    /// <summary>
    /// Maustaste drücken oder loslassen, wie eine echte Maus: mit den Tasten, die gerade unten sind. Eine Radraste (pressed)
    /// kommt immer mit ihrem Loslassen; fehlt es, stürzt Godot 4.4 beim Rad mit festgehaltenem Baukastenfeld ab.
    /// </summary>
    private void MouseEvent(MouseButton b, bool pressed)
    {
        var at = _scriptMouse ?? default;
        bool wheel = b is MouseButton.WheelUp or MouseButton.WheelDown;
        var bit = b switch { MouseButton.Left => MouseButtonMask.Left, MouseButton.Right => MouseButtonMask.Right, MouseButton.Middle => MouseButtonMask.Middle, _ => default(MouseButtonMask) };
        _playedDown = pressed ? _playedDown | bit : _playedDown & ~bit;
        void Send(bool down) => GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = b, Pressed = down, Position = at, GlobalPosition = at, ButtonMask = _playedDown, Factor = wheel ? 1f : 0f }, true);
        Send(pressed);
        if (wheel && pressed) Send(false);
    }

    /// <summary>Zieht mit der rechten Taste; der gespielte Zeiger bleibt dabei stehen, wie der eingefangene echte.</summary>
    private IEnumerable<double> DragRight(Vector2 by, int steps)
    {
        MouseEvent(MouseButton.Right, true);
        yield return 0.05;
        for (int i = 0; i < steps; i++)
        {
            var at = _scriptMouse ?? default;
            GetViewport().PushInput(new InputEventMouseMotion { Relative = by / steps, Position = at, GlobalPosition = at }, true);
            yield return 1.0 / 60.0;
        }
        MouseEvent(MouseButton.Right, false);
        yield return 0.3;
    }

    private IEnumerable<double> KameraScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        foreach (var d in Take("ast", 0.4f)) yield return d;
        var a = _taken;
        foreach (var d in Move(new Vector3(0, 0, 0), 1.0f)) yield return d;
        yield return 2.0;
        var hand0 = _hand;
        var piece0 = a.Body.GlobalPosition;
        // Anker: was liegt unter dem Zeiger, und wo im Bild liegt es nachher?
        Vector3 anchor = default;
        void Mark() { hand0 = _hand; piece0 = a.Body.GlobalPosition; anchor = PointAt(_scriptMouse ?? default); }
        float Off(Vector3 world) => _cam.UnprojectPosition(world).DistanceTo(_scriptMouse ?? default);
        void Report(string name) => GD.Print($"MESSUNG-KAMERA {name}: neigung {_rig.Tilt:0}°, winkel {_rig.Yaw:0}°, bildhöhe {_cam.Size:0.00}, "
            + $"hand verrückt {(_hand - hand0).Length() * 100:0.0} cm, ast verrückt {(a.Body.GlobalPosition - piece0).Length() * 100:0.0} cm, "
            + $"punkt neben dem zeiger {Off(anchor):0.0} px, hand neben dem zeiger {Off(WorldOf(_hand)):0.0} px");
        Mark(); Report("anfang");
        // zum Vergleich gleich lange stillhalten: so weit pendelt der Ast ohnehin
        yield return 1.1;
        Report("still gehalten");
        Mark();
        foreach (var d in DragRight(new Vector2(300, 150), 40)) yield return d;
        Report("rechts gezogen");
        Mark();
        foreach (var d in DragRight(new Vector2(0, -400), 30)) yield return d;
        Report("flach");
        StepDone("flach", true);
        yield return 0.01;
        Mark();
        foreach (var d in DragRight(new Vector2(-200, 500), 40)) yield return d;
        Report("steil");
        StepDone("steil", true);
        yield return 0.01;
        foreach (var d in DragRight(new Vector2(0, (-_rig.Pitch - _rig.Tilt) / _rig.DragDegPerPixel), 30)) yield return d;
        // rechte Taste und Rad mit Teil in der Hand
        MouseEvent(MouseButton.Right, true);
        yield return 0.05;
        Mark();
        for (int i = 0; i < 6; i++) { MouseEvent(MouseButton.WheelUp, true); yield return 0.05; }
        yield return 0.2;
        Report("halten, 6 rasten hinein");
        Mark();
        for (int i = 0; i < 9; i++) { MouseEvent(MouseButton.WheelDown, true); yield return 0.05; }
        yield return 0.2;
        Report("halten, 9 rasten heraus");
        MouseEvent(MouseButton.Right, false);
        yield return 0.1;
        // mittlere Taste mit Teil in der Hand
        Mark();
        MouseEvent(MouseButton.Middle, true);
        yield return 0.05;
        for (int i = 0; i < 20; i++) { _scriptMouse += new Vector2(8, -4); yield return 1.0 / 60.0; }
        MouseEvent(MouseButton.Middle, false);
        yield return 0.3;
        Report("halten, mitte gezogen");
        // schwenken mit D: das Teil geht mit
        Mark();
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.D, PhysicalKeycode = Key.D, Pressed = true });
        yield return 0.3;
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.D, PhysicalKeycode = Key.D, Pressed = false });
        yield return 0.3;
        Report("halten, D gedrückt");
        // tragen: Teil läuft unter dem Zeiger mit, auch weiter hinten im Bild
        Mark();
        foreach (var by in new[] { new Vector2(150, 0), new Vector2(0, -150), new Vector2(-150, 150) })
        {
            for (int i = 0; i < 20; i++) { _scriptMouse += by / 20f; yield return 1.0 / 60.0; }
            yield return 0.2;
            Report($"tragen um ({by.X:0}, {by.Y:0}) px");
        }
        ScriptButton(MouseButton.Left, false);
        yield return 1.5;

        // leere Hand: zoomen und verschieben am Boden
        FrameArea();
        yield return 0.1;
        _scriptMouse = ScreenOf(new Vector3(1.0f, 0, -0.8f));
        yield return 0.1;
        Mark();
        for (int i = 0; i < 5; i++) { MouseEvent(MouseButton.WheelUp, true); yield return 0.05; }
        yield return 0.1;
        Report("leer, 5 rasten hinein");
        Mark();
        MouseEvent(MouseButton.Middle, true);
        yield return 0.05;
        for (int i = 0; i < 20; i++) { _scriptMouse += new Vector2(-10, 5); yield return 1.0 / 60.0; }
        MouseEvent(MouseButton.Middle, false);
        yield return 0.1;
        Report("leer, mitte gezogen");

        // kurzer Rechtsklick gegen Ziehen: an einem dazugenommenen leeren Feld
        ResetPieces();
        if (NeighborsOf(_bpField).Where(x => AddProblem(x) == null).Select(x => (int?)x).FirstOrDefault() is { } extra)
        {
            float before = _cam.Size;
            var posBefore = _rig.Position;
            AddField(extra);
            GD.Print($"MESSUNG-KAMERA feld dazu: sicht bewegt {(_rig.Position - posBefore).Length():0.000}, bildhöhe {before:0.00} → {_cam.Size:0.00}");
            FrameArea();
            _scriptMouse = ScreenOf(_fieldAt[extra]);
            yield return 0.2;
            float yaw = _rig.Yaw;
            foreach (var d in DragRight(new Vector2(80, 0), 10)) yield return d;
            GD.Print($"MESSUNG-KAMERA rechts ziehen über dem feld: gedreht {_rig.Yaw - yaw:0}°, feld noch da {_fieldAt.ContainsKey(extra)}");
            _scriptMouse = ScreenOf(_fieldAt[extra]);
            yield return 0.2;
            yaw = _rig.Yaw;
            foreach (var d in DragRight(new Vector2(3, 1), 2)) yield return d;
            GD.Print($"MESSUNG-KAMERA kurzer rechtsklick auf das feld: gedreht {_rig.Yaw - yaw:0}°, feld noch da {_fieldAt.ContainsKey(extra)}");
        }
        // Taste F: von weit weg zurück auf den ganzen Bau
        for (int i = 0; i < 12; i++) { MouseEvent(MouseButton.WheelDown, true); yield return 0.02; }
        foreach (var d in DragRight(new Vector2(50, 200), 10)) yield return d;
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F, Pressed = true });
        yield return 0.05;
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F, Pressed = false });
        yield return 1.5;
        var (focus, size) = AreaView();
        GD.Print($"MESSUNG-KAMERA taste f: neigung {_rig.Tilt:0}°, bildhöhe {_cam.Size:0.00} (gewohnt {size:0.00}), {(_rig.Position - focus).Length():0.00} neben der gewohnten sicht");
        StopBauPhysik();
        yield return 0.5;
        GD.Print($"MESSUNG-KAMERA nach dem baumodus: perspektive {_rig.Perspective}, neigung {_rig.Tilt:0}°, bildhöhe {_cam.Size:0.00}, höhe des blickpunkts über dem feld {_rig.Position.Y - _bpWorld.Y:0.00}");
        // normales Spiel: Zoom zum Zeiger
        _scriptMouse = GetViewport().GetVisibleRect().Size * new Vector2(0.7f, 0.4f);
        yield return 0.1;
        anchor = PointAt(_scriptMouse.Value);
        for (int i = 0; i < 5; i++) { MouseEvent(MouseButton.WheelDown, true); yield return 0.05; }
        yield return 0.1;
        GD.Print($"MESSUNG-KAMERA normales spiel, 5 rasten heraus: punkt neben dem zeiger {Off(anchor):0.0} px, bildhöhe {_cam.Size:0.00}");
        _scriptMouse = null;
    }
}
