using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Bildprüfung des Bau-Versuchs mit gespielter Maus: "-- --bauphysik=ring:N" legt einen Ring und zündet an,
/// "-- --bauphysik=stapel:N" stapelt drei Steine, misst, ob sie 30 s stehen, legt einen vierten schlecht auf und zieht
/// dann den mittleren heraus. Nach N Schritten hält der Ablauf an. Messwerte stehen als "MESSUNG-BAU" im Log.
/// Die Ereignisse gehen direkt an den Versuch (wie von der Maus), Knöpfe werden über ihre Signale gedrückt.
/// </summary>
public partial class Observer
{
    private IEnumerator<double>? _bpScript;
    private double _bpScriptAt;
    private int _bpScriptStep, _bpScriptStop = int.MaxValue;

    private void SetupBauPhysikScript(string spec)
    {
        var parts = spec.Split(':');
        if (parts.Length > 1 && int.TryParse(parts[1], out int n)) _bpScriptStop = n;
        var w = _host.Sim.World;
        if (w.Village.Player is not { } player) return;
        var start = w.Terrain.CoordOf(player.Field);
        foreach (var (o, _) in HexCoord.SpiralOffsets(6))
        {
            if (start.DistanceTo(start + o) < 2) continue;
            var (col, row) = (start + o).ToOffset();
            if (!w.Terrain.InBounds(col, row)) continue;
            int f = row * w.Terrain.Width + col;
            if (!w.Building.CanPlanForms(w, f)) continue;
            StartBauPhysik(f);
            break;
        }
        if (_bp == null) return;
        _bpScript = (parts[0] == "stapel" ? StackScript() : RingScript()).GetEnumerator();
        _bpScriptAt = Now + 1.0;
    }

    private void RunBauPhysikScript()
    {
        if (_bpScript == null || _bp == null || Now < _bpScriptAt || _bpScriptStep >= _bpScriptStop) return;
        if (!_bpScript.MoveNext()) { _bpScript = null; return; }
        _bpScriptAt = Now + _bpScript.Current;
    }

    /// <summary>Bildschirmpunkt eines Punkts im Physikraum (Meter, relativ zur Feldmitte).</summary>
    private Vector2 ScreenOf(Vector3 local) => _cam.UnprojectPosition(_bpWorld + local / Meters);

    private Vector3 LocalOf(Piece p) => p.Body.GlobalPosition - PhysOrigin;

