using System;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Schrägkamera. Außerhalb des Baumodus orthografisch (2,5D), im Baumodus mit leichter Perspektive (<see cref="Perspective"/>).
/// Rechte Maustaste ziehen = drehen und neigen, mittlere ziehen = verschieben (der gegriffene Punkt bleibt unter dem Zeiger),
/// Mausrad = zum Zeiger zoomen, WASD/Pfeile = schwenken, Q/E = weich um 90° drehen (Adrian, 24.12.2026: Kamera war beim
/// Testen die größte Hürde). Ein kurzer Rechtsklick ohne Ziehen kommt beim Loslassen als <see cref="ShortRightClick"/>.
/// Von selbst bewegt sich die Kamera nie.
/// </summary>
/// <remarks>
/// <c>Camera3D.Size</c> ist in beiden Projektionen die Bildhöhe am Blickpunkt (Lage dieses Knotens): In der Perspektive
/// folgt daraus der Abstand. Wer die Größe setzt, muss sich um die Projektion nicht kümmern.
/// </remarks>
public partial class CameraRig : Node3D
{
    [Export] public float PanSpeed { get; set; } = 25f;
    [Export] public float Pitch { get; set; } = -35.264f; // klassischer Isometrie-Winkel, auch die gewohnte Sicht
    [Export] public float MinSize { get; set; } = 4f;
    [Export] public float MaxSize { get; set; } = 130f;
    /// <summary>Neigung nach unten (Grad): fast waagrecht bis fast senkrecht.</summary>
    [Export] public float MinTilt { get; set; } = 12f;
    [Export] public float MaxTilt { get; set; } = 85f;
    /// <summary>Sichtfeld (Grad, senkrecht) im Baumodus: klein = kaum Perspektive, groß = viel.</summary>
    [Export] public float FieldOfView { get; set; } = 28f;
    /// <summary>Grad je Bildpunkt beim Ziehen mit der rechten Taste.</summary>
    [Export] public float DragDegPerPixel { get; set; } = 0.3f;
    /// <summary>Erst nach so viel Weg (Bildpunkte) dreht die rechte Taste; darunter bleibt es ein Rechtsklick.</summary>
    [Export] public float ClickSlack { get; set; } = 6f;
    /// <summary>Orthografisch: Abstand der Kamera vom Drehpunkt bei gewohnter Neigung und bei flachster (näher: Hügel davor stören weniger).</summary>
    [Export] public float Distance { get; set; } = 80f;
    [Export] public float FlatDistance { get; set; } = 30f;

    private enum Gesture { None, RightDown, Turn, Pan }

    private Camera3D _cam = null!;
    private float _yaw = 45f, _targetYaw = 45f;
    private float _tilt, _targetTilt;
    private Vector3 _pivot;
    private bool _perspective;
    private Gesture _gesture;
    private Vector2 _pressAt, _travel;
    private InputEventMouseButton? _press;
    private bool _captured;
    private bool _warping;                  // Zeiger ist zurückgesetzt, die Maus hat sich seitdem noch nicht gemeldet
    private Vector3 _grabbed;                   // beim Verschieben: dieser Weltpunkt bleibt unter dem Zeiger
    private bool _panFlat;
    private Vector2 _panLast;
    private const float HorizonDip = -0.1f;     // Strahlen flacher als das treffen den Boden zu weit weg
    private Vector3 _panned;                    // Weg durch WASD seit dem letzten TakePan
    private (Vector3 Focus, float Size, float Tilt)? _goal;

    /// <summary>Weltpunkt unter einem Bildpunkt; danach richten sich Zoom und Verschieben. Kommt vom Observer.</summary>
    public Func<Vector2, Vector3>? PointAt { get; set; }

    /// <summary>Drehpunkt der Sicht (Baumodus: Teil in der Hand oder Bau); null = Blickpunkt.</summary>
    public Func<Vector3>? PivotSource { get; set; }

    /// <summary>Gespielte Maus der Abläufe statt der echten; dann wird der echte Zeiger auch nicht eingefangen.</summary>
    public Func<Vector2?>? ScriptPointer { get; set; }

