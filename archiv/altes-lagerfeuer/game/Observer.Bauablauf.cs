using System;
using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Bildprüfung des Baumodus ("-- --bauablauf=N"): spielt einen Bauablauf mit gespielten Mausereignissen durch, dieselben
/// Ereignisse wie von der echten Maus, nur ohne die Bedienfelder (Knöpfe werden direkt gedrückt). Nach N Schritten hält er an,
/// die Maus bleibt, wo sie war, damit das Bild zeigt, was man in diesem Moment sieht.
/// Schritte: 1 Maus über einer Ringzelle (Vorschau vor dem Klick), 2–9 acht Feldsteine als Ring, 10 Brennholz in die Mitte
/// gezogen, 11 Maus auf einem Ringstein (Stapeln), 12 Stein draufgesetzt, 13 zu hoch (8 Zellen) über dem Stapel,
/// 14 Klick dort (abgelehnt, Grund am Zeiger), 15 Maus auf dem gestapelten Stein (Entfernen-Markierung), 16 Rechtsklick,
/// 17 Strg+Z, 18 Rechtsklick, 19 Fertig planen.
/// </summary>
public partial class Observer
{
    private Vector2? _scriptMouse;
    /// <summary>Wohin die gespielte Maus zeigt: Zelle (I, J) und Höhe K (Oberkante, in Zellen); null: keine gespielte Maus.</summary>
    private (float I, float J, float K)? _scriptAim;
    private List<Action>? _script;
    private int _scriptStep, _scriptStop, _scriptWait;

    private void SetupBuildScript(int stop)
    {
        if (!EnterDemoPlot()) return;
        _scriptStop = stop;
        _scriptWait = 30;
        var ring = Sim.Auswertung.Lichtung.RingCells;
        _script = new List<Action>
        {
            () => { Tool.SetzeForm(ShapeKind.Box); Tool.SetzeFormMaterial("feldstein"); Tool.SetzeFormHoehe(1); Aim(ring[0].I, ring[0].J, 0); },
        };
        foreach (var (i, j) in ring) _script.Add(() => { Aim(i, j, 0); Click(); });
        _script.Add(() =>
        {
            Tool.SetzeForm(ShapeKind.Cylinder); Tool.SetzeFormMaterial("aeste"); Tool.SetzeFormHoehe(2);
            Aim(-1, -1, 0); Press(); Aim(0, 0, 0); Motion(); Release();
        });
        var (si, sj) = ring[2];
        _script.Add(() => { Tool.SetzeForm(ShapeKind.Box); Tool.SetzeFormMaterial("feldstein"); Tool.SetzeFormHoehe(1); Aim(si, sj, 1); });
        _script.Add(() => { Click(); Aim(si, sj, 2); });
        _script.Add(() => { Tool.SetzeFormHoehe(FormGrid.MaxHeight); Aim(si, sj, 2); });
        _script.Add(Click);
        _script.Add(() => { Tool.SetzeFormHoehe(1); Aim(si, sj, 2); });
        _script.Add(RightClick);
        _script.Add(() => PressKey(Godot.Key.Z, ctrl: true));
        _script.Add(RightClick);
        _script.Add(() => { if (Bauraum is { } p && p.FinishPlanning()) { _scriptAim = null; _scriptMouse = null; Tool.Waehle(Werkzeug.Beobachten); } });
    }

    private void RunBuildScript()
    {
        if (_scriptAim is { } aim && Bauraum is { } plot)
        {
            float cs = FormGrid.CellSize;
            var p = PlotOrigin(plot) + _terrain.Position + new Vector3((aim.I + 0.5f) * cs, aim.K * cs, (aim.J + 0.5f) * cs);
            _scriptMouse = _cam.UnprojectPosition(p);
        }
        if (_script == null || _scriptStep >= Math.Min(_scriptStop, _script.Count)) return;
        if (--_scriptWait > 0) return;
        _scriptWait = 6;
        _script[_scriptStep++]();
    }

    private void Aim(float i, float j, float k)
    {
        _scriptAim = (i, j, k);
        RunBuildScript(); // Mausposition gleich nachführen
    }

    private void Send(InputEvent e) => HandleForms(e);
    private void Motion() => Send(new InputEventMouseMotion { Position = _scriptMouse ?? default });
    private void Press() => Send(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = _scriptMouse ?? default });
    private void Release() => Send(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = _scriptMouse ?? default });
    private void Click() { Press(); Release(); }
    private void RightClick() => Send(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = _scriptMouse ?? default });
    private void PressKey(Key key, bool ctrl) => Send(new InputEventKey { Keycode = key, Pressed = true, CtrlPressed = ctrl });
}
