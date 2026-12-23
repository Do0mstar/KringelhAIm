using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Orthografische Schrägkamera (2,5D). WASD/Pfeile = schwenken, Mausrad = zoomen, Q/E = weich um 90° drehen,
/// mittlere Maustaste ziehen = frei drehen (seitlich) und neigen (hoch/runter), Doppelklick mit der mittleren Taste =
/// zurück zur gewohnten Sicht (Adrian, 23.12.2026: „kannst du die kamera frei drehbar machen“).
/// </summary>
public partial class CameraRig : Node3D
{
    [Export] public float PanSpeed { get; set; } = 25f;
    [Export] public float Pitch { get; set; } = -35.264f; // klassischer Isometrie-Winkel, auch die gewohnte Sicht
    [Export] public float MinSize { get; set; } = 10f;
    [Export] public float MaxSize { get; set; } = 130f;
    /// <summary>Neigung nach unten (Grad): fast waagrecht bis fast senkrecht.</summary>
    [Export] public float MinTilt { get; set; } = 12f;
    [Export] public float MaxTilt { get; set; } = 85f;
    /// <summary>Grad je Bildpunkt beim Ziehen mit der mittleren Taste.</summary>
    [Export] public float DragDegPerPixel { get; set; } = 0.3f;
    /// <summary>Abstand der Kamera vom Drehpunkt bei gewohnter Neigung und bei flachster (näher: Hügel davor stören weniger).</summary>
    [Export] public float Distance { get; set; } = 80f;
    [Export] public float FlatDistance { get; set; } = 30f;

    private Camera3D _cam = null!;
    private float _yaw = 45f, _targetYaw = 45f;
    private float _tilt, _targetTilt;
    private bool _dragging;
    private Vector3 _pivot;

    /// <summary>Solange im Bau-Versuch ein Teil gehalten wird, dreht das Rad das Teil statt zu zoomen.</summary>
    public static bool WheelLocked { get; set; }

    private Vector3? _pivotLocal; // Drehpunkt im Rahmen des Rigs (dreht mit, bleibt so an seinem Platz im Bild)

    /// <summary>Ab jetzt um diesen Weltpunkt drehen (Baumodus: Mitte der Baufläche neben der Tafel); null = um den Rig-Punkt.</summary>
    public void PivotAt(Vector3? world) =>
        _pivotLocal = world is { } w ? Basis.Orthonormalized().Inverse() * (w - Position) : null;

    /// <summary>Dreht oder neigt sich die Sicht gerade (Ziehen oder weiches Nachführen)? Dann bleibt das gehaltene Teil stehen.</summary>
    public static bool Turning { get; private set; }

    public override void _Ready()
    {
        _cam = GetNode<Camera3D>("Camera3D");
        _cam.Projection = Camera3D.ProjectionType.Orthogonal;
        _tilt = _targetTilt = -Pitch;
        ApplyRotation();
    }

    public override void _Process(double delta)
    {
        var input = new Vector2(
            Input.GetAxis("ui_left", "ui_right") + (Input.IsKeyPressed(Key.D) ? 1 : 0) - (Input.IsKeyPressed(Key.A) ? 1 : 0),
            Input.GetAxis("ui_up", "ui_down") + (Input.IsKeyPressed(Key.S) ? 1 : 0) - (Input.IsKeyPressed(Key.W) ? 1 : 0));
        var basis = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(_yaw), 0));
        var move = basis * new Vector3(input.X, 0, input.Y);
        Position += move * PanSpeed * (_cam.Size / 40f) * (float)delta;

        // weich nachführen (Q/E, Zurückstellen); beim Ziehen folgt die Sicht der Maus direkt
        if (!_dragging)
        {
            float k = 1f - Mathf.Exp(-10f * (float)delta);
            float yaw = Mathf.Abs(_targetYaw - _yaw) < 0.01f ? _targetYaw : Mathf.Lerp(_yaw, _targetYaw, k);
            float tilt = Mathf.Abs(_targetTilt - _tilt) < 0.01f ? _targetTilt : Mathf.Lerp(_tilt, _targetTilt, k);
            Turning = yaw != _yaw || tilt != _tilt;
            if (Turning) TurnTo(yaw, tilt);
        }
        ApplyRotation();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle } mid:
                if (mid.Pressed && mid.DoubleClick)
                {
                    // zurück zur gewohnten Sicht: Neigung wie am Anfang, Winkel auf die nächste der vier Richtungen
                    _dragging = false;
                    _pivot = PivotNow();
                    _targetTilt = -Pitch;
                    _targetYaw = 45f + Mathf.Round((_yaw - 45f) / 90f) * 90f;
                }
                else if (mid.Pressed) { _dragging = true; _pivot = PivotNow(); _targetYaw = _yaw; _targetTilt = _tilt; }
                else { _dragging = false; Turning = false; }
                GetViewport().SetInputAsHandled();
                return;
            case InputEventMouseMotion motion when _dragging:
            {
                float yaw = _yaw - motion.Relative.X * DragDegPerPixel;
                float tilt = Mathf.Clamp(_tilt + motion.Relative.Y * DragDegPerPixel, MinTilt, MaxTilt);
                Turning = true;
                TurnTo(yaw, tilt);
                _targetYaw = _yaw;
                _targetTilt = _tilt;
                ApplyRotation();
                return;
            }
            case InputEventMouseButton { Pressed: true } mb:
                // Umschalt+Rad gehört dem Baumodus (Höhe), dabei nicht zoomen
                if (mb.ShiftPressed || WheelLocked) return;
                if (mb.ButtonIndex == MouseButton.WheelUp) _cam.Size = Mathf.Max(MinSize, _cam.Size * 0.9f);
                if (mb.ButtonIndex == MouseButton.WheelDown) _cam.Size = Mathf.Min(MaxSize, _cam.Size * 1.1f);
                return;
            case InputEventKey { Pressed: true, Echo: false } k:
                if (k.Keycode is not (Key.Q or Key.E)) return;
                // weich um 90° vom jetzigen Winkel aus, um denselben Punkt wie beim Ziehen
                if (!Turning) _pivot = PivotNow();
                _targetYaw = (Turning ? _targetYaw : _yaw) + (k.Keycode == Key.Q ? -90f : 90f);
                return;
        }
    }

    public float Yaw => _yaw;
    public float Tilt => _tilt;

    private Vector3 PivotNow() => Position + (_pivotLocal is { } l ? Basis.Orthonormalized() * l : Vector3.Zero);

    /// <summary>Auf neuen Winkel und neue Neigung drehen, um den Drehpunkt: was dort liegt, bleibt an seinem Platz im Bild.</summary>
    private void TurnTo(float yaw, float tilt)
    {
        var before = Basis.FromEuler(new Vector3(-Mathf.DegToRad(_tilt), Mathf.DegToRad(_yaw), 0));
        var after = Basis.FromEuler(new Vector3(-Mathf.DegToRad(tilt), Mathf.DegToRad(yaw), 0));
        Position = _pivot + after * (before.Inverse() * (Position - _pivot));
        _yaw = yaw;
        _tilt = tilt;
    }

    private void ApplyRotation()
    {
        Rotation = new Vector3(-Mathf.DegToRad(_tilt), Mathf.DegToRad(_yaw), 0);
        // flach näher heran: weniger Gelände zwischen Kamera und Bau, das ihn verdecken könnte
        float t = Mathf.Clamp((_tilt - MinTilt) / Mathf.Max(1f, -Pitch - MinTilt), 0f, 1f);
        _cam.Position = new Vector3(0, 0, Mathf.Lerp(FlatDistance, Distance, t));
    }
}
