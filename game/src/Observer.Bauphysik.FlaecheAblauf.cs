using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf der Baufläche ("-- --bauphysik=flaeche"): Nachbarfelder per Klick dazu, bis die Grenze greift, ein
/// Stein auf ein neues Feld, Randfeld per Rechtsklick weg (mit Stein darauf abgelehnt), Neu anfangen behält die Fläche.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> FlaecheScript()
    {
        GD.Print($"MESSUNG-FLAECHE start: felder {_bpFields.Count}");
        var reasons = new List<string>();
        foreach (var f in NeighborsOf(_bpField).Concat(_bpFields.SelectMany(NeighborsOf)).Distinct().ToList())
        {
            if (_fieldAt.ContainsKey(f)) continue;
            _scriptMouse = ScreenOf(FieldOffset(f));
            yield return 0.15;
            if (_areaHover is { Add: true } h && h.Field == f)
            {
                ScriptButton(MouseButton.Left, true);
                ScriptButton(MouseButton.Left, false);
                if (!_fieldAt.ContainsKey(f)) reasons.Add(h.Why ?? "?");
            }
            else reasons.Add("kein hover");
            yield return 0.1;
            if (_bpFields.Count >= Flaeche.MaxFields + 1) break;
        }
        GD.Print($"MESSUNG-FLAECHE dazu: felder {_bpFields.Count}, abgelehnt: {string.Join(", ", reasons)}");
        var outer = _bpFields.SelectMany(NeighborsOf).First(x => !_fieldAt.ContainsKey(x));
        _scriptMouse = ScreenOf(FieldOffset(outer));
        yield return 0.15;
        GD.Print($"MESSUNG-FLAECHE achtes feld: hover {_areaHover?.Field == outer}, grund „{_areaHover?.Why}“, sicht {_cam.Size:0.0}"); yield return 0.1; GD.Print($"MESSUNG-FLAECHE markierung: sichtbar {_areaHex!.Visible}, ort {_areaHex.GlobalPosition}, schrift {_areaLabel!.Visible} „{_areaLabel.Text}“, feld {_bpWorld + FieldOffset(outer) / Meters}");
        StepDone("felder dazu");
        // Stein auf das zuletzt dazugekommene Feld
        int last = _bpFields[^1];
        var at = _fieldAt[last];
        foreach (var d in Take("stein")) yield return d;
        var s = _taken;
        foreach (var d in Move(at, 1.0f)) yield return d;
        ScriptButton(MouseButton.Left, false);
        yield return 1.5;
        GD.Print($"MESSUNG-FLAECHE stein: auf neuem feld {OnArea(LocalOf(s) - Vector3.Zero, 0f) && InHex(LocalOf(s) - at, 0.1f)}, höhe {LocalOf(s).Y:0.00} m, abseits {OffField(s)}");
        // wegnehmen mit Stein darauf: abgelehnt
        _scriptMouse = ScreenOf(at + new Vector3(0.9f, 0, 0.3f));
        yield return 0.15;
        ScriptButton(MouseButton.Right, true);
        ScriptButton(MouseButton.Right, false);
        GD.Print($"MESSUNG-FLAECHE wegnehmen mit stein: felder {_bpFields.Count}, meldung „{_areaMsg}“");
        // Neu anfangen: Teile weg, Fläche bleibt
        int before = _bpFields.Count;
        ResetPieces();
        yield return 0.3;
        GD.Print($"MESSUNG-FLAECHE neu anfangen: teile {_pieces.Count}, felder {before} -> {_bpFields.Count}");
        // jetzt leer: weg
        _scriptMouse = ScreenOf(at);
        yield return 0.15;
        ScriptButton(MouseButton.Right, true);
        ScriptButton(MouseButton.Right, false);
        GD.Print($"MESSUNG-FLAECHE wegnehmen leer: felder {_bpFields.Count}");
        StepDone("feld weg");
    }
}