    /// <summary>Umschalt + rechte Taste gehört gerade dem Lehm-Pinsel (kratzen), nicht der Kamera.</summary>
    public Func<bool>? ShiftRightTaken { get; set; }

    /// <summary>Rechte Taste kurz gedrückt, ohne zu ziehen: kommt beim Loslassen, mit Ort und Zusatztasten des Drückens.</summary>
    public event Action<InputEventMouseButton>? ShortRightClick;

    /// <summary>Rechte Taste ist gerade gedrückt worden; ob es ein Klick oder ein Ziehen wird, steht noch nicht fest.</summary>
    public event Action? RightDown;

    /// <summary>Es wird von Hand verschoben.</summary>
    public event Action? PanStarted;

    /// <summary>Im Bau-Versuch wird ein Teil gehalten: Das Mausrad gehört dem Teil, gezoomt wird mit gedrückter rechter Taste.</summary>
    public static bool HoldsPiece { get; set; }

    /// <summary>Rechte Taste ist unten: Das Mausrad zoomt immer, auch mit einem Teil in der Hand.</summary>
    public bool RightHeld => _gesture is Gesture.RightDown or Gesture.Turn;

    private bool _zoomedInPress; // während dieses Drucks der rechten Taste gezoomt: Loslassen ist dann kein Klick

    /// <summary>Rechte oder mittlere Taste ist unten: Die Maus bewegt die Sicht, ein gehaltenes Teil bleibt stehen.</summary>
    public bool Busy => _gesture != Gesture.None;

    /// <summary>Dreht sich die Sicht gerade durch Ziehen?</summary>
    public bool Dragging => _gesture == Gesture.Turn;

    public float Yaw => _yaw;
    public float Tilt => _tilt;

    /// <summary>Leichte Perspektive (Baumodus) statt Parallelsicht; die Bildhöhe am Blickpunkt bleibt dabei gleich.</summary>
    public bool Perspective
    {
        get => _perspective;
        set
        {
            _perspective = value;
            _cam.Fov = FieldOfView;
            _cam.Projection = value ? Camera3D.ProjectionType.Perspective : Camera3D.ProjectionType.Orthogonal;
            Apply();
        }
    }

    /// <summary>Der Zeiger, wie ihn das Spiel sehen soll: beim Drehen bleibt er, wo gedrückt wurde.</summary>
    public Vector2 Pointer => ScriptPointer?.Invoke() ?? (_captured || _warping ? _pressAt : GetViewport().GetMousePosition());

    public override void _Ready()
    {
        _cam = GetNode<Camera3D>("Camera3D");
        _tilt = _targetTilt = -Pitch;
        Perspective = false;
    }

