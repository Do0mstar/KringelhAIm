using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Bildprüfung des Bau-Versuchs mit gespielter Maus (Ereignisse gehen direkt an den Versuch, wie von der Maus; Knöpfe
/// über ihre Signale). Nach N Schritten hält der Ablauf an; Messwerte stehen als "MESSUNG-BAU" im Log.
/// - "-- --bauphysik=ring:N": Ring aus 8 Steinen legen, 4 Stöcke über den Ring heben und in die Mitte legen, erkannt.
/// - "-- --bauphysik=stock:N": Stock am Ende packen, anheben (hängt), langsam und dann schnell ziehen, Winkel messen.
/// - "-- --bauphysik=stapel:N": drei Steine aufeinander heben, 30 s stehen lassen, mit einem vierten schnell hineinrammen.
/// - "-- --bauphysik=gewicht:N": großen und kleinen Stein gleich ziehen und den Nachlauf vergleichen.
/// Manche Schritte frieren beim Anhalten die Teile ein (Freeze), etwa mitten im schnellen Zug, damit das Bild ihn zeigt.
/// </summary>
public partial class Observer
{
    private IEnumerator<double>? _bpScript;
    private double _bpScriptAt;
    private int _bpScriptStep, _bpScriptStop = int.MaxValue;
    private string _bpScriptUntil = "ende";
    private bool _bpFreeze;
    private double _bpShotAt = -1;

    private string _bpScriptArg = "";

    private void SetupBauPhysikScript(string spec)
    {
        if (WorldBuilder.LoadPath != null) return; // im geladenen Spiel läuft kein Ablauf
        var parts = spec.Split(':');
        if (parts.Length > 1 && int.TryParse(parts[1], out int n)) _bpScriptStop = n;
        else if (parts.Length > 1) _bpScriptUntil = parts[1];
        _bpScriptArg = parts.Length > 2 ? parts[2] : "";
        _noFrame = _bpScriptArg.Contains("alt"); // zum Vergleich: Federn statt starrem Tragwerk
        var w = _host.Sim.World;
        if (w.Village.Player is not { } player) return;
        var start = w.Terrain.CoordOf(player.Field);
        // Wasserbau: am Ufer anfangen
        if (parts[0] == "wasser" && ShoreField(start) is var shore && shore >= 0) start = w.Terrain.CoordOf(shore);
        string place = parts.Length > 3 ? parts[3] : ""; // "ufer", "huegel", "tisch": auf so einem Feld statt gleich neben der Spielfigur
        foreach (var (o, _) in HexCoord.SpiralOffsets(place == "" ? 6 : 40))
        {
            if (start.DistanceTo(start + o) < 2 && parts[0] != "wasser") continue;
            var (col, row) = (start + o).ToOffset();
            if (!w.Terrain.InBounds(col, row)) continue;
            int f = row * w.Terrain.Width + col;
            if (place == "tisch" ? !w.Building.Spots.Any(s => s.Field == f && s.Kind == Sim.Bauen.SpotKind.PotteryTable) : !w.Building.CanCraftOn(w, f)) continue;
            if (place == "ufer" && !w.Building.IsClay(w, f)) continue;
            if (place == "huegel" && !HexCoord.SpiralOffsets(1).Any(n => w.Terrain.InBounds((start + o + n.Item1).ToOffset().Col, (start + o + n.Item1).ToOffset().Row)
                && w.Terrain.Layers[(start + o + n.Item1).ToOffset().Row * w.Terrain.Width + (start + o + n.Item1).ToOffset().Col] >= w.Terrain.Layers[f] + 2)) continue;
            if (place != "") GD.Print($"MESSUNG-BAU platz {place}: feld {f}, {start.DistanceTo(start + o)} felder weg");
            StartBauPhysik(parts[0] == "steg" && StegPlace(w) is { } steg ? steg.Shore : parts[0] == "ueber" && CrossingPlace(w) is { } way ? way.From : f);
            break;
        }
        // "--bauphysik=frei": gleich im Baumodus, ohne Ablauf, für den Test von Hand
        if (_bp == null || parts[0] == "frei") return;
        _bpLiftMode.ButtonPressed = false; // die Abläufe stellen die Höhe selbst
        _freeHand = parts[0] is not ("quer" or "querfehler" or "rad"); // die übrigen prüfen die freie Hand (wie mit Umschalt)
        _bpScript = (parts[0] switch
        {
            "stapel" => StackScript(),
            "stock" => StickScript(),
            "gewicht" => WeightScript(),
            "geruest" => GeruestScript(true),
            "wackel" => GeruestScript(false),
            "schraeg" => SchraegScript(),
            "binden" => BindenScript(),
            "flattern" => FlatterScript(),
            "flaeche" => FlaecheScript(),
            "kamera" => KameraScript(),
            "klick" => KlickScript(),
            "quer" => QuerScript(),
            "querfehler" => QuerFehlerScript(),
            "rad" => RadScript(),
            "schaukel" => SchaukelScript(),
            "bruecke" => BrueckeScript(),
            "ueber" => UeberScript(),
            "sturm" => SturmScript(),
            "blaetter" => BlaetterScript(),
            "wetter" => WetterScript(),
            "beschweren" => BeschwerenScript(),
            "greifen" => GreifenScript(),
            "maus" => MausScript(),
            "reihe" => ReiheScript(),
            "wasser" => WasserScript(),
            "lehm" => LehmScript(),
            "dach" => DachScript(),
            "streuen" => StreuenScript(),
            "gabelzug" => GabelzugScript(!(parts.Length > 2 && parts[2] == "aus"), parts.Length > 2 && float.TryParse(parts[2], System.Globalization.CultureInfo.InvariantCulture, out float gf) ? gf : null),
            "gehege" => GehegeScript(),
            "steg" => StegScript(),
            "oben" => ObenScript(),
            "speichern" => SpeichernScript(),
            "erkennen" => ErkennenScript(),
            "dorf" or "groesse" => ErkennenScript(parts[0]),
            "ziehen" => ZiehenScript(parts.Length > 2 && parts[2] == "hoch"),
            "biegen" => BiegenScript(parts.Length > 2 && parts[2] == "1"),
            _ => RingScript(),
        }).GetEnumerator();
        _bpScriptAt = Now + 1.0;
    }

    private void RunBauPhysikScript()
    {
        if (_bpScript == null) return;
        if (_bpScriptStep >= _bpScriptStop)
        {
            // "--messbild" ohne "--messen": Bild, kurz nachdem der Ablauf steht, dann Ende
            if (_bpShotAt < 0) _bpShotAt = Now + 1.5;
            else if (Now > _bpShotAt && PerfProbe.Seconds == null && Switches.Text("--messbild") is { } png)
            {
                GetViewport().GetTexture().GetImage().SavePng(png);
                GetTree().Quit();
            }
            if (_held != null) _heightShownUntil = double.MaxValue; // im angehaltenen Ablauf die Höhe fürs Bild stehen lassen
            if (_bpFreeze && _pieces.Count > 0 && !_pieces[0].Body.Freeze)
                foreach (var p in _pieces) { p.Body.Freeze = true; p.Prev = p.Curr = p.Body.GlobalTransform; }
            return;
        }
        if (Now < _bpScriptAt) return;
        if (!_bpScript.MoveNext()) { _bpScript = null; return; }
        _bpScriptAt = Now + _bpScript.Current;
    }

    /// <summary>Schritt fertig; mit <paramref name="freeze"/> bleibt das Bild stehen, falls hier angehalten wird.</summary>
    private void StepDone(string name, bool freeze = false)
    {
        _bpScriptStep++;
        if (_bpScriptStep >= _bpScriptStop) _bpFreeze = freeze;
        GD.Print($"MESSUNG-BAU schritt {_bpScriptStep}: {name}");
    }

    /// <summary>Bildschirmpunkt eines Punkts im Physikraum (Meter, relativ zur Feldmitte).</summary>
    private Vector2 ScreenOf(Vector3 local) => _cam.UnprojectPosition(_bpWorld + local / Meters);

    private Vector3 LocalOf(Piece p) => p.Body.GlobalPosition - PhysOrigin;

    private void ScriptButton(MouseButton b, bool pressed) =>
        HandleBauPhysik(new InputEventMouseButton { ButtonIndex = b, Pressed = pressed, Position = _scriptMouse ?? default });

    /// <summary>Packt das Teil am Punkt <paramref name="local"/> (Meter, relativ zur Feldmitte, auf seiner Oberfläche).</summary>
    private IEnumerable<double> Press(Piece p, Vector3 local)
    {
        _scriptMouse = ScreenOf(local);
        yield return 0.15;
        ScriptButton(MouseButton.Left, true);
        if (_held != p)
        {
            GD.Print("MESSUNG-BAU verdeckt: anderes Teil unter der Maus");
            ReleasePiece();
            Grab(p, local + PhysOrigin);
        }
        yield return 0.3;
    }

    private Piece _taken = null!;

    /// <summary>
    /// Zieht ein Teil aus dem Baukasten wie von Hand: Maus auf das Bild im Feld (<paramref name="along"/>: Stelle von −0,5 links
    /// bis 0,5 rechts), drücken, herausziehen. Das Teil steht danach in <see cref="_taken"/>.
    /// </summary>
    private IEnumerable<double> Take(string kind, float along = 0f)
    {
        var slot = _kit.First(s => s.Art.Id == kind);
        var pv = slot.View.GetParent<Control>().GetGlobalRect();
        var press = pv.Position + new Vector2((along + 0.5f) * pv.Size.X, pv.Size.Y / 2f);
        _scriptMouse = press;
        yield return 0.15;
        var to = press + new Vector2(Kasten.DragStart + 40f, 0);
        _scriptMouse = to;
        _taken = TakeFromKit(slot, press, to)!;
        yield return 0.5;
    }

    /// <summary>Leertaste wie von der Tastatur (läuft durch die ganze Eingabe, auch Pause und Knöpfe).</summary>
    private static void PressSpace()
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Space, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Space, Pressed = false });
    }

    /// <summary>Oberseite des Teils über seinem Mittelpunkt (für einen Klick darauf).</summary>
    private Vector3 TopOf(Piece p, float along = 0f)
    {
        var b = p.Body.GlobalBasis;
        var c = LocalOf(p) + b.X * along;
        var (o, d) = (c + Vector3.Up * 3f + PhysOrigin, Vector3.Down);
        return Cast(o, o + d * 6f) is { } hit ? hit.Position - PhysOrigin : c;
    }

    /// <summary>Hebt oder senkt die Hand stufenlos auf <paramref name="height"/> m (nur für Abläufe).</summary>
    private IEnumerable<double> Lift(float height, float seconds = 0.5f)
    {
        // Ablauf: stufenlos statt in Rasten (das Heben mit der rechten Maustaste gibt es nicht mehr)
        int steps = Mathf.Max(1, (int)(seconds * 60));
        float perStep = (height - _handY) / steps;
        for (int s = 0; s < steps; s++)
        {
            _handY = Mathf.Clamp(_handY + perStep, HandMin, Griff.MaxHand);
            yield return 1.0 / 60.0;
        }
        yield return 0.1;
    }

    /// <summary>Hebt oder senkt die Hand mit dem Mausrad (Rasten), bis sie <paramref name="height"/> m erreicht.</summary>
    private IEnumerable<double> Wheel(float height)
    {
        for (int i = 0; i < 40 && Mathf.Abs(_handY - height) > Griff.WheelLift / 2f; i++)
        {
            HandleBauPhysik(new InputEventMouseButton { ButtonIndex = _handY < height ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, Position = _scriptMouse ?? default });
            yield return 0.08;
        }
        yield return 0.3;
    }

    /// <summary>Führt die Hand waagrecht nach <paramref name="to"/> (x, z in Metern) in <paramref name="seconds"/>.</summary>
    private IEnumerable<double> Move(Vector3 to, float seconds, System.Action<float>? each = null)
    {
        var from = Flat(_hand - PhysOrigin);
        var last = from;
        to = Flat(to);
        int steps = Mathf.Max(1, (int)(seconds * 60));
        for (int s = 1; s <= steps; s++)
        {
            float k = s / (float)steps;
            var d = from.Lerp(to, k);
            // die Hand folgt dem Mausweg: den Zeiger so weit schieben, dass die Hand (samt dem noch nicht verarbeiteten Mausweg)
            // dort ankommt; geschlossen gerechnet, damit sich nichts aufsummiert, wenn etwas anderes die Hand bewegt
            var mouseNow = _scriptMouse ?? default;
            var pending = Flat(MouseWay(mouseNow - _mouseLast, _hand));
            _scriptMouse = mouseNow + PixelsFor(d - (Flat(_hand - PhysOrigin) + pending), _hand + pending);
            last = d;
            each?.Invoke(k);
            yield return 1.0 / 60.0;
        }
    }

    /// <summary>Lässt los und misst, wie lange das Teil bis zur Ruhe braucht.</summary>
    private IEnumerable<double> DropAndWait(Piece p, string name)
    {
        ScriptButton(MouseButton.Left, false);
        double t0 = Now;
        while (Now - t0 < 6.0)
        {
            yield return 1.0 / 60.0;
            if (!_pieces.Contains(p)) { GD.Print($"MESSUNG-BAU {name}: verschwunden (über den Rand)"); yield break; }
            if (Now - t0 > 0.1 && p.Body.LinearVelocity.Length() < 0.02f && p.Body.AngularVelocity.Length() < 0.05f) break;
        }
        GD.Print($"MESSUNG-BAU ruhe {name}: {Now - t0:0.00} s");
        yield return 0.2;
    }

    private IEnumerable<double> Seq(params IEnumerable<double>[] parts) => parts.SelectMany(x => x);

    private IEnumerable<double> RingScript()
    {
        var stones = new List<Piece>();
        var sticks = new List<Piece>();
        _scriptMouse = ScreenOf(new Vector3(0, 0, 1.4f));
        StepDone("anfang");
        yield return 0.5;
        // 2–9: acht Steine im Ring; tief über das leere Feld ziehen, vor dem Ablegen ruhig auspendeln lassen
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.Tau * i / 8f;
            var at = new Vector3(0.85f * Mathf.Cos(a), 0, 0.85f * Mathf.Sin(a));
            foreach (var d in Take("stein")) yield return d;
            stones.Add(_taken);
            foreach (var d in Seq(Lift(0.35f), Move(at, 1.2f))) yield return d;
            yield return 0.8;
            foreach (var d in Seq(Lift(0.2f, 0.4f))) yield return d;
            yield return 0.6;
            foreach (var d in DropAndWait(stones[i], $"stein {i + 1}")) yield return d;
            StepDone($"stein {i + 1}");
        }
        // 10–13: vier Stöcke in der Mitte gepackt, über den Ring gehoben, in die Mitte gesenkt
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.Tau * i / 4f;
            var at = new Vector3(0.08f * Mathf.Cos(a), 0, 0.08f * Mathf.Sin(a));
            foreach (var d in Take("stock")) yield return d;
            sticks.Add(_taken);
            foreach (var d in Seq(Lift(0.55f), Move(at, 1.2f))) yield return d;
            yield return 1.0;
            foreach (var d in Seq(Lift(0.18f + 0.05f * i, 0.5f))) yield return d;
            yield return 0.6;
            foreach (var d in DropAndWait(sticks[i], $"stock {i + 1}")) yield return d;
            StepDone($"stock {i + 1}");
        }
        // 14: sobald alles ruht, ist die Feuerstelle erkannt; „Fertig“ lässt sie stehen
        _scriptMouse = ScreenOf(new Vector3(0, 0, 1.4f));
        for (int i = 0; i < 40 && _spots.Count == 0; i++) yield return 0.25;
        GD.Print($"MESSUNG-BAU erkannt: {string.Join(" | ", _spots.Select(x => Plaetze.Describe(x)))}");
        StepDone("erkannt");
        yield return 1.0;
    }

    /// <summary>Neigung des Stocks gegen die Waagrechte und Gierwinkel gegen die Zugrichtung (Grad).</summary>
    private (float Pitch, float Yaw) StickAngles(Piece p, Vector3 dragDir)
    {
        var ax = p.Body.GlobalBasis.X.Normalized();
        float pitch = Mathf.RadToDeg(Mathf.Asin(Mathf.Abs(ax.Y)));
        var flat = new Vector3(ax.X, 0, ax.Z);
        float yaw = flat.Length() < 0.05f ? 0f : Mathf.RadToDeg(Mathf.Acos(Mathf.Abs(flat.Normalized().Dot(dragDir))));
        return (pitch, yaw);
    }

    private IEnumerable<double> StickScript()
    {
        // 1: am Ende packen (im Bild des Baukastens rechts gefasst)
        foreach (var d in Take("stock", 0.45f)) yield return d;
        var stick = _taken;
        foreach (var d in Move(new Vector3(-0.6f, 0, 0.3f), 1.0f)) yield return d;
        StepDone("am ende gepackt");
        // 2: anheben, er hängt herunter
        foreach (var d in Lift(0.7f, 0.6f)) yield return d;
        yield return 1.5;
        var (p0, _) = StickAngles(stick, Vector3.Right);
        GD.Print($"MESSUNG-BAU stock hängt: neigung {p0:0}°");
        StepDone("stock hängt");
        // 2b: mit Umschalt+Rad drehen (Gierwinkel vorher/nachher)
        float yaw0 = Mathf.RadToDeg(Mathf.Atan2(stick.Body.GlobalBasis.Z.Z, stick.Body.GlobalBasis.Z.X)); // der Stock hängt: seine Querachse zeigt die Drehung
        for (int i = 0; i < 4; i++)
        {
            HandleBauPhysik(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, ShiftPressed = true, Position = _scriptMouse ?? default });
            yield return 0.15;
        }
        yield return 0.6;
        float yaw1 = Mathf.RadToDeg(Mathf.Atan2(stick.Body.GlobalBasis.Z.Z, stick.Body.GlobalBasis.Z.X));
        GD.Print($"MESSUNG-BAU umschalt+rad: stock um {Mathf.Abs(Mathf.Wrap(yaw1 - yaw0, -180f, 180f)):0}° gedreht, hand bleibt auf {_handY:0.00} m");
        // 3: langsam quer über das Feld (2,5 s)
        var start = _hand - PhysOrigin;
        var target = new Vector3(0.6f, 0, 0.3f);
        var dir = (target - start) with { Y = 0 };
        dir = dir.Normalized();
        double tLog = 0;
        foreach (var d in Move(target, 2.5f, k =>
        {
            if (Now < tLog) return;
            tLog = Now + 0.1;
            var (pi, ya) = StickAngles(stick, dir);
            GD.Print($"MESSUNG-BAU langsam k={k:0.00} neigung {pi:0}° gier {ya:0}° nachlauf {(_hand - stick.Body.GlobalTransform * _grabLocal).Length() * 100:0} cm");
        })) yield return d;
        yield return 1.5;
        StepDone("langsam gezogen");
        // 4: schnell zurück (0,35 s), Bild mitten im Zug
        var back = start with { Y = 0 };
        var dirBack = (back - target).Normalized();
        bool frozen = false;
        foreach (var d in Move(back, 0.35f, k =>
        {
            var (pi, ya) = StickAngles(stick, dirBack);
            GD.Print($"MESSUNG-BAU schnell k={k:0.00} neigung {pi:0}° gier {ya:0}° nachlauf {(_hand - stick.Body.GlobalTransform * _grabLocal).Length() * 100:0} cm");
            if (k >= 0.6f && !frozen) { frozen = true; StepDone("mitten im schnellen zug", freeze: true); }
        })) yield return d;
        for (int i = 0; i < 12; i++)
        {
            var (pi, ya) = StickAngles(stick, dirBack);
            GD.Print($"MESSUNG-BAU nachschwingen t={i * 0.1:0.0} neigung {pi:0}° gier {ya:0}°");
            yield return 0.1;
        }
        StepDone("ausgependelt");
        foreach (var d in DropAndWait(stick, "stock")) yield return d;
    }

    private IEnumerable<double> StackScript()
    {
        var stones = new List<Piece>();
        var at = new Vector3(0.2f, 0, 0.3f);
        // 1–3: drei Steine aufeinander heben und ruhig ablegen
        for (int i = 0; i < 3; i++)
        {
            float top = 0.22f + 0.2f * i;
            foreach (var d in Take("stein")) yield return d;
            stones.Add(_taken);
            foreach (var d in Seq(Wheel(top + 0.3f), Move(at, 1.4f))) yield return d;
            yield return 1.0;
            if (i == 2) { StepDone("stein mit dem rad über den stapel gehoben, höhe angezeigt"); yield return 0.01; }
            foreach (var d in Wheel(top + 0.1f)) yield return d;
            yield return 0.8;
            foreach (var d in DropAndWait(stones[i], $"stapel {i + 1}")) yield return d;
            GD.Print($"MESSUNG-BAU stapel {i + 1} lagen: " + string.Join(" ", stones.Take(i + 1).Select(s => $"({LocalOf(s).X:0.00} {LocalOf(s).Y:0.00} {LocalOf(s).Z:0.00})")));
            if (i < 2) StepDone($"stapel {i + 1}");
        }
        StepDone("stapel 3");
        // 5: 30 s stehen lassen
        var top0 = LocalOf(stones[2]);
        yield return 30.0;
        var top1 = LocalOf(stones[2]);
        GD.Print($"MESSUNG-BAU stapel nach 30 s: oberster Stein bewegt {(top1 - top0).Length() * 100f:0.0} cm, Höhe {top1.Y:0.00} m");
        StepDone("30 s gestanden");
        // 6: vierten Stein tief packen und schnell hineinrammen
        foreach (var d in Take("stein")) yield return d;
        stones.Add(_taken);
        foreach (var d in Seq(Lift(0.8f), Move(at + new Vector3(0, 0, 1.4f), 1.0f))) yield return d;
        yield return 0.8;
        // Schwung holen und kurz vor dem Stapel loslassen: der Stein fliegt hinein
        bool thrown = false;
        foreach (var d in Move(at + new Vector3(0, 0, -1.2f), 0.45f, k =>
        {
            if (thrown || k < 0.95f) return; // erst hinter dem Stapel loslassen: durchrammen
            thrown = true;
            GD.Print($"MESSUNG-BAU wurf mit {stones[3].Body.LinearVelocity.Length():0.0} m/s");
            ScriptButton(MouseButton.Left, false);
        })) yield return d;
        foreach (var d in DropAndWait(stones[3], "gerammt")) yield return d;
        yield return 2.0;
        GD.Print($"MESSUNG-BAU nach dem Rammen: " + string.Join(" ", stones.Take(3).Select(s => $"({LocalOf(s).X:0.00} {LocalOf(s).Y:0.00} {LocalOf(s).Z:0.00})")));
        StepDone("nach dem rammen");
    }

    private IEnumerable<double> WeightScript()
    {
        foreach (var name in new[] { "erster", "zweiter" })
        {
            foreach (var d in Take("stein")) yield return d;
            var p = _taken;
            foreach (var d in Seq(Move(new Vector3(-1.0f, 0, 0), 0.8f), Lift(0.9f))) yield return d;
            yield return 1.2;
            float sag = (_hand - p.Body.GlobalTransform * _grabLocal).Length();
            float maxLag = 0;
            // gleicher Zug für beide: 1 m Richtung Feldmitte in 0,4 s
            var start = _hand - PhysOrigin;
            var to = start + (-start with { Y = 0 }).Normalized() * 1f;
            foreach (var d in Move(to, 0.4f, _ => maxLag = Mathf.Max(maxLag, (_hand - p.Body.GlobalTransform * _grabLocal).Length()))) yield return d;
            double t0 = Now;
            while (Now - t0 < 3 && (_hand - p.Body.GlobalTransform * _grabLocal).Length() > sag + 0.03f) yield return 1.0 / 60.0;
            GD.Print($"MESSUNG-BAU gewicht {name} ({p.Body.Mass:0.0} kg, start {start.X:0.00} {start.Y:0.00} {start.Z:0.00}, ziel {to.X:0.00} {to.Z:0.00}): durchhang {sag * 100:0} cm, größter nachlauf {maxLag * 100:0} cm, eingeholt nach {Now - t0:0.00} s");
            foreach (var d in Lift(0.2f, 0.4f)) yield return d;
            foreach (var d in DropAndWait(p, name)) yield return d;
            StepDone($"gewicht {name}");
        }
    }
}
