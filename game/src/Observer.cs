using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Game;

/// <summary>
/// Beobachter-Modus: Klick auf Feld oder Tier zeigt Infos, F folgt dem gewählten Tier,
/// C schaltet die Populationskurven um (Tiere / Bewuchs / aus).
/// </summary>
public partial class Observer : Node
{
    [Export] public NodePath HostPath { get; set; } = "../SimulationHost";
    [Export] public NodePath CameraRigPath { get; set; } = "../Presentation/CameraRig";
    [Export] public NodePath TerrainPath { get; set; } = "../Presentation/TerrainView";
    [Export] public NodePath CreaturesPath { get; set; } = "../Presentation/CreatureView";

    private SimulationHost _host = null!;
    private CameraRig _rig = null!;
    private Camera3D _cam = null!;
    private Node3D _terrain = null!;
    private CreatureView _creatures = null!;
    private Label _info = null!;
    private PanelContainer _panel = null!;
    private PopulationChart _chart = null!;
    private MeshInstance3D _marker = null!;

    private int _field = -1;
    private Creature? _selected;
    private bool _follow;

    private static readonly Dictionary<ActionKind, string> ActionNames = new()
    {
        [ActionKind.Wander] = "zieht umher", [ActionKind.Eat] = "frisst", [ActionKind.Drink] = "trinkt",
        [ActionKind.Sleep] = "schläft", [ActionKind.Flee] = "flieht", [ActionKind.Hunt] = "jagt", [ActionKind.Mate] = "sucht Partner",
    };
    private static readonly Dictionary<DeathCause, string> DeathNames = new()
    {
        [DeathCause.Hunger] = "verhungert", [DeathCause.Thirst] = "verdurstet", [DeathCause.Age] = "an Altersschwäche gestorben",
        [DeathCause.Cold] = "erfroren", [DeathCause.Eaten] = "gefressen worden",
    };

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _rig = GetNode<CameraRig>(CameraRigPath);
        _cam = _rig.GetNode<Camera3D>("Camera3D");
        _terrain = GetNode<Node3D>(TerrainPath);
        _creatures = GetNode<CreatureView>(CreaturesPath);