    public override void _Process(double delta)
    {
        var input = new Vector2(
            Input.GetAxis("ui_left", "ui_right") + (Input.IsKeyPressed(Key.D) ? 1 : 0) - (Input.IsKeyPressed(Key.A) ? 1 : 0),
            Input.GetAxis("ui_up", "ui_down") + (Input.IsKeyPressed(Key.S) ? 1 : 0) - (Input.IsKeyPressed(Key.W) ? 1 : 0));
        if (input != Vector2.Zero)
        {
            _goal = null;
            var basis = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(_yaw), 0));
            var move = basis * new Vector3(input.X, 0, input.Y) * PanSpeed * (_cam.Size / 40f) * (float)delta;
            Position += move;
            if (_gesture != Gesture.Pan) _panned += move;
        }

        float k = 1f - Mathf.Exp(-10f * (float)delta);
        if (_goal is { } goal)
        {
            // weich zum Ziel (Taste F im Baumodus)
            bool near = Position.DistanceTo(goal.Focus) < 0.002f * goal.Size && Mathf.Abs(_cam.Size - goal.Size) < 0.002f * goal.Size && Mathf.Abs(_tilt - goal.Tilt) < 0.05f;
            float g = near ? 1f : k;
            Position = Position.Lerp(goal.Focus, g);
            _cam.Size = Mathf.Lerp(_cam.Size, goal.Size, g);
            _tilt = _targetTilt = Mathf.Lerp(_tilt, goal.Tilt, g);
            _targetYaw = _yaw;
            if (near) _goal = null;
        }
        else if (_gesture != Gesture.Turn)
        {
            // Q/E weich nachführen; beim Ziehen folgt die Sicht der Maus direkt
            float yaw = Mathf.Abs(_targetYaw - _yaw) < 0.01f ? _targetYaw : Mathf.Lerp(_yaw, _targetYaw, k);
            float tilt = Mathf.Abs(_targetTilt - _tilt) < 0.01f ? _targetTilt : Mathf.Lerp(_tilt, _targetTilt, k);
            if (yaw != _yaw || tilt != _tilt) TurnTo(yaw, tilt);
        }
        Apply();
        if (_gesture == Gesture.Pan) PanStep();
    }

    /// <summary>Läuft gerade eine Bewegung mit der Maus, sieht die Kamera Weg und Loslassen vor allem anderen, auch über Tafeln.</summary>
    public override void _Input(InputEvent e)
    {
        if (_warping && e is InputEventMouseMotion) _warping = false;
        switch (e)
        {
            // Loslassen nie verschlucken: die Oberfläche zählt mit, welche Tasten unten sind
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false } when _gesture is Gesture.RightDown or Gesture.Turn:
            {
                var press = _press;
                bool click = _gesture == Gesture.RightDown && !_zoomedInPress;
                EndGesture();
                if (click && press != null) ShortRightClick?.Invoke(press);
                return;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: false } when _gesture == Gesture.Pan:
                PanStep();
                EndGesture();
                return;
            case InputEventMouseMotion motion when _gesture == Gesture.RightDown:
                _travel += motion.Relative;
                if (_travel.Length() < ClickSlack) return;
                _gesture = Gesture.Turn;
                _goal = null;
                _pivot = PivotSource?.Invoke() ?? Position;
                _targetYaw = _yaw;
                _targetTilt = _tilt;
                // Zeiger einfangen: kein Anschlag am Bildrand, und nachher liegt er wieder dort, wo er war
                if (ScriptPointer?.Invoke() == null) { _captured = true; Input.MouseMode = Input.MouseModeEnum.Captured; }
                GetViewport().SetInputAsHandled();
                return;
            case InputEventMouseMotion motion when _gesture == Gesture.Turn:
                TurnTo(_yaw - motion.Relative.X * DragDegPerPixel, Mathf.Clamp(_tilt + motion.Relative.Y * DragDegPerPixel, MinTilt, MaxTilt));
                _targetYaw = _yaw;
                _targetTilt = _tilt;
                Apply();
                GetViewport().SetInputAsHandled();
                return;
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right or MouseButton.Middle } mb:
                BeginGesture(mb);
                return;
            case InputEventMouseButton { Pressed: true } mb:
                Wheel(mb);
                return;
            case InputEventKey { Pressed: true, Echo: false } k:
                if (k.Keycode is not (Key.Q or Key.E) || _gesture == Gesture.Turn) return;
                // weich um 90° vom jetzigen Winkel aus
                _goal = null;
                _pivot = PivotSource?.Invoke() ?? Position;
                _targetYaw += k.Keycode == Key.Q ? -90f : 90f;
                return;
        }
    }

    /// <summary>Rechte oder mittlere Taste gedrückt. Auch vom Baukasten aus, solange dort noch die linke Taste festgehalten wird.</summary>
    public void BeginGesture(InputEventMouseButton mb)
    {
        if (_gesture != Gesture.None) return;
        if (mb.ButtonIndex == MouseButton.Right)
        {
            if (mb.ShiftPressed && ShiftRightTaken?.Invoke() == true) return;
            _pressAt = Pointer;
            _travel = Vector2.Zero;
            _press = new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Right, Pressed = true, Position = _pressAt, GlobalPosition = _pressAt,
                ShiftPressed = mb.ShiftPressed, CtrlPressed = mb.CtrlPressed, AltPressed = mb.AltPressed,
            };
            _gesture = Gesture.RightDown;
            _zoomedInPress = false;
            RightDown?.Invoke();
        }
        else
        {
            _goal = null;
            _targetYaw = _yaw;
            _targetTilt = _tilt;
            _pressAt = Pointer;
            _grabbed = Reachable(_pressAt);
            _panLast = _pressAt;
            _panFlat = _cam.ProjectRayNormal(_pressAt).Y > HorizonDip || _cam.ProjectRayOrigin(_pressAt).Y <= _grabbed.Y;
            _gesture = Gesture.Pan;
            PanStarted?.Invoke();
        }
    }

    private void EndGesture()
    {
        _gesture = Gesture.None;
        _press = null;
        if (!_captured) return;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GetViewport().WarpMouse(_pressAt);
        _captured = false;
        _warping = true; // bis die Maus sich wieder meldet, kennt das Fenster noch den Ort von vor dem Zurücksetzen
    }

    public override void _Notification(int what)
    {
        // Fenster gewechselt oder Pausemenü: das Loslassen käme nicht mehr an, der Zeiger bliebe gefangen
        if (what == NotificationApplicationFocusOut || what == NotificationPaused || what == NotificationExitTree) if (_gesture != Gesture.None) EndGesture();
    }

    /// <summary>Mausrad: zum Zeiger zoomen. Umschalt+Rad gehört den Werkzeugen, mit einem Teil in der Hand gehört
    /// das Rad dem Teil, außer die rechte Taste ist unten (Adrian, 28.12.2026).</summary>
    public void Wheel(InputEventMouseButton mb)
    {
        if (mb.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown)) return;
        if (RightHeld) _zoomedInPress = true;
        else if (mb.ShiftPressed || HoldsPiece) return;
        if (mb.ButtonIndex == MouseButton.WheelUp) Zoom(0.9f);
        if (mb.ButtonIndex == MouseButton.WheelDown) Zoom(1.1f);
    }

    /// <summary>Bildhöhe mal <paramref name="factor"/>; was unter dem Zeiger liegt, bleibt dort.</summary>
    public void Zoom(float factor)
    {
        _goal = null;
        float size = Mathf.Clamp(_cam.Size * factor, MinSize, MaxSize);
        float s = size / _cam.Size;
        if (Mathf.IsEqualApprox(s, 1f)) return;
        var to = CameraMath.ZoomAbout(Position, Reachable(Pointer), s);
        // parallel ist die Tiefe egal: Blickpunkt auf seiner Höhe lassen, sonst wandert er mit der Zeit davon
        if (!_perspective) to = CameraMath.SlideTo(to, -_cam.GlobalBasis.Z.Normalized(), Position.Y);
        Position = to;
        _cam.Size = size;
        Apply();
    }

    /// <summary>Weltpunkt unter dem Bildpunkt, in der Perspektive nicht beliebig weit weg (sonst springt die Sicht zum Horizont).</summary>
    private Vector3 Reachable(Vector2 screen)
    {
        var p = PointAt?.Invoke(screen) ?? OnViewPlane(screen, Position);
        if (!_perspective) return p;
        float far = 3f * CameraMath.Distance(_cam.Size, FieldOfView);
        var eye = _cam.GlobalPosition;
        return p.DistanceTo(eye) <= far ? p : eye + (p - eye).Normalized() * far;
    }

    /// <summary>Punkt unter dem Bildpunkt in der Ebene quer zum Blick durch <paramref name="through"/>.</summary>
    public Vector3 OnViewPlane(Vector2 screen, Vector3 through)
    {
        var (o, d, n) = (_cam.ProjectRayOrigin(screen), _cam.ProjectRayNormal(screen), _cam.GlobalBasis.Z.Normalized());
        return o + d * ((through - o).Dot(n) / d.Dot(n));
    }

    /// <summary>Sicht waagrecht so verschieben, dass der gegriffene Punkt wieder unter dem Zeiger liegt.</summary>
    private void PanStep()
    {
        var at = Pointer;
        var (o, d) = (_cam.ProjectRayOrigin(at), _cam.ProjectRayNormal(at));
        var moved = at - _panLast;
        _panLast = at;
        if (_panFlat)
        {
            // flache Sicht, am Horizont gegriffen: dort liegt kein Boden, die Sicht folgt dem Weg der Maus
            float perPixel = _cam.Size / Mathf.Max(1f, GetViewport().GetVisibleRect().Size.Y);
            var (right, away) = ((_cam.GlobalBasis.X with { Y = 0 }).Normalized(), (-_cam.GlobalBasis.Z with { Y = 0 }).Normalized());
            Position += (away * (moved.Y * 3f) - right * moved.X) * perPixel;
            return;
        }
        if (d.Y > HorizonDip || o.Y <= _grabbed.Y) return;
        var now = o + d * ((_grabbed.Y - o.Y) / d.Y);
        Position += (_grabbed - now) with { Y = 0 };
    }

    /// <summary>Weg durch WASD seit dem letzten Aufruf: Ein gehaltenes Teil geht mit und bleibt so unter dem Zeiger.</summary>
    public Vector3 TakePan()
    {
        var p = _panned;
        _panned = Vector3.Zero;
        return p;
    }

    /// <summary>Weich zu dieser Sicht fahren; jede eigene Bewegung bricht ab.</summary>
    public void GlideTo(Vector3 focus, float size, float tilt) => _goal = (focus, size, tilt);

    /// <summary>Sofort genau diese Sicht (geladener Spielstand).</summary>
    public void SetView(Vector3 at, float size, float yaw, float tilt)
    {
        _goal = null;
        (Position, _cam.Size) = (at, size);
        _yaw = _targetYaw = yaw;
        _tilt = _targetTilt = tilt;
        Apply();
    }

    /// <summary>Perspektive aus: parallele Sicht mit gleich großem Bild auf der Höhe <paramref name="groundY"/>.</summary>
    public void LeavePerspective(float groundY)
    {
        if (!_perspective) return;
        _goal = null;
        var fwd = -_cam.GlobalBasis.Z.Normalized();
        var eye = _cam.GlobalPosition;
        if (eye.Y > groundY + 0.1f)
        {
            Position = CameraMath.SlideTo(eye, fwd, groundY);
            _cam.Size = CameraMath.SizeAt(eye.DistanceTo(Position), FieldOfView);
        }
        Perspective = false;
    }

    /// <summary>Auf neuen Winkel und neue Neigung drehen, um den Drehpunkt: was dort liegt, bleibt an seinem Platz im Bild.</summary>
    private void TurnTo(float yaw, float tilt)
    {
        var before = Look(_yaw, _tilt);
        var after = Look(yaw, tilt);
        Position = _pivot + after * (before.Inverse() * (Position - _pivot));
        _yaw = yaw;
        _tilt = tilt;
    }

    /// <summary>Ausrichtung der Kamera bei diesem Winkel und dieser Neigung (Grad).</summary>
    public static Basis Look(float yaw, float tilt) => Basis.FromEuler(new Vector3(-Mathf.DegToRad(tilt), Mathf.DegToRad(yaw), 0));

    /// <summary>Winkel, Neigung und Bildhöhe auf die Kamera übertragen.</summary>
    public void Apply()
    {
        Rotation = new Vector3(-Mathf.DegToRad(_tilt), Mathf.DegToRad(_yaw), 0);
        // parallel flach näher heran: weniger Gelände zwischen Kamera und Bau, das ihn verdecken könnte
        float t = Mathf.Clamp((_tilt - MinTilt) / Mathf.Max(1f, -Pitch - MinTilt), 0f, 1f);
        _cam.Position = new Vector3(0, 0, _perspective ? CameraMath.Distance(_cam.Size, FieldOfView) : Mathf.Lerp(FlatDistance, Distance, t));
    }
}
