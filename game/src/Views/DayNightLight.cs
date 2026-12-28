using Godot;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Game.Views;

/// <summary>
/// Tageslauf: die Sonne folgt der Tageszeit (Winkel, Farbe, Helligkeit), Himmel und Umgebungslicht färben sich bei
/// Sonnenauf- und -untergang warm, nachts kühles Mondlicht. Dazu Bodennebel am Morgen (Höhennebel über Wasser und
/// Senken) und der Wind, der Kronen und Gras bewegt (globaler Shader-Parameter).
/// </summary>
public partial class DayNightLight : DirectionalLight3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath EnvironmentPath { get; set; } = "../WorldEnvironment";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";

    private SimulationHost _host = null!;
    private Godot.Environment? _env;
    private Node3D? _terrain;
    private Vector2 _wind = new(1, 0);
    private float _windStrength = 0.2f, _mist;
    // Bildprüfung: `--nebel` zeigt den Bodennebel in voller Stärke
    private static readonly bool ForceMist = Switches.Has("--nebel");

    private static readonly Color Noon = new("fff4e6");
    private static readonly Color Golden = new("ffc48a");
    private static readonly Color Dusk = new("ff9a66");
    private static readonly Color Moon = new("9fb4d6");

    // Hintergrund (Meer und Himmel am Rand): Tag, Morgen-/Abendrot, Nacht
    private static readonly Color SkyDay = new(0.74f, 0.75f, 0.73f);
    private static readonly Color SkyDawn = new(0.86f, 0.70f, 0.60f);
    private static readonly Color SkyNight = new(0.16f, 0.19f, 0.26f);
    private static readonly Color AmbientDay = new(0.92f, 0.92f, 0.9f);
    private static readonly Color AmbientDawn = new(0.95f, 0.78f, 0.66f);
    private static readonly Color AmbientNight = new(0.45f, 0.52f, 0.7f);
    private static readonly Color MistDay = new(0.86f, 0.87f, 0.86f);
    private static readonly Color MistDawn = new(0.95f, 0.82f, 0.72f);

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _env = GetNodeOrNull<WorldEnvironment>(EnvironmentPath)?.Environment;
        _terrain = GetNodeOrNull<Node3D>(TerrainPath);
        if (_env != null) _env.AmbientLightSource = Godot.Environment.AmbientSource.Color;
        if (_terrain != null) CallDeferred(MethodName.BuildMist);
    }

    // Bodennebel als einige dünne Schichten knapp über dem Meer: wo das Gelände höher liegt, ist es klar.
    // (Der Nebel der Umgebung taugt dafür nicht: bei der fernen Parallelkamera färbt er alles gleich grau.)
    private static readonly float[] MistHeights = { 0.12f, 0.3f, 0.5f, 0.75f };
    private readonly System.Collections.Generic.List<ShaderMaterial> _mistLayers = new();

    private void BuildMist()
    {
        var shader = GD.Load<Shader>("res://shaders/mist.gdshader");
        var size = HexMetrics.WorldSize(_host.Sim.World.Terrain) + new Vector2(40, 40);
        float seaY = EcologyState.SeaLevel * HexMetrics.LayerStep;
        for (int i = 0; i < MistHeights.Length; i++)
        {
            var mat = new ShaderMaterial { Shader = shader, RenderPriority = 1 + i };
            mat.SetShaderParameter("seed", i * 17.3f);
            mat.SetShaderParameter("scale", 0.05f + 0.02f * i);
            _mistLayers.Add(mat);
            _terrain!.AddChild(new MeshInstance3D
            {
                Name = $"Nebel{i}", Mesh = new PlaneMesh { Size = size }, MaterialOverride = mat,
                Position = new Vector3(size.X / 2f - 20.5f, seaY + MistHeights[i], size.Y / 2f - 20f - HexMetrics.Radius),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    private float _farShadows = -1f;

    /// <summary>
    /// Baumodus mit Perspektive: Die Kamera steht wenige Einheiten vor dem Bau, sieht aber bis zum Horizont. Schatten nur in
    /// der Nähe, sonst wird der ganze Wald mitgezeichnet. In Stufen, damit sie beim Zoomen nicht flimmern.
    /// </summary>
    private void FitShadows()
    {
        if (_farShadows < 0f) _farShadows = DirectionalShadowMaxDistance;
        float want = _farShadows;
        if (GetViewport().GetCamera3D() is { Projection: Camera3D.ProjectionType.Perspective } cam)
        {
            float need = 4f * CameraMath.Distance(cam.Size, cam.Fov);
            want = 25f;
            while (want < need && want < _farShadows) want *= 2f;
        }
        if (want != DirectionalShadowMaxDistance) DirectionalShadowMaxDistance = want;
    }

    public override void _Process(double delta)
    {
        FitShadows();
        var w = _host.Sim.World;
        var weather = w.Ecology.Weather;
        // Tageszeit fein zwischen den Ticks, damit die Sonne gleitet statt springt
        float tod = (w.Calendar.TimeOfDay(w.Tick) + (float)_host.Sim.Alpha / w.Calendar.TicksPerDay) % 1f;
        // Sonnenhöhe: Aufgang 6 Uhr, Mittag 12 Uhr, Untergang 18 Uhr
        float sun = Mathf.Sin((tod - 0.25f) * Mathf.Tau);
        float day = Mathf.Clamp(sun * 3f + 0.15f, 0f, 1f);
        // Dämmerung: am stärksten, wenn die Sonne knapp über oder unter dem Horizont steht
        float twilight = Mathf.Clamp(1f - Mathf.Abs(sun) * 4f, 0f, 1f);

        float elevation = Mathf.Lerp(4f, 60f, Mathf.Clamp(sun, 0, 1));
        float azimuth = Mathf.Lerp(-80f, 80f, tod); // wandert über den Tag von Ost nach West
        Rotation = new Vector3(Mathf.DegToRad(-elevation), Mathf.DegToRad(azimuth + 30f), 0);

        var sunColor = sun > 0.35f ? Golden.Lerp(Noon, Mathf.Clamp((sun - 0.35f) * 3f, 0, 1)) : Dusk.Lerp(Golden, Mathf.Clamp(sun / 0.35f, 0, 1));
        LightColor = sun > -0.05f ? sunColor : Moon;
        LightEnergy = sun > -0.05f ? Mathf.Lerp(0.3f, 1.1f, Mathf.Clamp(sun * 1.6f, 0, 1)) : 0.18f;
        // Wolken und Regen dämpfen die Sonne
        if (weather.Kind != WeatherKind.Clear) LightEnergy *= weather.Precipitation > 0 ? 0.65f : 0.8f;

        if (_env != null)
        {
            var baseSky = SkyNight.Lerp(SkyDay, day);
            _env.BackgroundColor = baseSky.Lerp(SkyDawn, twilight * 0.7f);
            var amb = AmbientNight.Lerp(AmbientDay, day).Lerp(AmbientDawn, twilight * 0.6f);
            _env.AmbientLightColor = amb;
            _env.AmbientLightEnergy = Mathf.Lerp(0.35f, 0.9f, day);

        }

        // Bodennebel: dicht unten über Wasser und Senken, oben klar
        _mist = ForceMist ? 1f : Mathf.Lerp(_mist, weather.Mist, 1f - Mathf.Exp(-2f * (float)delta));
        var mistColor = MistDay.Lerp(MistDawn, twilight).Lerp(SkyNight.Lerp(MistDay, 0.35f), 1f - day);
        foreach (var m in _mistLayers)
        {
            m.SetShaderParameter("mist_color", mistColor);
            m.SetShaderParameter("strength", _mist * 0.3f);
        }

        // Wind sanft nachführen, damit Böen nicht ruckartig umschlagen
        float k = 1f - Mathf.Exp(-0.8f * (float)delta);
        var target = new Vector2(Mathf.Cos(weather.WindDirection), Mathf.Sin(weather.WindDirection));
        _wind = _wind.Lerp(target, k).Normalized();
        _windStrength = Mathf.Lerp(_windStrength, weather.WindStrength, k);
        RenderingServer.GlobalShaderParameterSet("wind", new Vector4(_wind.X, _wind.Y, _windStrength, 0f));
    }

    /// <summary>Wind in Worten: Stärke und Himmelsrichtung, aus der er kommt.</summary>
    public static string WindWords(WeatherState w)
    {
        string strength = w.WindStrength < 0.1f ? "windstill" : w.WindStrength < 0.3f ? "leichter Wind" : w.WindStrength < 0.55f ? "mäßiger Wind" : w.WindStrength < 0.8f ? "starker Wind" : "Sturm";
        if (w.WindStrength < 0.1f) return strength;
        // Richtung, aus der er kommt: entgegen der Wehrichtung; Ebene: X nach Osten, Y nach Süden
        float from = Mathf.PosMod(w.WindDirection + Mathf.Pi, Mathf.Tau);
        string[] names = { "Ost", "Südost", "Süd", "Südwest", "West", "Nordwest", "Nord", "Nordost" };
        int i = (int)Mathf.Round(from / (Mathf.Tau / 8)) % 8;
        return $"{strength} aus {names[i]}";
    }

    /// <summary>Wie <see cref="WindWords"/>, dazu die Geschwindigkeit als Zahl (Entwickleransicht).</summary>
    public static string WindText(WeatherState w) => $"{WindWords(w)} ({w.WindStrength * WindProfile.StormSpeed:0} m/s)";
}
