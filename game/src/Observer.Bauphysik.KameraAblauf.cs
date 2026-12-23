using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf der freien Kamera ("-- --bauphysik=kamera"): Ast halten, mit der mittleren Taste drehen und neigen
/// (flach und steil), dabei bleibt die Hand stehen; Q, Doppelklick zurück. "kamera:1" hält flach an, "kamera:2" steil.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> KameraScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        foreach (var d in Take("ast", 0.4f)) yield return d;
        var a = _taken;
        foreach (var d in Move(new Vector3(0, 0, 0), 1.0f)) yield return d;
        yield return 1.0;
        var pivotScreen = _cam.UnprojectPosition(_bpWorld);
        var hand0 = _hand;
        var piece0 = a.Body.GlobalPosition;
        IEnumerable<double> Drag(Vector2 by, int steps)
        {
            _rig._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Middle, Pressed = true });
            for (int i = 0; i < steps; i++)
            {
                _rig._UnhandledInput(new InputEventMouseMotion { Relative = by / steps });
                yield return 1.0 / 60.0;
            }
            _rig._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Middle, Pressed = false });
            yield return 0.3;
        }
        string State(string name) =>
            $"MESSUNG-KAMERA {name}: neigung {_rig.Tilt:0}°, winkel {_rig.Yaw:0}°, hand verrückt {(_hand - hand0).Length() * 100:0.0} cm, ast verrückt {(a.Body.GlobalPosition - piece0).Length() * 100:0.0} cm, baumitte im bild {(_cam.UnprojectPosition(_bpWorld) - pivotScreen).Length():0} px, hand endlich {float.IsFinite(_hand.X) && float.IsFinite(_hand.Z)}, rig {_rig.Position}, baumitte {_bpWorld}, abstand baumitte zur sichtachse {((_bpWorld - _cam.GlobalPosition) - (-_cam.GlobalBasis.Z) * (_bpWorld - _cam.GlobalPosition).Dot(-_cam.GlobalBasis.Z)).Length():0.00}";
        yield return 1.0;
        GD.Print(State("ohne drehen 1 s"));
        foreach (var d in Drag(new Vector2(300, 150), 40)) yield return d;
        GD.Print(State("gedreht und geneigt"));
        foreach (var d in Drag(new Vector2(0, -400), 30)) yield return d;
        GD.Print(State("flach"));
        StepDone("flach", true);
        // flach greifen: Hand bleibt endlich, Maus ein Stück bewegen
        foreach (var d in Move(new Vector3(0.3f, 0, 0.2f), 0.6f)) yield return d;
        GD.Print(State("flach bewegt"));
        hand0 = _hand; piece0 = a.Body.GlobalPosition;
        foreach (var d in Drag(new Vector2(-200, 500), 40)) yield return d;
        GD.Print(State("steil"));
        StepDone("steil", true);
        hand0 = _hand; piece0 = a.Body.GlobalPosition;
        _rig._UnhandledInput(new InputEventKey { Keycode = Key.Q, Pressed = true });
        yield return 1.0;
        GD.Print(State("q"));
        _rig._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Middle, Pressed = true, DoubleClick = true });
        _rig._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Middle, Pressed = false });
        yield return 1.2;
        GD.Print(State("doppelklick zurück"));
        ScriptButton(MouseButton.Left, false);
        StopBauPhysik();
        yield return 0.5;
        GD.Print($"MESSUNG-KAMERA nach dem baumodus: neigung {_rig.Tilt:0}°, winkel {_rig.Yaw:0}°");
    }
}
