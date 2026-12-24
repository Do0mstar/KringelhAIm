using System.Collections.Generic;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf "-- --bauphysik=maus": einen Ast halten, die Sicht auf 12°, 35° und 85° Neigung drehen und je
/// 10 Rasten heben (waagrechter Versatz der Hand soll 0 sein), dann den Zeiger 100 Bildpunkte nach rechts und 100 nach
/// oben schieben (Weg der Hand und ob das Teil im Bild mit dem Zeiger mitläuft).
/// </summary>
public partial class Observer
{
    private IEnumerable<double> MausScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        foreach (var d in Take("ast")) yield return d;
        foreach (var d in Move(new Vector3(0, 0, 0), 0.8f)) yield return d;
        yield return 0.8;
        foreach (float target in new[] { 12f, 35f, 85f })
        {
            // Sicht neigen (rechte Maustaste ziehen), dabei darf die Hand nicht wandern
            var before = _hand;
            _rig.BeginGesture(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true });
            for (int i = 0; i < 200 && Mathf.Abs(_rig.Tilt - target) > 0.5f; i++)
            {
                float dy = Mathf.Clamp((target - _rig.Tilt) / 0.3f, -20f, 20f);
                _rig._Input(new InputEventMouseMotion { Relative = new Vector2(0, dy) });
                yield return 1.0 / 60.0;
                if (i == 199 || Mathf.Abs(_rig.Tilt - target) <= 0.5f) break;
            }
            _rig._Input(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = false });
            yield return 0.5;
            float turned = Flat(_hand - before).Length();
            // 10 Rasten heben
            var flat0 = Flat(_hand);
            float y0 = _handY;
            for (int i = 0; i < 10; i++)
            {
                HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, AltPressed = true, Position = _scriptMouse ?? default });
                yield return 0.08;
            }
            yield return 0.4;
            float shift = Flat(_hand).DistanceTo(flat0);
            float lifted = _handY - y0;
            // Zeiger 100 Bildpunkte nach rechts, dann 100 nach oben
            var h0 = _hand;
            var s0 = _cam.UnprojectPosition(_bpWorld + (_hand - PhysOrigin) / Meters);
            _scriptMouse += new Vector2(100, 0);
            yield return 0.3;
            var right = _hand - h0;
            var s1 = _cam.UnprojectPosition(_bpWorld + (_hand - PhysOrigin) / Meters);
            var h1 = _hand;
            _scriptMouse += new Vector2(0, -100);
            yield return 0.3;
            var up = _hand - h1;
            var s2 = _cam.UnprojectPosition(_bpWorld + (_hand - PhysOrigin) / Meters);
            GD.Print($"MESSUNG-MAUS neigung {_rig.Tilt:0}°: beim neigen verrückt {turned * 100:0.0} cm; 10 rasten: höhe +{lifted * 100:0} cm, waagrecht verrückt {shift * 100:0.0} cm; "
                + $"100 px rechts: {right.Length() * 100:0.0} cm (davon höhe {right.Y * 100:0.0}), im bild {(s1 - s0).X:0} px; "
                + $"100 px hoch: {up.Length() * 100:0.0} cm weg von der kamera {up.Dot(Flat(-_cam.GlobalBasis.Z).Normalized()) * 100:0.0} cm, im bild {(s1 - s2).Y:0} px");
            // wieder herunter
            for (int i = 0; i < 10; i++)
            {
                HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true, AltPressed = true, Position = _scriptMouse ?? default });
                yield return 0.05;
            }
            _scriptMouse += new Vector2(-100, 100);
            yield return 0.6;
            StepDone($"neigung {target:0}", true);
        }
        ScriptButton(MouseButton.Left, false);
    }
}
