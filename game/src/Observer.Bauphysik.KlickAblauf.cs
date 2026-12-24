using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf für Stecken und Binden mit der rechten Maustaste ("-- --bauphysik=klick"). Alle Maustasten laufen durch
/// die ganze Eingabe des Spiels, auch das Herausziehen aus dem Baukasten (dort hält das Feld die Maus fest): Ziehen löst
/// nichts aus, ein kurzer Klick mit etwas Zittern gräbt ein oder bindet, links vor rechts loslassen tut nichts.
/// "klick:1" hält vor dem Eingraben an, "klick:2" vor dem Binden.
/// </summary>
public partial class Observer
{
    /// <summary>Bewegt den gespielten Zeiger und meldet den Weg der Oberfläche.</summary>
    private void MouseTo(Vector2 to, MouseButtonMask mask = 0)
    {
        var by = to - (_scriptMouse ?? to);
        _scriptMouse = to;
        GetViewport().PushInput(new InputEventMouseMotion { Relative = by, Position = to, GlobalPosition = to, ButtonMask = mask }, true);
    }

    /// <summary>Zieht ein Teil mit gedrückter linker Taste aus dem Baukasten; die Taste bleibt unten.</summary>
    private IEnumerable<double> TakeByMouse(string kind, float along)
    {
        var slot = _kit.First(s => s.Art.Id == kind);
        var pv = slot.View.GetParent<Control>().GetGlobalRect();
        MouseTo(pv.Position + new Vector2((along + 0.5f) * pv.Size.X, pv.Size.Y / 2f));
        yield return 0.1;
        MouseEvent(MouseButton.Left, true);
        yield return 0.1;
        MouseTo((_scriptMouse ?? default) + new Vector2(Kasten.DragStart + 40f, 0), MouseButtonMask.Left);
        yield return 0.4;
    }

    /// <summary>Kurzer Rechtsklick mit <paramref name="shake"/> Bildpunkten Zittern; meldet, wie weit Hand und Sicht dabei wanderten.</summary>
    private IEnumerable<double> ShortClick(Vector2 shake)
    {
        var (hand, yaw, at) = (_hand, _rig.Yaw, _scriptMouse ?? default);
        var body = _held?.Body.GlobalTransform ?? Transform3D.Identity;
        MouseEvent(MouseButton.Right, true);
        yield return 0.05;
        MouseTo(at + shake, MouseButtonMask.Left | MouseButtonMask.Right);
        yield return 0.1;
        GD.Print($"MESSUNG-KLICK rechte taste unten, {shake.Length():0.0} px gezittert: hand verrückt {(_hand - hand).Length() * 100:0.00} cm, teil verrückt {(_held == null ? 0f : (_held.Body.GlobalPosition - body.Origin).Length()) * 100:0.00} cm, sicht gedreht {_rig.Yaw - yaw:0.0}°");
        MouseEvent(MouseButton.Right, false);
        yield return Gerüst.DigTime + 0.4;
    }

