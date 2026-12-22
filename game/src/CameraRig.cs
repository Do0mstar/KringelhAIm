using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Orthografische Schrägkamera (2,5D). WASD/Pfeile = schwenken, Mausrad = zoomen, Q/E = drehen in 90°-Schritten.
/// </summary>
public partial class CameraRig : Node3D
{
    [Export] public float PanSpeed { get; set; } = 25f;
    [Export] public float Pitch { get; set; } = -35.264f; // klassischer Isometrie-Winkel
    [Export] public float MinSize { get; set; } = 10f;
    [Export] public float MaxSize { get; set; } = 130f;

    private Camera3D _cam = null!;
    private float _yaw = 45f, _targetYaw = 45f;

    public override void _Ready()
    {
        _cam = GetNode<Camera3D>("Camera3D");
        _cam.Projection = Camera3D.ProjectionType.Orthogonal;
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

        _yaw = Mathf.Lerp(_yaw, _targetYaw, 1f - Mathf.Exp(-10f * (float)delta));
        ApplyRotation();
    }

    /// <summary>Solange im Bau-Versuch ein Teil gehalten wird, dreht das Rad das Teil statt zu zoomen.</summary>
    public static bool WheelLocked { get; set; }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } mb)
        {
            // Umschalt+Rad gehört dem Baumodus (Höhe), dabei nicht zoomen
            if (mb.ShiftPressed || WheelLocked) return;
            if (mb.ButtonIndex == MouseButton.WheelUp) _cam.Size = Mathf.Max(MinSize, _cam.Size * 0.9f);
            if (mb.ButtonIndex == MouseButton.WheelDown) _cam.Size = Mathf.Min(MaxSize, _cam.Size * 1.1f);
        }
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.Keycode == Key.Q) _targetYaw -= 90f;
            if (k.Keycode == Key.E) _targetYaw += 90f;
        }
    }

    private void ApplyRotation() =>
        Rotation = new Vector3(Mathf.DegToRad(Pitch), Mathf.DegToRad(_yaw), 0);
}
