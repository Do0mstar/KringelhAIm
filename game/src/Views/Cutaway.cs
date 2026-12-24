using System.Linq;
using Godot;

namespace Kringelheim.Game.Views;

/// <summary>
/// Schnitt-Ansicht: blendet in der inneren Hälfte des Bildes alles oberhalb von Augenhöhe über dem Boden
/// in der Bildmitte aus (Dächer, obere Wandteile, Baumkronen), damit man in Häuser hineinschaut.
/// Taste X schaltet den Schnitt an und aus. Materialien dafür kommen aus <see cref="Material"/>.
/// </summary>
public partial class Cutaway : Node
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";
    [Export] public NodePath CameraPath { get; set; } = "../CameraRig/Camera3D";
    /// <summary>Radius des Schnitts als Anteil der Bildhöhe (0,25 = Kreis über die halbe Bildhöhe).</summary>
    [Export] public float Radius { get; set; } = 0.27f;
    /// <summary>Der Bereich ist so viel breiter als hoch (1,5 = Oval, 50 % breiter).</summary>
    [Export] public float Widen { get; set; } = 1.5f;
    /// <summary>Schnitthöhe über dem Boden in Schichten (1 Schicht ≈ 1 m).</summary>
    [Export] public float EyeLayers { get; set; } = 1.3f;
    [Export] public bool Enabled { get; set; } = true;

    /// <summary>
    /// Baumodus: Statt der Bildmitte wird die Umgebung dieser Baufläche frei gehalten. Alles, was wächst oder gebaut ist,
    /// verschwindet über <paramref name="Low"/> im Umkreis <paramref name="Radius"/> (Bildebene) und dicht vor der Kamera;
    /// Gelände, das vor der Fläche (Halbmesser <paramref name="Edge"/>) höher als <paramref name="High"/> steht, wird durchscheinend.
    /// </summary>
    public readonly record struct BuildSpot(Vector3 Center, float Radius, float Edge, float Low, float High);

    /// <summary>Baufläche, solange der Baumodus läuft, sonst null.</summary>
    public BuildSpot? Site { get; set; }

    private const float SiteWiden = 1.8f;
    /// <summary>Was näher an der Kamera ist als dieser Anteil ihres Abstands zum Bau, steht nur im Weg.</summary>
    private const float SiteNear = 0.6f;

    private static readonly Shader CutShader = GD.Load<Shader>("res://shaders/cutaway.gdshader");
    private static bool _globals;
    private SimulationHost _host = null!;
    private Node3D _terrain = null!;
    private Camera3D _cam = null!;
    private float _cutY = 1000f;

    public override void _EnterTree() => EnsureGlobals();

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _terrain = GetNode<Node3D>(TerrainPath);
        _cam = GetNode<Camera3D>(CameraPath);
        // für Bildprüfungen von Dächern: "-- --ohne-schnitt" startet mit abgeschaltetem Schnitt (wie Taste X)
        if (Switches.Has("--ohne-schnitt")) Enabled = false;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.X }) Enabled = !Enabled;
    }

    public override void _Process(double delta)
    {
        var size = GetViewport().GetVisibleRect().Size;
        RenderingServer.GlobalShaderParameterSet("cut_aspect", size.X / size.Y);
        var viewProj = _cam.GetCameraProjection() * new Projection(_cam.GlobalTransform.AffineInverse());
        RenderingServer.GlobalShaderParameterSet("cut_view_proj", viewProj);
        if (Site is { } site) { ClearSite(site, viewProj); return; }
        if (_wasSite) LeaveSite();
        var t = _host.Sim.World.Terrain;
        // Boden in der Bildmitte: Strahl abtasten, bis er unter die Oberkante eines Felds fällt
        var origin = _cam.ProjectRayOrigin(size / 2);
        var dir = _cam.ProjectRayNormal(size / 2);
        float target = _cutY;
        for (float d = 0; d < 400; d += 0.1f)
        {
            var p = origin + dir * d - _terrain.Position;
            int f = HexMetrics.FieldAt(t, p);
            if (f < 0) continue;
            float top = t.Layers[f] * HexMetrics.LayerStep;
            if (p.Y <= top) { target = top + EyeLayers * HexMetrics.LayerStep; break; }
        }
        // sanft nachführen, damit der Schnitt beim Schwenken nicht springt
        _cutY = Mathf.Lerp(_cutY > 999f ? target : _cutY, target, 1f - Mathf.Exp(-8f * (float)delta));

        RenderingServer.GlobalShaderParameterSet("cut_y", _cutY);
        RenderingServer.GlobalShaderParameterSet("cut_radius", Enabled ? Radius : 0f);
        RenderingServer.GlobalShaderParameterSet("cut_widen", Widen);
    }

    private bool _wasSite;
    private static readonly Vector4 NoFront = new(0f, 0f, 0f, 1000f);

    private void ClearSite(BuildSpot site, Projection viewProj)
    {
        _wasSite = true;
        var eye = _cam.GlobalPosition;
        var back = _cam.GlobalBasis.Z.Normalized();
        bool persp = _cam.Projection == Camera3D.ProjectionType.Perspective;
        float depth = Mathf.Max(0.1f, (eye - site.Center).Dot(back));
        var clip = viewProj * new Vector4(site.Center.X, site.Center.Y, site.Center.Z, 1f);
        float w = Mathf.Max(0.01f, clip.W);
        float height = persp ? CameraMath.SizeAt(depth, _cam.Fov) : _cam.Size; // Bildhöhe in der Tiefe der Fläche
        var toCam = new Vector2(back.X, back.Z).Normalized();
        RenderingServer.GlobalShaderParameterSet("cut_y", site.Low);
        RenderingServer.GlobalShaderParameterSet("cut_radius", Enabled ? site.Radius / height : 0f);
        RenderingServer.GlobalShaderParameterSet("cut_widen", SiteWiden);
        RenderingServer.GlobalShaderParameterSet("cut_center", new Vector2(clip.X / w, clip.Y / w));
        RenderingServer.GlobalShaderParameterSet("cut_eye", new Vector4(eye.X, eye.Y, eye.Z, Enabled && persp ? depth * SiteNear : 0f));
        RenderingServer.GlobalShaderParameterSet("cut_front", Enabled
            ? new Vector4(toCam.X, toCam.Y, new Vector2(site.Center.X, site.Center.Z).Dot(toCam) + site.Edge, site.High + 0.03f) : NoFront);
    }

    private void LeaveSite()
    {
        _wasSite = false;
        RenderingServer.GlobalShaderParameterSet("cut_center", Vector2.Zero);
        RenderingServer.GlobalShaderParameterSet("cut_eye", Vector4.Zero);
        RenderingServer.GlobalShaderParameterSet("cut_front", NoFront);
    }

    private static void EnsureGlobals()
    {
        if (_globals) return;
        _globals = true;
        RenderingServer.GlobalShaderParameterAdd("cut_y", RenderingServer.GlobalShaderParameterType.Float, 1000f);
        RenderingServer.GlobalShaderParameterAdd("cut_radius", RenderingServer.GlobalShaderParameterType.Float, 0f);
        RenderingServer.GlobalShaderParameterAdd("cut_aspect", RenderingServer.GlobalShaderParameterType.Float, 1.78f);
        RenderingServer.GlobalShaderParameterAdd("cut_widen", RenderingServer.GlobalShaderParameterType.Float, 1.5f);
        RenderingServer.GlobalShaderParameterAdd("cut_view_proj", RenderingServer.GlobalShaderParameterType.Mat4, Projection.Identity);
        RenderingServer.GlobalShaderParameterAdd("cut_center", RenderingServer.GlobalShaderParameterType.Vec2, Vector2.Zero);
        RenderingServer.GlobalShaderParameterAdd("cut_eye", RenderingServer.GlobalShaderParameterType.Vec4, Vector4.Zero);
        RenderingServer.GlobalShaderParameterAdd("cut_front", RenderingServer.GlobalShaderParameterType.Vec4, NoFront);
        // Nebel (siehe FogView): bis zur Ankunft ist alles bekannt
        var all = Image.CreateEmpty(1, 1, false, Image.Format.L8);
        all.Fill(Colors.White);
        RenderingServer.GlobalShaderParameterAdd("fog_mask", RenderingServer.GlobalShaderParameterType.Sampler2D, ImageTexture.CreateFromImage(all));
        RenderingServer.GlobalShaderParameterAdd("fog_origin", RenderingServer.GlobalShaderParameterType.Vec3, Vector3.Zero);
        RenderingServer.GlobalShaderParameterAdd("fog_size", RenderingServer.GlobalShaderParameterType.Vec2, Vector2.One);
        RenderingServer.GlobalShaderParameterAdd("fog_color", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(0.6f, 0.62f, 0.6f, 0.8f));
        RenderingServer.GlobalShaderParameterAdd("wind", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(1f, 0f, 0.2f, 0f));
    }

    /// <summary>Material, das der Schnitt ausblendet (cuttable) und das der Nebel verschleiert.</summary>
    public static ShaderMaterial Material(Color albedo, bool vertexColor = false, float roughness = 0.9f, bool cuttable = true, float sway = 0f, bool localWind = false)
    {
        EnsureGlobals();
        var m = new ShaderMaterial { Shader = CutShader };
        m.SetShaderParameter("albedo", albedo);
        m.SetShaderParameter("use_vertex_color", vertexColor);
        m.SetShaderParameter("roughness", roughness);
        m.SetShaderParameter("cuttable", cuttable);
        m.SetShaderParameter("sway", sway);
        m.SetShaderParameter("local_wind", localWind);
        return m;
    }
}
