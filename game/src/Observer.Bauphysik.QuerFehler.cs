using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>Technischer Ablauf „-- --bauphysik=querfehler“: die Funde aus dem Code-Review vom 28.12.2026, jeder einmal nachgestellt.</summary>
public partial class Observer
{
    private void Tap(Key key, bool ctrl = false)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, CtrlPressed = ctrl, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = key, CtrlPressed = ctrl, Pressed = false });
    }

    private IEnumerable<double> QuerFehlerScript()
    {
        _bpLiftMode.ButtonPressed = true;
        void Result(string what, bool good, string values) => GD.Print($"MESSUNG-QUERFEHLER {what}: {(good ? "gut" : "FEHLER")} ({values})");
        var posts = StandPosts();
        yield return 1.0;
        _scriptMouse = ScreenOf(new Vector3(0, 0, 1.3f));
        yield return 0.3;
        Vector2 On(Piece p, float up) => ScreenOf(At(p, new Vector3(-p.Length / 2f + p.Depth + up, 0, 0)) - PhysOrigin);

        // 1. eingerastet, noch nicht losgelassen: der kurze Rechtsklick bindet
        foreach (var d in TakeByMouse("stock", 0f)) yield return d;
        var tied = _held!;
        foreach (var d in Glide(On(posts[0], 0.7f), 0.8f, MouseButtonMask.Left)) yield return d;
        bool snapped = _span is { Fixed: false };
        foreach (var d in ShortClick(new Vector2(1, 1))) yield return d;
        Result("rechtsklick beim einrasten", snapped && _pieces.Contains(tied) && _lashings.Any(l => l.A == tied && l.B == posts[0]),
            $"eingerastet {snapped}, noch da {_pieces.Contains(tied)}, bindungen {_lashings.Count}, hinweis {(_noteLabel.Visible ? _noteLabel.Text : "-")}, gehalten {_held == tied}, vorschau {_span != null}");
        MouseEvent(MouseButton.Left, false);
        yield return 0.5;
        if (_pieces.Contains(tied)) RemovePiece(tied);
        yield return 0.3;

        // 2. gelöst und als Pfosten gesteckt: Strg+Z lässt das Teil stehen
        foreach (var d in TakeByMouse("ast", 0f)) yield return d;
        var beam = _held!;
        foreach (var d in Glide(On(posts[0], 0.9f), 0.8f, MouseButtonMask.Left)) yield return d;
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        foreach (var d in Glide(On(posts[1], 0.9f), 0.5f)) yield return d;
        string says = _spanLabel.Text;
        foreach (var d in LeftClick()) yield return d;
        int ties = _lashings.Count(l => l.A == beam);
        UnbindPiece(beam);
        beam.Stuck = true;
        beam.Hole = beam.Body.GlobalPosition;
        Tap(Key.Z, true);
        yield return 0.2;
        Result("strg+z nach dem umbauen", ties > 0 && _pieces.Contains(beam), $"„{says}“, war gebunden {ties}, noch da {_pieces.Contains(beam)}");
        if (_pieces.Contains(beam)) RemovePiece(beam);
        yield return 0.3;

        // 3. von Hand quer in die Gabeln gelegt, ohne einzurasten: fällt nicht durch
        var bar = MakeBranch(new Random(21));
        var notches = new[] { posts[1], posts[2] }.Select(p => NotchOf(p, bar.Radius)!.At - PhysOrigin).ToArray();
        var mid = (notches[0] + notches[1]) / 2f;
        var along = (notches[1] - notches[0]).Normalized();
        AddFixed(bar, new Transform3D(new Basis(along, Vector3.Back.Cross(along).Normalized(), Vector3.Back).Orthonormalized(), mid + Vector3.Down * 0.03f), freeze: false);
        MouseTo(ScreenOf(mid));
        _bpLiftMode.ButtonPressed = false;
        Grab(bar, bar.Body.GlobalPosition);
        int step = _passStep;
        for (int i = 0; i < 100 && (_passStep < step + 2 * Quer.PassEvery || i < 60 || Motion(bar).V > 0.3f); i++) yield return 0.02;
        bool beside = _passing.Any(x => x.A == bar);
        ReleasePiece();
        _bpLiftMode.ButtonPressed = true;
        yield return 2.0;
        float under = mid.Y - LocalOf(bar).Y;
        Result("balken von hand in die gabeln", beside && under < 0.15f, $"ging an den pfosten vorbei {beside}, jetzt {under * 100:0} cm unter den gabeln");
        RemovePiece(bar);
        yield return 0.3;

        // 4. steckender Ast als Querverbindung angefangen und abgebrochen: steckt wieder wie vorher
        var extra = StandPost(new Vector3(0.2f, 0, 1.0f), 16);
        yield return 1.0;
        var was = extra.Body.GlobalTransform;
        float depth = extra.Depth;
        MouseTo(ScreenOf(LocalOf(extra)));
        yield return 0.1;
        Grab(extra, extra.Body.GlobalPosition);
        Unstick(extra, true); // herausgezogen
        foreach (var d in Glide(On(posts[0], 0.7f), 0.6f, MouseButtonMask.Left)) yield return d;
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        bool open = _span is { Fixed: true };
        bool vacant = HomeFree(extra, _home!);
        Tap(Key.Escape);
        yield return 1.5;
        float off = extra.Body.GlobalPosition.DistanceTo(was.Origin);
        Result("herausgezogenen ast zurück", open && extra.Stuck && Mathf.IsEqualApprox(extra.Depth, depth) && off < 0.03f, $"vorschau {open}, platz frei {vacant}, steckt {extra.Stuck}, {off * 100:0.0} cm neben dem alten platz");

        // 5. der alte Platz ist inzwischen besetzt: das Teil kommt darüber zu liegen
        var loose = MakeStick(new Random(5));
        AddFixed(loose, new Transform3D(Basis.Identity, new Vector3(-0.6f, 0.12f, 1.4f)), freeze: false);
        yield return 1.0;
        var place = loose.Body.GlobalTransform;
        MouseTo(ScreenOf(LocalOf(loose)));
        yield return 0.1;
        Grab(loose, loose.Body.GlobalPosition);
        foreach (var d in Glide((_scriptMouse ?? default) + new Vector2(0, 160), 0.4f, MouseButtonMask.Left)) yield return d;
        var other = MakeStick(new Random(5));
        AddFixed(other, new Transform3D(new Basis(Vector3.Up, 0.5f), place.Origin - PhysOrigin + new Vector3(0, 0.01f, 0)), freeze: false);
        yield return 0.6;
        foreach (var d in Glide(On(posts[0], 0.7f), 0.6f, MouseButtonMask.Left)) yield return d;
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        var lies = other.Body.GlobalPosition;
        float speed = 0f;
        Tap(Key.Escape);
        for (int i = 0; i < 30; i++) { yield return 0.01; if (_pieces.Contains(other)) speed = Mathf.Max(speed, Motion(other).V); }
        yield return 0.7;
        float pushed = _pieces.Contains(other) ? other.Body.GlobalPosition.DistanceTo(lies) : 9f;
        Result("alter platz besetzt", _pieces.Contains(loose) && pushed < 0.05f, $"liegt {(loose.Body.GlobalPosition.Y - other.Body.GlobalPosition.Y) * 100:0} cm darüber, das andere teil {pushed * 100:0.0} cm verschoben, höchstes tempo {speed:0.00} m/s");

        // 6. Vorschau offen: Windprobe und die Ruhe eines kippenden Teils zählen nicht weiter
        SetWind(true);
        yield return 0.3;
        foreach (var d in TakeByMouse("stock", 0f)) yield return d;
        foreach (var d in Glide(On(posts[0], 0.7f), 0.4f, MouseButtonMask.Left)) yield return d;
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        bool still = _span != null;
        _restAt[posts[1]] = (Now, BodiesOf(posts[1]).Select(b => b.GlobalTransform).ToList());
        BodiesOf(posts[1]).First().LinearVelocity = Vector3.Right * 0.2f; // kippt gerade
        double wind = Now - _windFrom;
        yield return 2.0;
        CancelSpan();
        double windAfter = Now - _windFrom, rest = _restAt.TryGetValue(posts[1], out var r) ? Now - r.Since : 0;
        Result("pause zählt nicht", still && windAfter - wind < 0.5 && rest < 0.5, $"vorschau {still}, windzeit {wind:0.0} → {windAfter:0.0} s, ruhezeit {rest:0.0} s");
        SetWind(false);

        // 7. ineinander steckende Teile: Verlassen und Weiterbauen vergisst sie nicht
        var (x, y) = (MakeStick(new Random(7)), MakeStick(new Random(8)));
        AddFixed(x, new Transform3D(Basis.Identity, new Vector3(0.9f, 0.1f, 1.3f)), freeze: false);
        AddFixed(y, new Transform3D(new Basis(Vector3.Up, 0.6f), new Vector3(0.9f, 0.1f, 1.3f)), freeze: false);
        LetPass(x, y);
        yield return 0.3;
        int field = _bpField;
        StopBauPhysik();
        yield return 0.3;
        StartBauPhysik(field);
        yield return 0.3;
        bool kept = _pieces.Contains(x) && x.Body.GetCollisionExceptions().Contains(y.Body);
        ShiftAll(y, Vector3.Up * 0.5f);
        yield return 1.0;
        bool free = _pieces.Contains(x) && !x.Body.GetCollisionExceptions().Contains(y.Body);
        Result("weiterbauen", kept && free, $"vorher ausgenommen {kept}, auseinander stoßen sie wieder {free}");
        _scriptMouse = null;
        StepDone("fertig");
    }
}