        var layer = new CanvasLayer();
        AddChild(layer);
        _panel = new PanelContainer { Visible = false };
        _panel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _panel.Position = new Vector2(-330, 70);
        _panel.CustomMinimumSize = new Vector2(310, 0);
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.12f, 0.13f, 0.12f, 0.82f), ContentMarginLeft = 12, ContentMarginRight = 12,
            ContentMarginTop = 10, ContentMarginBottom = 10, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
            CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
        });
        _info = new Label();
        _info.AddThemeFontSizeOverride("font_size", 14);
        _panel.AddChild(_info);
        layer.AddChild(_panel);

        _chart = new PopulationChart { Sim = _host.Sim };
        _chart.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _chart.Position = new Vector2(12, -252);
        _chart.Size = new Vector2(560, 240);
        layer.AddChild(_chart);

        _marker = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.32f, OuterRadius = 0.4f, Rings = 12, RingSegments = 6 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.92f, 0.55f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            Visible = false,
        };
        GetNode<Node3D>("../Presentation").AddChild(_marker);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) Pick(mb.Position);
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) { _selected = null; _field = -1; _follow = false; }
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.Keycode == Key.F && _selected != null) _follow = !_follow;
            if (k.Keycode == Key.C) _chart.Cycle();
            if (k.Keycode is Key.W or Key.A or Key.S or Key.D) _follow = false;
        }
    }

    private void Pick(Vector2 screen)
    {
        var t = _host.Sim.World.Terrain;
        var origin = _cam.ProjectRayOrigin(screen);
        var dir = _cam.ProjectRayNormal(screen);
        // Strahl schrittweise verfolgen, bis er unter die Deckfläche eines Felds taucht
        for (float d = 0; d < 400; d += 0.05f)
        {
            var p = origin + dir * d - _terrain.Position;
            int f = HexMetrics.FieldAt(t, p);
            if (f < 0) continue;
            float top = Mathf.Max(t.Layers[f], EcologyState.SeaLevel) * HexMetrics.LayerStep;
            if (p.Y > top) continue;

            _field = f;
            _selected = null;
            float best = 0.7f;
            foreach (var c in _host.Sim.World.Creatures.All)
            {
                var cp = _creatures.LocalPositionOf(c);
                float dist = new Vector2(cp.X - p.X, cp.Z - p.Z).Length();
                if (dist < best) { best = dist; _selected = c; }
            }
            _follow = false;
            return;
        }
    }

    public override void _Process(double delta)
    {
        if (_selected != null && !_selected.Alive && _selected.DiedAtTick >= 0 && _host.Sim.World.Tick - _selected.DiedAtTick > 2000)
            _selected = null;

        if (_selected != null)
        {
            var pos = _creatures.LocalPositionOf(_selected) + _creatures.Position;
            _marker.Position = pos + new Vector3(0, 0.03f, 0);
            _marker.Visible = _selected.Alive;
            if (_follow && _selected.Alive) _rig.Position = _rig.Position.Lerp(pos, 0.15f);
            _info.Text = DescribeCreature(_selected);
            _panel.Visible = true;
        }
        else if (_field >= 0)
        {
            var t = _host.Sim.World.Terrain;
            _marker.Position = HexMetrics.Center(t, _field, t.Layers[_field]) + _terrain.Position + new Vector3(0, 0.03f, 0);
            _marker.Visible = true;
            _info.Text = DescribeField(_field);
            _panel.Visible = true;
        }
        else
        {
            _marker.Visible = false;
            _panel.Visible = false;
        }
    }

    private string DescribeField(int i)
    {
        var w = _host.Sim.World;
        var t = w.Terrain;
        var e = w.Ecology;
        var sb = new StringBuilder();
        var (col, row) = (i % t.Width, i / t.Width);
        sb.AppendLine(t.Layers[i] == 0 ? $"Meer  ({col}, {row})" : $"Feld ({col}, {row}), Schicht {t.Layers[i]}");
        if (t.Layers[i] == 0) return sb.ToString();
        sb.AppendLine($"Temperatur {EcologyState.ToCelsius(e.Temperature[i]):0.0} °C");
        sb.AppendLine($"Feuchtigkeit {e.Moisture[i] * 100:0} %");
        if (e.WaterDepth[i] > 0.005f) sb.AppendLine($"Wasserstand {e.WaterDepth[i]:0.00} Schichten");
        if (e.Snow[i] > 0.01f) sb.AppendLine($"Schnee {e.Snow[i] * 100:0} %");
        if (e.Springs.Contains(i)) sb.AppendLine("Quelle");
        sb.AppendLine("Bewuchs:");
        foreach (var p in e.Plants.Where(p => p.Density[i] > 0.01f).OrderByDescending(p => p.Density[i]))
            sb.AppendLine($"  {p.Species.Name} {p.Density[i] * 100:0} %");
        var here = w.Creatures.On(i);
        if (here.Count > 0)
            sb.AppendLine("Tiere: " + string.Join(", ", here.GroupBy(c => c.Species.Name).Select(g => $"{g.Count()} {g.Key}")));
        return sb.ToString();
    }

    private string DescribeCreature(Creature c)
    {
        var w = _host.Sim.World;
        int daysPerYear = w.Calendar.DaysPerYear;
        var sb = new StringBuilder();
        sb.AppendLine($"{c.Species.Name} #{c.Id}, {(c.Female ? "weiblich" : "männlich")}");
        string age = c.Age >= daysPerYear ? $"{c.Age / daysPerYear:0.0} Jahre" : $"{c.Age:0} Tage";
        sb.AppendLine($"Alter {age}{(c.IsAdult ? "" : ", Jungtier")}");
        if (!c.Alive) { sb.AppendLine($"ist {DeathNames.GetValueOrDefault(c.Cause, "gestorben")}"); return sb.ToString(); }
        sb.AppendLine($"Handlung: {ActionNames[c.Action]}");
        sb.AppendLine($"Hunger {Bar(c.Hunger)}");
        sb.AppendLine($"Durst  {Bar(c.Thirst)}");
        sb.AppendLine($"Müde   {Bar(c.Tiredness)}");
        sb.AppendLine($"Gesund {Bar(c.Health)}");
        if (c.IsPregnant) sb.AppendLine($"trächtig ({c.PregnantDays:0.0} von {c.Species.Gestation:0} Tagen)");
        sb.AppendLine($"Temperatur {EcologyState.ToCelsius(w.Ecology.Temperature[c.Field]):0} °C");
        sb.Append(_follow ? "F: nicht mehr folgen" : "F: Kamera folgt");
        return sb.ToString();
    }

    private static string Bar(float v)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(v * 10), 0, 10);
        return new string('■', n) + new string('□', 10 - n);
    }
}