    private IEnumerable<double> KlickScript()
    {
        _bpLiftMode.ButtonPressed = true; // so, wie man spielt: die Höhe stellt sich von selbst
        string State(Piece? p) => $"gehalten {_held != null}, steckt {p?.Stuck}, bindungen {_lashings.Count}, hinweis {(_noteLabel.Visible ? _noteLabel.Text : "-")}, vorschau {(_spaceLabel.Visible ? _spaceLabel.Text : "-")}";
        foreach (var d in TakeByMouse("ast", 0.42f)) yield return d;
        var post = _held;
        if (post == null) { GD.Print("MESSUNG-KLICK aus dem baukasten: nichts in der hand"); yield break; }
        foreach (var d in Move(Vector3.Zero, 1.0f)) yield return d;
        yield return 2.0;
        GD.Print($"MESSUNG-KLICK über dem boden: {State(post)}");
        StepDone("vorschau eingraben", true);
        yield return 0.01;
        float yaw = _rig.Yaw;
        foreach (var d in DragRight(new Vector2(60, 0), 10)) yield return d;
        foreach (var d in DragRight(new Vector2(-60, 0), 10)) yield return d;
        GD.Print($"MESSUNG-KLICK rechts ziehen hin und zurück: gedreht {_rig.Yaw - yaw:0.0}°, {State(post)}");
        // links zuerst loslassen, dann rechts: der Ast fällt, sonst nichts
        int pieces = _pieces.Count, fields = _fieldAt.Count;
        MouseEvent(MouseButton.Right, true);
        yield return 0.05;
        MouseEvent(MouseButton.Left, false);
        yield return 0.05;
        MouseEvent(MouseButton.Right, false);
        yield return 0.5;
        GD.Print($"MESSUNG-KLICK links vor rechts losgelassen: {State(post)}, teile {pieces} → {_pieces.Count}, felder {fields} → {_fieldAt.Count}");
        ResetPieces();
        yield return 0.3;

        // eingraben
        foreach (var d in TakeByMouse("ast", 0.42f)) yield return d;
        post = _held!;
        foreach (var d in Move(Vector3.Zero, 1.0f)) yield return d;
        yield return 2.0;
        foreach (var d in ShortClick(new Vector2(4, 2))) yield return d;
        GD.Print($"MESSUNG-KLICK kurzer rechtsklick über dem boden: {State(post)}");
        MouseEvent(MouseButton.Left, false);
        yield return 1.0;

        // binden: zweiten Ast an den steckenden halten
        foreach (var d in TakeByMouse("ast", 0.42f)) yield return d;
        var second = _held!;
        for (float x = 0.6f; x > -0.2f && !(_spaceLabel.Visible && _spaceLabel.Text.Contains("binden")); x -= 0.1f)
        {
            foreach (var d in Move(new Vector3(x, 0, 0.05f), 0.3f)) yield return d;
            yield return 0.5;
        }
        GD.Print($"MESSUNG-KLICK am anderen ast: {State(second)}");
        StepDone("vorschau binden", true);
        yield return 0.01;
        foreach (var d in DragRight(new Vector2(60, 0), 10)) yield return d;
        GD.Print($"MESSUNG-KLICK rechts ziehen am anderen ast: {State(second)}");
        foreach (var d in ShortClick(new Vector2(-3, 3))) yield return d;
        GD.Print($"MESSUNG-KLICK kurzer rechtsklick am anderen ast: {State(second)}");
        MouseEvent(MouseButton.Left, false);
        yield return 1.0;

        // leere Hand: Rechtsklick auf die Bindung löst sie
        if (_lashings.Count > 0)
        {
            var l = _lashings[0];
            // der Ast schwingt nach dem Loslassen aus: warten, bis die Stelle ruht, und erst dann zielen
            Vector3 Spot() => (At(l.A, l.La) + At(l.B, l.Lb)) / 2f - PhysOrigin;
            float moved = 1f;
            for (int i = 0; i < 20 && moved > 0.002f; i++) { var was = Spot(); yield return 0.25; moved = Spot().DistanceTo(was); }
            MouseTo(ScreenOf(Spot()));
            yield return 0.2;
            GD.Print($"MESSUNG-KLICK auf die bindung gezielt: bewegung {moved * 100:0.0} cm, bindung unter dem zeiger {_lashHover == l}, bildpunkt {_scriptMouse:0}, oberfläche dort {GetViewport().GuiGetHoveredControl()?.Name ?? "-"}, stelle {Spot():0.00}");
            foreach (var d in ShortClick(Vector2.Zero)) yield return d;
            GD.Print($"MESSUNG-KLICK leere hand, rechtsklick auf die bindung: bindungen {_lashings.Count}, stelle danach {(_lashings.Count > 0 ? ScreenOf(Spot()) : default):0}, noch unter dem zeiger {_lashHover == l}");
        }
        // Stein: der Grund steht am Teil
        foreach (var d in TakeByMouse("stein", 0f)) yield return d;
        foreach (var d in Move(new Vector3(0.6f, 0, 0.6f), 0.5f)) yield return d;
        foreach (var d in ShortClick(new Vector2(1, 0))) yield return d;
        GD.Print($"MESSUNG-KLICK rechtsklick mit stein: {State(_held)}");
        MouseEvent(MouseButton.Left, false);
        yield return 0.2;
        _scriptMouse = null;
        StepDone("fertig");
    }
}
