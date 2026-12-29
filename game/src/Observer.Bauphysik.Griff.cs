using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Greifen im Bau-Versuch (Adrian, 22.12.2026: „als würde man den Ast greifen und mit so 'n bisschen janky Physics
/// irgendwo hinziehen“, „'ne Gravitation, dass man das nach oben ziehen muss“): Das Teil wird am Klickpunkt gepackt, eine
/// gedämpfte Feder mit begrenzter Kraft zieht diesen Punkt zur Hand. Die Drehung ist frei, die Schwerkraft wirkt weiter:
/// Ein am Ende gepackter Stock hängt herunter und richtet sich beim Ziehen nach Zugrichtung und Tempo aus, schwere Steine
/// hängen tiefer und ziehen träger hinterher. Die Maus schiebt die Hand waagrecht (rechts/links im Bild, hoch/runter weg von der Kamera und zu ihr hin); die Höhe
/// stellt sich von selbst (<see cref="AutoHeight"/>), das Mausrad hebt und senkt von Hand.
/// </summary>
public partial class Observer
{
    /// <summary>Alle Stellgrößen des Greifens an einer Stelle (nach Adrians Rückmeldung hier nachstellen).</summary>
    private static class Griff
    {
        /// <summary>Eigenfrequenz der Feder (1/s) für ein Teil von <see cref="RefMass"/> kg.</summary>
        public static float Frequency = 11f;
        /// <summary>Masse (kg), für die <see cref="Frequency"/> gilt; schwerere Teile federn langsamer.</summary>
        public static float RefMass = 5f;
        /// <summary>Wie stark die Masse die Frequenz senkt: f ~ (RefMass/m)^MassExponent.</summary>
        public static float MassExponent = 0.5f;
        /// <summary>Dämpfungsgrad der Feder (1 = kriecht ohne Nachschwingen, kleiner = schwingt nach).</summary>
        public static float Damping = 0.85f; // implizit gelöst: Nachschwingen am Griff bleibt, Überschießen nicht
        /// <summary>Höchste Kraft der Hand (N), gleich für alle Teile: Schwere Steine haben weniger übrig und ziehen träger nach.</summary>
        public static float MaxForce = 1400f;
        /// <summary>Maus hoch/runter schiebt die Hand auf dem Boden von der Kamera weg/zu ihr hin, so weit, dass sie mit dem
        /// Zeiger mitläuft (1/sin Neigung); in flacher Sicht höchstens so viel mal so weit wie seitwärts.</summary>
        public static float DepthGainMax = 3.0f; // in gewohnter Neigung läuft das Teil bis zum oberen Bildrand genau mit
        /// <summary>Kreuz am Boden unter dem Griff: halbe Länge (m) der beiden Striche in die Mausrichtungen.</summary>
        public static float CrossHalf = 0.3f;
        /// <summary>Anteil des Gewichts, den die Hand am Packpunkt mitträgt (der Rest hängt an der Feder durch).</summary>
        public static float Support = 0.85f;
        /// <summary>Zusätzliche Mindestkraft (N), damit leichte Stöcke nicht schlaff wirken.</summary>
        public static float MinMaxForce = 25f;
        /// <summary>Schwerkraft am gehaltenen Teil (1 = wie losgelassen).</summary>
        public static float HeldGravity = 1f;
        /// <summary>Drehung des gehaltenen Teils wird so stark gedämpft (1/s), damit es pendelt, aber nicht ewig.</summary>
        public static float HeldAngularDamp = 2.5f;
        /// <summary>So stark (1/s) wird das Teil beruhigt, solange die Maus die Sicht bewegt oder rechts geklickt wird.</summary>
        public static float BusyCalm = 80f;
        /// <summary>Höchsttempo des gehaltenen Teils (m/s): schnell genug zum Werfen, aber kein Davonschießen.</summary>
        public static float MaxSpeed = 9f;
        /// <summary>So weit über dem Packpunkt beginnt die Hand (m): das Teil hebt sich beim Packen ein wenig.</summary>
        public static float StartLift = 0.12f;
        /// <summary>Höchste und tiefste Handhöhe (m über der Fläche).</summary>
        public static float MinHand = 0.02f, MaxHand = 5f; // hoch genug für einen First über eingegrabene Äste, auch auf einer zweiten Ebene
        /// <summary>Automatisch heben: so weit über dem, was unter der Hand liegt, hält die Hand das Teil (m).</summary>
        public static float AutoGap = 0.08f;
        /// <summary>Liegt beim Greifen mehr als so viel (m) über dem Teil, bleibt die Hand auf ihrer Höhe, bis es darunter hervor ist.</summary>
        public static float UnderCover = 0.15f;
        /// <summary>Nur jeden so vielten Physikschritt wird gesucht, was unter dem Teil liegt.</summary>
        public static int AutoEvery = 4;
        /// <summary>Mausrad beim Halten: so viel hebt oder senkt eine Raste die Hand (m).</summary>
        public static float WheelLift = 0.1f;
        /// <summary>Drehstoß je Mausrad-Raste (rad/s).</summary>
        public static float WheelSpin = 0.9f; // etwa 20° je Raste: fein genug, um eine Stange über zwei Gabeln auszurichten
    }

    private Vector3 _grabLocal;      // Packpunkt im Teil (lokal)
    private float _handY;            // Handhöhe über PhysOrigin (m)
    private Vector2 _mouseLast;      // Zeiger im letzten Physikschritt: die Hand folgt dem Mausweg, nicht dem Mausstrahl
    private Vector3 _hand;           // Hand im Physikraum
    private Vector3 _handVel, _handLast; // Tempo der Hand (gemittelt): gedämpft wird gegen die Hand, nicht gegen den Boden
    private bool _autoLift;          // Umschalter „Heben: automatisch“ (Standard, siehe CreateGriffUi)
    private float _autoExtra;        // im automatischen Modus mit dem Mausrad zusätzlich eingestellte Höhe (m)
    private bool _autoFresh, _autoWait; // gerade gegriffen, noch nicht geprüft; liegt unter etwas: noch nicht heben
    private int _autoStep;
    private float _autoGoal;         // angestrebte Handhöhe (m über PhysOrigin)
    private double _heightShownUntil; // Höhe neben dem Teil zeigen, solange sie sich ändert
    private Label3D _heightLabel = null!, _noteLabel = null!;
    private double _noteUntil;
    private Button _bpLiftMode = null!;
    private (Piece? Held, RowDrag? Row) _rightOn; // was beim Drücken der rechten Taste in der Hand war
    private Lashing? _rightLash;     // Bindung, die dabei unter dem Zeiger lag (sie kann bis zum Loslassen weiterschwingen)
    private Vector3? _still;         // solange die Maus die Sicht bewegt oder rechts klickt: hier bleibt der Packpunkt stehen

    private void CreateGriffUi(VBoxContainer box)
    {
        _bpLiftMode = new Button { FocusMode = Control.FocusModeEnum.None, ToggleMode = true, Text = "Heben: von Hand" };
        _bpLiftMode.Toggled += on => { _autoLift = on; _bpLiftMode.Text = on ? "Heben: automatisch" : "Heben: von Hand"; _bpShown = ""; };
        _bpLiftMode.ButtonPressed = true; // Standard: Die Höhe stellt sich von selbst, das Mausrad legt seine darauf (Adrian, 28.12.2026)
        _bpLiftMode.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var whole = new Button { FocusMode = Control.FocusModeEnum.None, Text = "Ganzer Bau", TooltipText = "Zeigt den ganzen Bau in gewohnter Neigung (Taste F)" };
        whole.Pressed += () => ShowWholeBuild();
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(_bpLiftMode);
        row.AddChild(whole);
        box.AddChild(row);
    }

    private MeshInstance3D _rope = null!, _plumb = null!, _handMark = null!, _crossX = null!, _crossZ = null!;

    private void CreateGriffAnzeige()
    {
        static StandardMaterial3D Mat(Color c) => new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = c, NoDepthTest = true,
            Transparency = c.A < 1f ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
        };
        MeshInstance3D Add(Mesh mesh, Color c)
        {
            var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = Mat(c), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            _bpView!.AddChild(mi);
            return mi;
        }
        // Seil vom Packpunkt zur Hand, Lot vom Teil zum Boden, Hand als Kugel (Meter, die Ansicht skaliert)
        _rope = Add(new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = 1f, RadialSegments = 6, Rings = 1 }, new Color(1f, 0.72f, 0.25f));
        _plumb = Add(new CylinderMesh { TopRadius = 0.013f, BottomRadius = 0.013f, Height = 1f, RadialSegments = 6, Rings = 1 }, new Color(0.1f, 0.06f, 0.03f));
        _heightLabel = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FontSize = 96, OutlineSize = 28, PixelSize = 0.0035f,
            Modulate = new Color(1f, 0.95f, 0.85f), OutlineModulate = new Color(0.12f, 0.08f, 0.04f), Visible = false,
        };
        _bpView!.AddChild(_heightLabel);
        _noteLabel = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FontSize = 64, OutlineSize = 22, PixelSize = 0.0035f,
            Modulate = new Color(1f, 0.82f, 0.6f), OutlineModulate = new Color(0.12f, 0.08f, 0.04f), Visible = false,
        };
        _bpView!.AddChild(_noteLabel);
        // dezentes Kreuz am Fuß des Lots: die beiden Richtungen, in die die Maus die Hand schiebt
        var crossMesh = new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = 1f, RadialSegments = 4, Rings = 1 }; // dünn, halb durchsichtig: zeigt die Richtungen, ohne zu stören
        _crossX = Add(crossMesh, new Color(0.1f, 0.06f, 0.03f, 0.7f));
        _crossZ = Add(crossMesh, new Color(0.1f, 0.06f, 0.03f, 0.7f));
        _handMark = Add(new SphereMesh { Radius = 0.035f, Height = 0.07f, RadialSegments = 8, Rings = 4 }, new Color(1f, 0.72f, 0.25f));
    }

    /// <summary>Stellt einen Zylinder der Länge 1 (entlang y) zwischen zwei Punkte.</summary>
    private static void Span(MeshInstance3D mi, Vector3 a, Vector3 b)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 1e-4f) { mi.Visible = false; return; }
        var y = d / len;
        var x = Mathf.Abs(y.Y) < 0.99f ? y.Cross(Vector3.Up).Normalized() : Vector3.Right;
        var z = x.Cross(y);
        mi.Transform = new Transform3D(new Basis(x, y * len, z), (a + b) / 2f);
        mi.Visible = true;
    }

    /// <summary>Teil und Trefferpunkt unter der Maus.</summary>
    private (Piece Piece, Vector3 Point)? PieceHit(Vector2 screen)
    {
        var (o, d) = PhysRay(screen);
        if (Cast(o, o + d * 400f) is not { } hit) return null;
        var col = hit.Collider;
        // biegsamer Ast: jedes Glied gehört zum Ast (vorher nur das erste, darum ließ sich ein liegender Ast oben nicht greifen)
        var p = _pieces.FirstOrDefault(x => x.Body == col || x.Chain != null && x.Chain.Bodies.Contains(col));
        return p == null ? null : (p, hit.Position);
    }

    /// <returns>true, wenn das Ereignis zum Versuch gehörte.</returns>
    private bool HandleBauPhysik(InputEvent e)
    {
        if (_bp == null) return false;
        if (HandleBrush(e)) return true;
        if (HandleSpan(e)) return true;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb:
                // Umschalt + Klick auf ein Teil: Reihe weiterziehen (das Teil bleibt stehen); Lehmflächen greift man nicht
                // der Ort kommt vom Zeiger, nicht aus dem Ereignis: Beim Drehen ist die Maus gefangen und meldet einen anderen
                if (mb.ShiftPressed && _held == null && PieceHit(Pointer) is { Piece.Clay: null } rowHit) StartRow(PullShingle(rowHit.Piece, rowHit.Point) ?? rowHit.Piece, Pointer);
                else if (PieceHit(Pointer) is { Piece.Clay: null } hit) { if (!BuiltIn(hit.Piece)) Grab(PullShingle(hit.Piece, hit.Point) ?? hit.Piece, hit.Point); } // auf einer Dachfläche: das Bündel
                else AreaClick();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                if (_row != null) CommitRow();
                ReleasePiece();
                return true;
            case InputEventMouseButton { Pressed: true } wheel when _held != null
                && wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight:
            {
                if (_rig.RightHeld) return true; // rechte Taste unten: die Kamera zoomt (CameraRig), das Teil bleibt
                if (_span != null) return true;  // rastet gerade ein: die Stelle zeigt der Zeiger, das Rad stört nicht
                float sign = wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelLeft ? 1 : -1;
                // Beim Halten: Rad allein hebt und senkt die Hand oder stellt die Tiefe eines eingegrabenen Asts (Adrian,
                // 28.12.2026: „das mausrad die höhe vom gegenstand änder“), Umschalt+Rad dreht um die Senkrechte, Strg+Rad kippt um die Achse quer zur Blickrichtung (beides als sanfter Stoß). Windows meldet Umschalt+Rad je
                // nach Maus als waagrechtes Rad, deshalb dreht das waagrechte Rad auch.
                if (wheel.ShiftPressed && _twistActive || _twistActive && wheel.ButtonIndex is MouseButton.WheelLeft or MouseButton.WheelRight)
                    _twistRef = _twistRef.Rotated(Vector3.Up, Mathf.DegToRad(Gerüst.TwistStep) * sign);
                else if (wheel.CtrlPressed) _held.Body.AngularVelocity += (_cam.GlobalBasis.X with { Y = 0 }).Normalized() * Griff.WheelSpin * sign;
                else if (wheel.ShiftPressed || wheel.ButtonIndex is MouseButton.WheelLeft or MouseButton.WheelRight)
                    _held.Body.AngularVelocity += Vector3.Up * Griff.WheelSpin * sign;
                else if (!WheelInsert(_held, sign)) LiftHand(sign);
                return true;
            }
            // Reihe ziehen: Umschalt ist oft noch unten, das Rad zoomt trotzdem
            case InputEventMouseButton { Pressed: true, ShiftPressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } rowWheel when _row != null && !_rig.RightHeld:
                _rig.Zoom(rowWheel.ButtonIndex == MouseButton.WheelUp ? 0.9f : 1.1f);
                return true;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.F }:
                ShowWholeBuild();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } when _row != null:
                CancelRow();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true, ShiftPressed: true } ub when _held == null && PieceHit(ub.Position) is { } undo && UndoRow(undo.Piece):
                return true;
            // Teil in der Hand: kurzer Rechtsklick steckt oder bindet es, je nach Lage (Adrian, 24.12.2026: „stecken und binden mit rechter maustaste“)
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } when _held is { } inHand:
                SpacePressed(inHand);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } rb:
                // nichts gehalten: Rechtsklick auf eine Bindung löst sie
                if (rb.Pressed && (_rightLash ?? _lashHover) is { } lash && _lashings.Contains(lash)) { Unbind(lash, false); return true; }
                // nichts gehalten: Rechtsklick auf ein Feld der Baufläche nimmt es weg
                if (rb.Pressed && AreaRightClick()) return true;
                return true; // die Spielfigur geht im Versuch nicht los
            case InputEventKey { Pressed: true, Keycode: Key.Escape } when _row != null:
                CancelRow();
                return true;
            case InputEventKey { Pressed: true, Keycode: Key.Escape }:
                FinishBauPhysik();
                return true;
        }
        return false;
    }

    /// <summary>
    /// Mausweg (Bildpunkte) als waagrechter Weg des Punkts <paramref name="at"/> im Physikraum (Adrian, 23.12.2026: „mit der
    /// Maus verschiebt man XY, Mausrad Z die Höhe“): Er bewegt sich in seiner Höhe so, dass er im Bild genau den Mausweg macht,
    /// auch in der Perspektive, wo derselbe Mausweg weiter hinten weiter reicht. In flacher Sicht zum Horizont hin wächst die
    /// Tiefe höchstens um <see cref="Griff.DepthGainMax"/>, dort bleibt er hinter dem Zeiger zurück.
    /// </summary>
    private Vector3 MouseWay(Vector2 pixels, Vector3 at)
    {
        if (pixels == Vector2.Zero) return Vector3.Zero;
        var w = WorldOf(at);
        if (Depth(w) > 0.1f)
        {
            var to = _cam.UnprojectPosition(w) + pixels;
            var (o, d) = (_cam.ProjectRayOrigin(to), _cam.ProjectRayNormal(to));
            if (d.Y < -1f / Griff.DepthGainMax && o.Y > w.Y) return Flat(o + d * ((w.Y - o.Y) / d.Y) - w) * Meters;
        }
        var (right, away, perPixel, gain) = MouseAxes(w);
        return right * (pixels.X * perPixel) + away * (-pixels.Y * perPixel * gain);
    }

    /// <summary>Umkehrung von <see cref="MouseWay"/> (für Abläufe): Bildpunkte für einen waagrechten Weg des Punkts.</summary>
    private Vector2 PixelsFor(Vector3 way, Vector3 at)
    {
        var w = WorldOf(at);
        var to = w + Flat(way) / Meters;
        if (Depth(w) > 0.1f && Depth(to) > 0.1f && (to - _cam.ProjectRayOrigin(_cam.UnprojectPosition(to))).Normalized().Y < -1f / Griff.DepthGainMax)
            return _cam.UnprojectPosition(to) - _cam.UnprojectPosition(w);
        var (right, away, perPixel, gain) = MouseAxes(w);
        return new Vector2(way.Dot(right) / perPixel, -way.Dot(away) / (perPixel * gain));
    }

    /// <summary>Punkt im Physikraum an seinem Platz in der Welt (Anzeige).</summary>
    private Vector3 WorldOf(Vector3 phys) => _bpWorld + (phys - PhysOrigin) / Meters;

    /// <summary>Tiefe eines Weltpunkts vor der Kamera.</summary>
    private float Depth(Vector3 world) => (_cam.GlobalPosition - world).Dot(_cam.GlobalBasis.Z.Normalized());

    /// <summary>Welteinheiten je Bildpunkt an diesem Ort (in der Perspektive hinten mehr als vorn).</summary>
    private float UnitsPerPixel(Vector3 world)
    {
        float size = _rig.Perspective ? CameraMath.SizeAt(Mathf.Max(0.1f, Depth(world)), _rig.FieldOfView) : _cam.Size;
        return size / Mathf.Max(1f, GetViewport().GetVisibleRect().Size.Y);
    }

    private (Vector3 Right, Vector3 Away, float PerPixel, float Gain) MouseAxes(Vector3 world)
    {
        var b = _cam.GlobalBasis;
        // Neigung des Blicks auf diesen Punkt: in der Perspektive oben im Bild flacher als unten
        var sight = _rig.Perspective ? (_cam.GlobalPosition - world).Normalized() : b.Z.Normalized();
        float sin = Mathf.Clamp(sight.Y, 0.05f, 1f);
        return (Flat(b.X).Normalized(), Flat(-b.Z).Normalized(), UnitsPerPixel(world) * Meters, Mathf.Min(1f / sin, Griff.DepthGainMax));
    }

    /// <summary>Weltpunkt unter einem Bildpunkt im Baumodus: beim Halten auf der Tiefe des Teils, sonst Teil oder Boden.</summary>
    private Vector3 BuildPointAt(Vector2 screen)
    {
        if (_span != null) return _rig.OnViewPlane(screen, WorldOf(_span.Start.At));
        if (_held != null) return _rig.OnViewPlane(screen, WorldOf(_hand));
        var (o, d) = PhysRay(screen);
        return Cast(o, o + d * 400f) is { } hit ? WorldOf(hit.Position) : _rig.OnViewPlane(screen, _rig.Position);
    }

    private Vector3 MouseOnHandPlane(Vector2 screen)
    {
        var (o, d) = PhysRay(screen);
        float planeY = PhysOrigin.Y + _handY;
        float t = d.Y < -1e-4f ? (planeY - o.Y) / d.Y : float.MaxValue;
        // flache Sicht, Zeiger am Horizont: nicht weiter weg als der Bau, sonst landet das Teil im Nichts
        float far = Mathf.Max(1f, (_bpWorld - _cam.GlobalPosition).Length() * 1.6f) * Meters;
        return _rig.Perspective && (t < 0f || t > far) ? (o + d * far / 1.6f) with { Y = planeY } : o + d * t;
    }

    private void Grab(Piece p, Vector3 point)
    {
        _held = p;
        _home = new PieceHome(false, BodiesOf(p).Select(b => b.GlobalTransform).ToList(), BuriedOf(p));
        _grabPointer = Pointer;
        _grabLocal = BodyNear(p, point).GlobalTransform.AffineInverse() * point;
        _handY = point.Y - PhysOrigin.Y + (p.Stuck ? 0f : Griff.StartLift); // einen steckenden Stock nicht gleich herausziehen
        _hand = point with { Y = PhysOrigin.Y + _handY };
        _handLast = _hand;
        _handVel = Vector3.Zero;
        _still = null;
        _mouseLast = Pointer;
        _rig.TakePan();
        _autoExtra = 0f;
        (_autoFresh, _autoWait, _autoStep) = (true, false, 0);
        _twistActive = false;
        foreach (var b in BodiesOf(p)) { b.Sleeping = false; b.GravityScale = Griff.HeldGravity; b.AngularDamp = Griff.HeldAngularDamp; }
        CameraRig.HoldsPiece = true;
    }

    private void ReleasePiece()
    {
        if (_held is not { } p) return;
        // Schwung bleibt erhalten: wer schwungvoll loslässt, wirft (Adrian: „lustig, wie die Steine wegfliegen“)
        foreach (var b in BodiesOf(p)) { b.GravityScale = 1f; b.AngularDamp = p.IsLeaves ? Laub.AngularDamp : p.IsStick ? 1.5f : 1.2f; }
        p.ReleasedAt = Now;
        if (p.Stuck) p.Axis0 = -p.BuriedSign * EndBody(p, p.BuriedSign).GlobalBasis.X.Normalized(); // der Boden hält ihn, wie man ihn losließ
        if (_span == null) LayIntoForks(p);
        ForkPullOnRelease(p);
        _twistActive = false;
        _pivotFor = null;
        _held = null;
        CameraRig.HoldsPiece = false;
    }

    /// <summary>
    /// So weit (m) müsste das Teil, wie es gerade hängt und um <paramref name="shift"/> versetzt, steigen, um auf dem
    /// aufzusetzen, was dort liegt (negativ: so weit könnte es sinken). Zählt alle Stücke, auch die Gabel eines Asts.
    /// </summary>
    private float RaiseToClear(Piece h, Vector3 shift)
    {
        const float up = 4f, fall = 12f;
        // stehende Hölzer, an denen der Stock einrasten kann, hebt er nicht über sich hinweg: sonst springt er 2 m hoch
        // und woran er schon gebunden ist, auch nicht: sonst zieht ihn die Hand gleich wieder aus der Schnur
        var past = _passing.Where(x => x.A == h).Select(x => x.B)
            .Concat(_lashings.Where(l => l.A == h || l.B == h).Select(l => l.A == h ? l.B : l.A));
        var own = RidsOf(BodiesOf(h).Concat(past.SelectMany(BodiesOf))).ToList();
        var space = _cam.GetWorld3D().DirectSpaceState;
        float need = up - fall;
        foreach (var b in BodiesOf(h))
            foreach (var cs in b.GetChildren().OfType<CollisionShape3D>())
            {
                var at = b.GlobalTransform * cs.Transform;
                at.Origin += shift + Vector3.Up * up;
                need = Mathf.Max(need, up - fall * space.FreeShare(cs.Shape, at, Vector3.Down * fall, own));
            }
        return need;
    }

    /// <summary>
    /// Höhe von selbst: Die Hand hält das Teil knapp über dem, was darunter liegt. Wer etwas unter einem Dach oder aus einem
    /// Stapel greift, zieht es erst auf gleicher Höhe hervor; gehoben wird, sobald nichts mehr darüber ist.
    /// </summary>
    private void AutoHeight(Piece h, Vector3 grab, float freq, float dt)
    {
        if (_autoStep++ % Griff.AutoEvery == 0)
        {
            float need = RaiseToClear(h, Flat(_hand - grab));
            if (_autoFresh) { _autoFresh = false; _autoWait = need > Griff.UnderCover; }
            else if (_autoWait) _autoWait = need > Griff.UnderCover;
            // das Teil hängt um den Rest seines Gewichts unter der Hand durch
            float sag = (1f - Griff.Support) * 9.8f / (freq * freq);
            _autoGoal = grab.Y - PhysOrigin.Y + need + Griff.AutoGap + sag + _autoExtra;
        }
        if (_autoWait) return;
        _handY = Mathf.Lerp(_handY, Mathf.Clamp(_autoGoal, HandMin, Griff.MaxHand), 1f - Mathf.Exp(-6f * dt));
        _hand.Y = PhysOrigin.Y + _handY;
    }

    /// <summary>
    /// Eine Raste am Mausrad: Die Hand geht sofort mit. Im automatischen Modus bleibt der Aufschlag über dem, was darunter
    /// liegt, bis zum Loslassen; ganz unten liegt das Teil auf.
    /// </summary>
    private void LiftHand(float sign)
    {
        _heightShownUntil = Now + 1.5;
        float step = sign * Griff.WheelLift;
        if (_autoLift)
        {
            if (sign > 0 && !_autoWait && _autoGoal >= Griff.MaxHand) return; // ganz oben: nicht heimlich weiterzählen
            float extra = sign > 0 && _autoExtra < 0f ? Griff.WheelLift : Mathf.Clamp(_autoExtra + step, -Griff.AutoGap, Griff.MaxHand);
            float change = extra - _autoExtra;
            _autoExtra = extra;
            _autoGoal += change;
            if (!_autoWait) step = change; // liegt es noch unter etwas, bewegt das Rad die Hand frei
        }
        _handY = Mathf.Clamp(_handY + step, HandMin, Griff.MaxHand);
    }

    /// <summary>Feder vom Packpunkt zur Hand, jeden Physikschritt.</summary>
    private void DriveHeld(float dt)
    {
        var h = _held!;
        var body = BodyAt(h, _grabLocal); // biegsamer Ast: die Hand fasst das Glied, an dem sie greift
        var mouse = Pointer;
        var grab = body.GlobalTransform * _grabLocal;
        bool upright = UprightHold(h);
        if (upright) grab = body.GlobalTransform * new Vector3(_grabLocal.X, 0, 0); // an der Achse: Drehen um die eigene Achse zieht nicht an der Hand

        // Die Maus schiebt die Hand waagrecht um ihren Weg seit dem letzten Schritt. Ändert sich die Höhe, bleibt die Hand
        // waagrecht stehen. Dreht oder verschiebt man die Sicht mit der Maus, bleibt sie ganz stehen; bei WASD geht sie mit.
        var way = _rig.Busy ? Vector3.Zero : MouseWay(mouse - _mouseLast, h.Stuck && _pivotFor == h ? _pivotAim : _hand);
        way += _rig.TakePan() * Meters;
        _mouseLast = mouse;
        if (!h.Stuck) _hand = (_hand + way) with { Y = PhysOrigin.Y + _handY };
        if (h.Stuck) PivotStuck(h, grab, way);
        else _pivotFor = null;

        float m = MassOf(h);
        float w = Griff.Frequency * Mathf.Pow(Griff.RefMass / m, Griff.MassExponent);
        if (_autoLift && !h.Stuck && _dig == null && !_rig.Busy) AutoHeight(h, grab, w, dt);

        // Rechte oder mittlere Taste unten: Das Teil bleibt stehen, wo es ist, auch wenn es der Hand noch hinterherkam oder
        // pendelte. Sonst springt beim Klicken die Vorschau um, und statt zu binden würde eingegraben.
        var target = _hand;
        if (!_rig.Busy || h.Stuck || _dig != null) _still = null;
        else
        {
            _still ??= grab + Vector3.Up * ((1f - Griff.Support) * 9.8f / (w * w)); // so viel hängt es unter der Hand durch
            target = _still.Value;
            float calm = Mathf.Exp(-Griff.BusyCalm * dt);
            foreach (var b in BodiesOf(h)) { b.AngularVelocity *= calm; b.LinearVelocity *= calm; }
        }

        var vNow = (_hand - _handLast) / dt;
        _handLast = _hand;
        _handVel = _still != null ? Vector3.Zero : _handVel.Lerp(vNow, 1f - Mathf.Exp(-25f * dt));
        float fMax = Mathf.Max(Griff.MinMaxForce, Griff.MaxForce);
        // Hand als weiche Zwangsbedingung mit implizitem Schritt (wirksame Masse am Packpunkt statt der ganzen Masse):
        // das Teil schwingt am Griff nach, schießt aber nie in einem Schritt über
        var sb = new Soft(body);
        sb.Push(grab, Vector3.Up * (Griff.Support * m * 9.8f * dt)); // Tragen am Packpunkt: das Teil hängt darunter
        var acc = Vector3.Zero;
        SolvePoint(sb, null, grab, target, _handVel, Softness.Of(w, Griff.Damping, dt), ref acc, fMax * dt);
        sb.Write();
        if (body.LinearVelocity.Length() > Griff.MaxSpeed) body.LinearVelocity = body.LinearVelocity.Normalized() * Griff.MaxSpeed;
        body.Sleeping = false;
    }

    /// <summary>Seil vom Packpunkt zur Hand, Lot vom Teil zum Boden, Landefleck.</summary>
    private void UpdateGriffAnzeige()
    {
        _noteLabel.Visible = Now < _noteUntil && _notePiece != null && _pieces.Contains(_notePiece);
        if (_noteLabel.Visible) _noteLabel.Position = _notePiece!.Body.GlobalPosition - PhysOrigin + new Vector3(0, 0.45f, 0);
        if (_held is not { } h || _span != null)
        {
            _landing.Visible = _rope.Visible = _plumb.Visible = _handMark.Visible = _crossX.Visible = _crossZ.Visible = false;
            UpdateWaterMark(default, default, false);
            _heightLabel.Visible = _span == null && ShowDepth();
            return;
        }
        var grab = At(h, _grabLocal) - PhysOrigin;
        var hand = _hand - PhysOrigin;
        var pos = h.Body.GlobalPosition;
        Span(_rope, grab, hand);
        _handMark.Position = hand;
        _handMark.Visible = true;
        var gw = grab + PhysOrigin;
        if (_cam.GetWorld3D().DirectSpaceState.Ray(gw, gw + Vector3.Down * 6f, exclude: RidsOf(BodiesOf(h))) is { } below)
        {
            var hp = below.Position - PhysOrigin;
            // Lot vom Griff: wie hoch die Hand über dem hängt, was darunter liegt; am Fuß ein Kreuz in die Mausrichtungen
            Span(_plumb, grab, hp);
            UpdateWaterMark(grab, hp, true);
            var (right, away, _, _) = MouseAxes(WorldOf(hp + PhysOrigin));
            var foot = hp + new Vector3(0, 0.008f, 0);
            Span(_crossX, foot - right * Griff.CrossHalf, foot + right * Griff.CrossHalf);
            Span(_crossZ, foot - away * Griff.CrossHalf, foot + away * Griff.CrossHalf);
            _crossX.Visible = _crossZ.Visible = !h.Stuck;
            // Höhe in Metern neben dem Teil, beim Halten immer: Abstand der Unterkante zu dem, was darunter liegt
            float bottom = BodiesOf(h).Min(b => { var t = b.GlobalTransform; return h.Points.Min(pt => (t * pt).Y); }) - PhysOrigin.Y;
            _heightLabel.Visible = true;
            _heightLabel.Text = $"{Mathf.Max(0f, bottom - hp.Y):0.00} m";
            _heightLabel.Position = grab + new Vector3(0, 0.25f, 0);
            float size = h.IsStick ? 0.35f : h.Points.Max(pt => new Vector2(pt.X, pt.Z).Length()) * 1.6f;
            _landing.Position = hp + new Vector3(0, 0.006f, 0);
            _landing.Scale = new Vector3(size, 1, size);
            _landing.Visible = !h.Stuck;
        }
        else { _landing.Visible = _plumb.Visible = _heightLabel.Visible = _crossX.Visible = _crossZ.Visible = false; UpdateWaterMark(grab, grab, false); }
        if (ShowDepth()) _plumb.Visible = _landing.Visible = _crossX.Visible = _crossZ.Visible = false;
    }
}