    private void ScriptPress() => HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = _scriptMouse ?? default });
    private void ScriptRelease() => HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = _scriptMouse ?? default });
    private void ScriptWheel(bool up, bool shift = false) => HandleBauPhysik(new InputEventMouseButton { ButtonIndex = up ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, ShiftPressed = shift, Position = _scriptMouse ?? default });

    /// <summary>Greift ein Teil, zieht es in kleinen Schritten über <paramref name="to"/> (Meter, Bodenhöhe des Ziels) und hält es dort.</summary>
    private IEnumerable<double> Drag(Piece p, Vector3 to, int turns = 0)
    {
        _scriptMouse = ScreenOf(LocalOf(p));
        yield return 0.15;
        ScriptPress();
        if (_held != p)
        {
            // ein anderes Teil lag davor: im Ablauf trotzdem das gewünschte nehmen (im Spiel nähme man das vordere)
            GD.Print("MESSUNG-BAU verdeckt: anderes Teil unter der Maus");
            ReleasePiece();
            Grab(p);
        }
        yield return 0.1;
        for (int i = 0; i < turns; i++) { ScriptWheel(true); yield return 0.05; }
        var from = LocalOf(p);
        for (int s = 1; s <= 60; s++) // ruhig ziehen, etwa eine Sekunde
        {
            float k = s / 60f;
            var lp = from.Lerp(to, k);
            lp.Y = LocalOf(p).Y; // in Haltehöhe zielen
            _scriptMouse = ScreenOf(lp);
            yield return 1.0 / 60.0;
        }
        // in der Haltehöhe nachzielen, bis das Teil über dem Ziel steht
        for (int s = 0; s < 40; s++)
        {
            var lp = LocalOf(p);
            var err = new Vector2(to.X - lp.X, to.Z - lp.Z);
            if (err.Length() < 0.01f) break;
            _scriptMouse = ScreenOf(new Vector3(to.X, lp.Y, to.Z));
            yield return 1.0 / 60.0;
        }
        yield return 0.25;
    }

    /// <summary>Lässt los und misst, wie lange das Teil braucht, bis es ruht.</summary>
    private IEnumerable<double> DropAndWait(Piece p, string name)
    {
        ScriptRelease();
        double t0 = Now;
        while (Now - t0 < 6.0)
        {
            yield return 1.0 / 60.0;
            if (Now - t0 > 0.1 && p.Body.LinearVelocity.Length() < 0.02f && p.Body.AngularVelocity.Length() < 0.05f) break;
        }
        GD.Print($"MESSUNG-BAU ruhe {name}: {Now - t0:0.00} s");
        yield return 0.2;
    }


    private IEnumerable<double> RingScript()
    {
        var stones = _pieces.Where(p => !p.IsStick).ToList();
        var sticks = _pieces.Where(p => p.IsStick).ToList();
        // 1: Anfang, Maus über einem Stein
        _scriptMouse = ScreenOf(LocalOf(stones[0]));
        _bpScriptStep++;
        yield return 0.5;
        // 2: Stein gehalten mit Landemarke
        foreach (var d in Drag(stones[0], new Vector3(0.85f, 0, 0))) yield return d;
        _bpScriptStep++;
        yield return 0.3;
        // 3–10: acht Steine im Ring (Schritt 6: halber Ring)
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.Tau * i / 8f;
            var at = new Vector3(0.85f * Mathf.Cos(a), 0, 0.85f * Mathf.Sin(a));
            if (i > 0) foreach (var d in Drag(stones[i], at, turns: i % 3)) yield return d;
            foreach (var d in DropAndWait(stones[i], $"stein {i + 1}")) yield return d;
            _bpScriptStep++;
        }
        // 11–14: vier Stöcke in die Mitte, verschieden gedreht
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.Tau * i / 4f;
            var at = new Vector3(0.08f * Mathf.Cos(a), 0, 0.08f * Mathf.Sin(a));
            foreach (var d in Drag(sticks[i], at, turns: 3 * i)) yield return d;
            foreach (var d in DropAndWait(sticks[i], $"stock {i + 1}")) yield return d;
            _bpScriptStep++;
        }
        // 15: anzünden, sobald alles ruht
        _scriptMouse = ScreenOf(new Vector3(0, 0, 1.4f));
        for (int i = 0; i < 40 && !_bpLight.Visible; i++) yield return 0.25;
        GD.Print($"MESSUNG-BAU ziel: ring {_bpGoal.Ring} steine {_bpGoal.Stones} lücke {_bpGoal.Gap:0} stöcke {_bpGoal.Sticks} still {_bpGoal.Still}");
        if (_bpLight.Visible) _bpLight.EmitSignal(BaseButton.SignalName.Pressed);
        _bpScriptStep++;
        yield return 1.0;
    }

    private IEnumerable<double> StackScript()
    {
        var stones = _pieces.Where(p => !p.IsStick).ToList();
        var at = new Vector3(0.2f, 0, 0.3f);
        // 1–3: drei Steine aufeinander
        for (int i = 0; i < 3; i++)
        {
            foreach (var d in Drag(stones[i], at)) yield return d;
            foreach (var d in DropAndWait(stones[i], $"stapel {i + 1}")) yield return d;
            GD.Print($"MESSUNG-BAU stapel {i + 1} lagen: " + string.Join(" ", stones.Take(i + 1).Select(s => $"({LocalOf(s).X:0.00} {LocalOf(s).Y:0.00} {LocalOf(s).Z:0.00})")));
            _bpScriptStep++;
        }
        // 4: 30 s stehen lassen und messen, wie weit sich der oberste bewegt
        var top0 = LocalOf(stones[2]);
        yield return 30.0;
        var top1 = LocalOf(stones[2]);
        GD.Print($"MESSUNG-BAU stapel nach 30 s: oberster Stein bewegt {(top1 - top0).Length() * 100f:0.0} cm, Höhe {top1.Y:0.00} m");
        _bpScriptStep++;
        // 5: ein vierter Stein, schlecht aufgelegt (weit über die Kante)
        foreach (var d in Drag(stones[3], at + new Vector3(0.22f, 0, 0))) yield return d;
        foreach (var d in DropAndWait(stones[3], "schlecht aufgelegt")) yield return d;
        GD.Print($"MESSUNG-BAU schlecht aufgelegt: liegt auf Höhe {LocalOf(stones[3]).Y:0.00} m");
        _bpScriptStep++;
        yield return 0.5;
        // 6: den mittleren Stein seitlich herausziehen
        foreach (var d in Drag(stones[1], at + new Vector3(0, 0, -0.9f))) yield return d;
        foreach (var d in DropAndWait(stones[1], "herausgezogen")) yield return d;
        yield return 1.5;
        GD.Print($"MESSUNG-BAU nach dem Herausziehen: oberster auf Höhe {LocalOf(stones[2]).Y:0.00} m");
        _bpScriptStep++;
        yield return 1.0;
    }
}
