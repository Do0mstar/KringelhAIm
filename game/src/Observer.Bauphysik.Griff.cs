using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Greifen im Bau-Versuch (Adrian, 22.12.2026: „als würde man den Ast greifen und mit so 'n bisschen janky Physics
/// irgendwo hinziehen“, „'ne Gravitation, dass man das nach oben ziehen muss“): Das Teil wird am Klickpunkt gepackt, eine
/// gedämpfte Feder mit begrenzter Kraft zieht diesen Punkt zur Hand. Die Drehung ist frei, die Schwerkraft wirkt weiter:
/// Ein am Ende gepackter Stock hängt herunter und richtet sich beim Ziehen nach Zugrichtung und Tempo aus, schwere Steine
/// hängen tiefer und ziehen träger hinterher. Die Maus schiebt die Hand waagrecht (rechts/links im Bild, hoch/runter weg von der Kamera und zu ihr hin), das Rad hebt
/// und senkt sie.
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
        public static float DepthGainMax = 2.0f;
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
        /// <summary>Höchsttempo des gehaltenen Teils (m/s): schnell genug zum Werfen, aber kein Davonschießen.</summary>
        public static float MaxSpeed = 9f;
        /// <summary>So weit über dem Packpunkt beginnt die Hand (m): das Teil hebt sich beim Packen ein wenig.</summary>
        public static float StartLift = 0.12f;
        /// <summary>Höchste und tiefste Handhöhe (m über der Fläche).</summary>
        public static float MinHand = 0.02f, MaxHand = 5f; // hoch genug für einen First über eingegrabene Äste, auch auf einer zweiten Ebene
        /// <summary>Automatisch heben: so weit über dem, was unter der Hand liegt, hält die Hand das Teil (m).</summary>
        public static float AutoGap = 0.08f;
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
    private bool _autoLift;          // Umschalter „Heben: automatisch“
    private float _autoExtra;        // im automatischen Modus mit Umschalt+Rad zusätzlich eingestellte Höhe (m)
    private double _heightShownUntil; // Höhe neben dem Teil zeigen, solange sie sich ändert
    private Label3D _heightLabel = null!, _noteLabel = null!;
    private double _noteUntil;
    private Button _bpLiftMode = null!;

    private void CreateGriffUi(VBoxContainer box)
    {
        _bpLiftMode = new Button { FocusMode = Control.FocusModeEnum.None, ToggleMode = true, Text = "Heben: von Hand" };
        _bpLiftMode.Toggled += on => { _autoLift = on; _bpLiftMode.Text = on ? "Heben: automatisch" : "Heben: von Hand"; _bpShown = ""; };
        box.AddChild(_bpLiftMode);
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
        var hit = Cast(o, o + d * 400f);
        if (hit.Count == 0) return null;
        var col = hit["collider"].AsGodotObject();
        // biegsamer Ast: jedes Glied gehört zum Ast (vorher nur das erste, darum ließ sich ein liegender Ast oben nicht greifen)
        var p = _pieces.FirstOrDefault(x => x.Body == col || x.Chain != null && x.Chain.Bodies.Contains(col));
        return p == null ? null : (p, (Vector3)hit["position"]);
    }

    /// <returns>true, wenn das Ereignis zum Versuch gehörte.</returns>
    private bool HandleBauPhysik(InputEvent e)
    {
        if (_bp == null) return false;
        if (HandleBrush(e)) return true;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb:
                // Umschalt + Klick auf ein Teil: Reihe weiterziehen (das Teil bleibt stehen); Lehmflächen greift man nicht
                if (mb.ShiftPressed && _held == null && PieceHit(mb.Position) is { Piece.Clay: null } rowHit) StartRow(PullShingle(rowHit.Piece, rowHit.Point) ?? rowHit.Piece, mb.Position);
                else if (PieceHit(mb.Position) is { Piece.Clay: null } hit) Grab(PullShingle(hit.Piece, hit.Point) ?? hit.Piece, hit.Point); // auf einer Dachfläche: das Bündel
                else AreaClick();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                if (_row != null) CommitRow();
                ReleasePiece();
                return true;
            case InputEventMouseButton { Pressed: true } wheel when _held != null
                && wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight:
            {
                float sign = wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelLeft ? 1 : -1;
                // Beim Halten (Adrian 22.12.2026): Rad allein hebt und senkt die Hand, Umschalt+Rad dreht um die Senkrechte,
                // Strg+Rad kippt um die Achse quer zur Blickrichtung (beides als sanfter Stoß). Windows meldet Umschalt+Rad je
                // nach Maus als waagrechtes Rad, deshalb dreht das waagrechte Rad auch.
                if (wheel.ShiftPressed && _twistActive || _twistActive && wheel.ButtonIndex is MouseButton.WheelLeft or MouseButton.WheelRight)
                    _twistRef = _twistRef.Rotated(Vector3.Up, Mathf.DegToRad(Gerüst.TwistStep) * sign);
                else if (wheel.CtrlPressed) _held.Body.AngularVelocity += (_cam.GlobalBasis.X with { Y = 0 }).Normalized() * Griff.WheelSpin * sign;
                else if (wheel.ShiftPressed || wheel.ButtonIndex is MouseButton.WheelLeft or MouseButton.WheelRight)
                    _held.Body.AngularVelocity += Vector3.Up * Griff.WheelSpin * sign;
                else if (!WheelInsert(_held, sign))
                {
                    if (_autoLift) _autoExtra = Mathf.Clamp(_autoExtra + sign * Griff.WheelLift, 0f, Griff.MaxHand);
                    else _handY = Mathf.Clamp(_handY + sign * Griff.WheelLift, HandMin, Griff.MaxHand);
                    _heightShownUntil = Now + 1.5;
                }
                return true;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } when _row != null:
                CancelRow();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true, ShiftPressed: true } ub when _held == null && PieceHit(ub.Position) is { } undo && UndoRow(undo.Piece):
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } rb:
                // nichts gehalten: Rechtsklick auf eine Bindung löst sie
                if (_held == null && rb.Pressed && _lashHover is { } lash) { Unbind(lash, false); return true; }
                // nichts gehalten: Rechtsklick auf ein Feld der Baufläche nimmt es weg
                if (_held == null && rb.Pressed && AreaRightClick()) return true;
                return true; // die Spielfigur geht im Versuch nicht los (beim Halten tut die rechte Maustaste nichts)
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
    /// Mausweg (Bildpunkte) als Weg der Hand auf dem Boden (Adrian, 23.12.2026: „mit der Maus verschiebt man XY, Mausrad Z die
    /// Höhe“): rechts/links waagrecht nach rechts/links im Bild, hoch/runter von der Kamera weg/zu ihr hin. Die Höhe der Hand
    /// spielt keine Rolle; flache Sicht verstärkt die Tiefe höchstens um <see cref="Griff.DepthGainMax"/>.
    /// </summary>
    private Vector3 MouseWay(Vector2 pixels)
    {
        var (right, away, perPixel, gain) = MouseAxes();
        return right * (pixels.X * perPixel) + away * (-pixels.Y * perPixel * gain);
    }

    /// <summary>Umkehrung von <see cref="MouseWay"/> (für Abläufe): Bildpunkte für einen waagrechten Weg der Hand.</summary>
    private Vector2 PixelsFor(Vector3 way)
    {
        var (right, away, perPixel, gain) = MouseAxes();
        return new Vector2(way.Dot(right) / perPixel, -way.Dot(away) / (perPixel * gain));
    }

    private (Vector3 Right, Vector3 Away, float PerPixel, float Gain) MouseAxes()
    {
        var b = _cam.GlobalBasis;
        var right = Flat(b.X).Normalized();
        var away = Flat(-b.Z).Normalized();
        float perPixel = _cam.Size * Meters / Mathf.Max(1f, GetViewport().GetVisibleRect().Size.Y);
        float sinTilt = Mathf.Clamp(b.Z.Normalized().Y, 0.05f, 1f);
        return (right, away, perPixel, Mathf.Min(1f / sinTilt, Griff.DepthGainMax));
    }

    private Vector3 MouseOnHandPlane(Vector2 screen)
    {
        var (o, d) = PhysRay(screen);
        float planeY = PhysOrigin.Y + _handY;
        return Mathf.Abs(d.Y) > 1e-4f ? o + d * ((planeY - o.Y) / d.Y) : _hand;
    }

    private void Grab(Piece p, Vector3 point)
    {
        _held = p;
        _grabLocal = BodyNear(p, point).GlobalTransform.AffineInverse() * point;
        _handY = point.Y - PhysOrigin.Y + (p.Stuck ? 0f : Griff.StartLift); // einen steckenden Stock nicht gleich herausziehen
        _hand = point with { Y = PhysOrigin.Y + _handY };
        _handLast = _hand;
        _handVel = Vector3.Zero;
        _mouseLast = _scriptMouse ?? GetViewport().GetMousePosition();
        _autoExtra = 0f;
        _twistActive = false;
        foreach (var b in BodiesOf(p)) { b.Sleeping = false; b.GravityScale = Griff.HeldGravity; b.AngularDamp = Griff.HeldAngularDamp; }
        CameraRig.WheelLocked = true;
    }

    private void ReleasePiece()
    {
        if (_held is not { } p) return;
        // Schwung bleibt erhalten: wer schwungvoll loslässt, wirft (Adrian: „lustig, wie die Steine wegfliegen“)
        foreach (var b in BodiesOf(p)) { b.GravityScale = 1f; b.AngularDamp = p.IsLeaves ? Laub.AngularDamp : p.IsStick ? 1.5f : 1.2f; }
        p.ReleasedAt = Now;
        if (p.Stuck) p.Axis0 = -p.BuriedSign * EndBody(p, p.BuriedSign).GlobalBasis.X.Normalized(); // der Boden hält ihn, wie man ihn losließ
        ForkPullOnRelease(p);
        _twistActive = false;
        _pivotFor = null;
        _held = null;
        CameraRig.WheelLocked = false;
    }

    /// <summary>Mittelpunkt-Höhe, auf der das Teil in seiner jetzigen Drehung über <paramref name="at"/> aufsetzen würde.</summary>
    private float LandingY(Piece h, Vector3 at)
    {
        var cs = h.Body.GetChild<CollisionShape3D>(0);
        const float top = 4f, fall = 8f;
        var q = new PhysicsShapeQueryParameters3D
        {
            Shape = cs.Shape, Transform = new Transform3D(h.Body.GlobalBasis.Orthonormalized(), at with { Y = PhysOrigin.Y + top }) * cs.Transform,
            Motion = Vector3.Down * fall, Exclude = new Godot.Collections.Array<Rid>(BodiesOf(h).Select(b => b.GetRid())),
        };
        var r = _cam.GetWorld3D().DirectSpaceState.CastMotion(q);
        return r[0] >= 1f ? PhysOrigin.Y : PhysOrigin.Y + top - fall * r[0];
    }

    /// <summary>Feder vom Packpunkt zur Hand, jeden Physikschritt.</summary>
    private void DriveHeld(float dt)
    {
        var h = _held!;
        var body = BodyAt(h, _grabLocal); // biegsamer Ast: die Hand fasst das Glied, an dem sie greift
        var mouse = _scriptMouse ?? GetViewport().GetMousePosition();
        var grab = body.GlobalTransform * _grabLocal;
        bool upright = UprightHold(h);
        if (upright) grab = body.GlobalTransform * new Vector3(_grabLocal.X, 0, 0); // an der Achse: Drehen um die eigene Achse zieht nicht an der Hand

        // Die Maus schiebt die Hand waagrecht um ihren Weg seit dem letzten Schritt; die Höhe stellt nur das Rad. Ändert sich
        // die Höhe, bleibt die Hand waagrecht stehen. Dreht sich die Sicht (mittlere Maustaste), schiebt der Zeiger nichts.
        var way = CameraRig.Turning ? Vector3.Zero : MouseWay(mouse - _mouseLast);
        _mouseLast = mouse;
        if (!h.Stuck) _hand = (_hand + way) with { Y = PhysOrigin.Y + _handY };
        if (h.Stuck) PivotStuck(h, grab, way);
        else _pivotFor = null;

        if (_autoLift && !h.Stuck)
        {
            // weich über das heben, was unter der Hand liegt: Teil in jetziger Drehung dort absetzen, Packpunkt darüber
            float rest = LandingY(h, _hand) + (grab.Y - body.GlobalPosition.Y);
            float want = rest + Griff.AutoGap + _autoExtra - PhysOrigin.Y;
            _handY = Mathf.Lerp(_handY, Mathf.Clamp(want, HandMin, Griff.MaxHand), 1f - Mathf.Exp(-6f * dt));
            _hand.Y = PhysOrigin.Y + _handY;
        }

        var vNow = (_hand - _handLast) / dt;
        _handLast = _hand;
        _handVel = _handVel.Lerp(vNow, 1f - Mathf.Exp(-25f * dt));
        float m = MassOf(h);
        float w = Griff.Frequency * Mathf.Pow(Griff.RefMass / m, Griff.MassExponent);
        float fMax = Mathf.Max(Griff.MinMaxForce, Griff.MaxForce);
        // Hand als weiche Zwangsbedingung mit implizitem Schritt (wirksame Masse am Packpunkt statt der ganzen Masse):
        // das Teil schwingt am Griff nach, schießt aber nie in einem Schritt über
        var sb = new Soft(body);
        sb.Push(grab, Vector3.Up * (Griff.Support * m * 9.8f * dt)); // Tragen am Packpunkt: das Teil hängt darunter
        var acc = Vector3.Zero;
        SolvePoint(sb, null, grab, _hand, _handVel, Softness.Of(w, Griff.Damping, dt), ref acc, fMax * dt);
        sb.Write();
        if (body.LinearVelocity.Length() > Griff.MaxSpeed) body.LinearVelocity = body.LinearVelocity.Normalized() * Griff.MaxSpeed;
        body.Sleeping = false;
    }

    /// <summary>Seil vom Packpunkt zur Hand, Lot vom Teil zum Boden, Landefleck.</summary>
    private void UpdateGriffAnzeige()
    {
        _noteLabel.Visible = Now < _noteUntil && _notePiece != null && _pieces.Contains(_notePiece);
        if (_noteLabel.Visible) _noteLabel.Position = _notePiece!.Body.GlobalPosition - PhysOrigin + new Vector3(0, 0.45f, 0);
        if (_held is not { } h)
        {
            _landing.Visible = _rope.Visible = _plumb.Visible = _handMark.Visible = _crossX.Visible = _crossZ.Visible = false;
            UpdateWaterMark(default, default, false);
            _heightLabel.Visible = ShowDepth();
            return;
        }
        var grab = At(h, _grabLocal) - PhysOrigin;
        var hand = _hand - PhysOrigin;
        var pos = h.Body.GlobalPosition;
        Span(_rope, grab, hand);
        _handMark.Position = hand;
        _handMark.Visible = true;
        var gw = grab + PhysOrigin;
        var q = PhysicsRayQueryParameters3D.Create(gw, gw + Vector3.Down * 6f);
        q.Exclude = new Godot.Collections.Array<Rid>(BodiesOf(h).Select(b => b.GetRid()));
        var below = _cam.GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (below.Count > 0)
        {
            var hp = (Vector3)below["position"] - PhysOrigin;
            // Lot vom Griff: wie hoch die Hand über dem hängt, was darunter liegt; am Fuß ein Kreuz in die Mausrichtungen
            Span(_plumb, grab, hp);
            UpdateWaterMark(grab, hp, true);
            var (right, away, _, _) = MouseAxes();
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
