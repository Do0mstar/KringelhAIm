using Godot;

namespace Kringelheim.Game.Views;

/// <summary>Sonne folgt der Tageszeit: Winkel, Farbe und Helligkeit; nachts schwaches, kühles Mondlicht.</summary>
public partial class DayNightLight : DirectionalLight3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath EnvironmentPath { get; set; } = "../WorldEnvironment";

    private SimulationHost _host = null!;
    private Godot.Environment? _env;

    private static readonly Color Noon = new("fff4e6");
    private static readonly Color Dusk = new("ffb27a");
    private static readonly Color Moon = new("9fb4d6");

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _env = GetNodeOrNull<WorldEnvironment>(EnvironmentPath)?.Environment;
    }

    public override void _Process(double delta)
    {
        var w = _host.Sim.World;
        float tod = w.Calendar.TimeOfDay(w.Tick);
        // Sonnenhöhe: Aufgang 6 Uhr, Mittag 12 Uhr, Untergang 18 Uhr
        float sun = Mathf.Sin((tod - 0.25f) * Mathf.Tau);
        float day = Mathf.Clamp(sun * 3f, 0f, 1f);

        float elevation = Mathf.Lerp(8f, 60f, Mathf.Clamp(sun, 0, 1));
        float azimuth = Mathf.Lerp(-80f, 80f, tod) ; // wandert über den Tag von Ost nach West
        Rotation = new Vector3(Mathf.DegToRad(-elevation), Mathf.DegToRad(azimuth + 30f), 0);

        LightColor = day > 0 ? Dusk.Lerp(Noon, Mathf.Clamp(sun * 2f, 0, 1)) : Moon;
        LightEnergy = day > 0 ? Mathf.Lerp(0.35f, 1.1f, day) : 0.18f;
        if (_env != null) _env.AmbientLightEnergy = Mathf.Lerp(0.35f, 0.9f, day);
    }
}
