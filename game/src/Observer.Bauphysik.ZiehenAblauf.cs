using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf "-- --bauphysik=ziehen": Ast eingraben, einen zweiten an die Gabel binden und festhalten, dann die
/// Hand in 5-cm-Schritten waagrecht wegziehen. Ab welchem Weg reißt der Bast?
/// </summary>
public partial class Observer
{
    private IEnumerable<double> ZiehenScript(bool up)
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        foreach (var d in Take("ast", 0.4f)) yield return d;
        var a = _taken;
        foreach (var d in Move(new Vector3(0, 0, 0), 1.2f)) yield return d;
        yield return 0.8;
        foreach (var d in Wheel(_handY - 0.7f)) yield return d;
        yield return 0.8;
        PressSpace();
        yield return Gerüst.DigTime + 0.3;
        ScriptButton(MouseButton.Left, false);
        yield return 2.0;
        var crotch = At(a, a.Crotch) - PhysOrigin;
        foreach (var d in Take("ast", 0f)) yield return d;
        var b = _taken;
        foreach (var d in Seq(Wheel(crotch.Y + 0.4f), Move(Flat(crotch), 1.2f))) yield return d;
        foreach (var d in Lift(crotch.Y + 0.08f, 0.8f)) yield return d;
        yield return 0.5;
        PressSpace();
        yield return Bast.WrapTime + 0.5;
        GD.Print($"MESSUNG-ZIEHEN gebunden: bindungen {_lashings.Count}, a steckt {a.Stuck}, grenze gehalten {Bast.HeldRipStretch * 100:0} cm quer, nachgeben ab {Bast.HeldCross:0} N, hand bis {Griff.MaxForce:0} N");
        StepDone("gebunden");
        GD.Print($"MESSUNG-ZIEHEN richtung {(up ? "nach oben" : "quer")}");
        if (_lashings.Count == 0) yield break;
        // quer zum eingegrabenen Ast, waagrecht
        var shaft = (At(a, new Vector3(a.Length / 2f, 0, 0)) - At(a, new Vector3(-a.Length / 2f, 0, 0))).Normalized();
        // quer zu beiden Ästen, so weit das waagrecht geht: dann kann der Bast nicht am Holz entlang rutschen
        var bAxis = (At(b, new Vector3(b.Length / 2f, 0, 0)) - At(b, new Vector3(-b.Length / 2f, 0, 0))).Normalized();
        var away = Flat(shaft.Cross(bAxis));
        if (away.Length() < 0.3f) away = Flat(bAxis.Cross(Vector3.Up));
        away = away.Normalized();
        var start = _hand - PhysOrigin;
        var bStart = LocalOf(b);
        float pulled = 0f;
        for (int s = 1; s <= 40 && _lashings.Count > 0; s++)
        {
            pulled = 0.05f * s;
            if (up) foreach (var d in Wheel(start.Y + pulled)) yield return d;
            else foreach (var d in Move(start + away * pulled, 0.25f)) yield return d;
            yield return 0.25;
            if (s % 2 == 0 && _lashings.FirstOrDefault() is { } l)
            {
                var wa = At(l.A, l.La); var wb = At(l.B, l.Lb);
                GD.Print($"MESSUNG-ZIEHEN {pulled * 100:0} cm gezogen: bindung gedehnt {(wb - wa).Length() * 100:0} cm, quer zu a {((wb - wa) - (At(l.A, l.La + new Vector3(0.01f, 0, 0)) - wa).Normalized() * (wb - wa).Dot((At(l.A, l.La + new Vector3(0.01f, 0, 0)) - wa).Normalized())).Length() * 100:0} cm, a steckt {a.Stuck}, knick b {BendOf(b):0}°, hand zum griff {(_hand - At(b, _grabLocal)).Length() * 100:0} cm, gehalten {_held == b}, b gewandert {(LocalOf(b) - bStart).Length() * 100:0} cm");
            }
        }
        GD.Print($"MESSUNG-ZIEHEN ergebnis: {(_lashings.Count == 0 ? $"gerissen nach {pulled * 100:0} cm" : $"hält noch nach {pulled * 100:0} cm")}, a steckt {a.Stuck}");
        ScriptButton(MouseButton.Left, false);
        StepDone("gezogen", true);
    }
}
