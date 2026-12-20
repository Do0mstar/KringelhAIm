using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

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
    private MeshInstance3D _marker = null!;
    private PanelContainer _chronicle = null!;
    private Label _chronicleText = null!;

    private int _field = -1;
    private Creature? _selected;
    private bool _follow;

    private static readonly Dictionary<ActionKind, string> ActionNames = new()
    {
        [ActionKind.Wander] = "zieht umher", [ActionKind.Eat] = "frisst", [ActionKind.Drink] = "trinkt",
        [ActionKind.Sleep] = "schläft", [ActionKind.Flee] = "flieht", [ActionKind.Hunt] = "jagt", [ActionKind.Mate] = "sucht Partner",
        [ActionKind.Gather] = "sammelt", [ActionKind.Haul] = "trägt", [ActionKind.Walk] = "geht", [ActionKind.Idle] = "wartet", [ActionKind.Work] = "arbeitet",
        [ActionKind.Fish] = "fischt mit dem Boot",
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
        _panel = MakePanel();
        _panel.Visible = false;
        _panel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _panel.Position = new Vector2(-392, 112);
        _panel.CustomMinimumSize = new Vector2(380, 0);
        _info = new Label();
        _info.AddThemeFontSizeOverride("font_size", 18);
        _panel.AddChild(_info);
        layer.AddChild(_panel);

        _marker = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.32f, OuterRadius = 0.4f, Rings = 12, RingSegments = 6 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.92f, 0.55f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            Visible = false,
        };
        GetNode<Node3D>("../Presentation").AddChild(_marker);

        // Chronik unten rechts (Taste K)
        _chronicle = MakePanel();
        _chronicle.CustomMinimumSize = new Vector2(540, 0);
        _chronicleText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(504, 0) };
        _chronicleText.AddThemeFontSizeOverride("font_size", 17);
        _chronicle.AddChild(_chronicleText);
        layer.AddChild(_chronicle);
        _chronicle.Visible = _host.Sim.World.Village.HasArrived;

        // Kamera beginnt bei der Spielfigur
        if (_host.Sim.World.Village.Player is { } player)
        {
            _rig.Position = _creatures.LocalPositionOf(player) + _creatures.Position;
            _cam.Size = Switches.Number("--zoom") ?? (Switches.Has("--nah") ? 9f : 28f); // "-- --zoom=60": Bildhöhe in Einheiten
            // für Bildprüfungen: "-- --boote" schaut auf das erste Boot (ADR 0015)
            if (WorldBuilder.DemoBoat && _host.Sim.World.Village.Boats.Count > 0)
                _rig.Position = HexMetrics.Center(_host.Sim.World.Terrain, _host.Sim.World.Village.Boats[0].Dock, 1f) + _terrain.Position;
            // für Bildprüfungen: "-- --vorschau" zeigt ein laufendes Ziehen im Bau-Modus neben der Spielfigur
            if (Switches.Has("--vorschau"))
            {
                var t = _host.Sim.World.Terrain;
                var c = t.CoordOf(player.Field);
                var (x, y) = new HexCoord(c.Q - 2, c.R + 1).Center();
                int f = HexMetrics.FieldAt(t, new Vector3(x, 0, y));
                Tool.Waehle(Werkzeug.Bauen);
                _dragStart = new Vector3(x, (f >= 0 ? t.Layers[f] : 0) * HexMetrics.LayerStep, y);
                _dragEnd = _dragStart.Value + new Vector3(2.2f, 0, 0.9f);
                CallDeferred(MethodName.UpdatePreview);
            }
        }

        // für Bildprüfungen: "-- --werkzeug=acker" startet in diesem Werkzeug, die Werkzeugleiste zeigt seine Unterleiste
        switch (Switches.Text("--werkzeug"))
        {
            case "lager": Tool.Waehle(Werkzeug.Lager); break;
            case "acker": Tool.Waehle(Werkzeug.Acker); break;
            case "boot": Tool.Waehle(Werkzeug.Boot); break;
            case "bauen": Tool.Waehle(Werkzeug.Bauen); break;
        }
    }

    /// <summary>Werkzeugzustand (ADR 0017): Werkzeugleiste und Tastenkürzel bedienen denselben Zustand.</summary>
    public ToolState Tool { get; } = new();

    /// <summary>Anbaubar ist jede Pflanzenart, die die Förmlinge ernten.</summary>
    public List<PlantSpecies> Crops() =>
        _host.Sim.World.Ecology.Plants.Select(p => p.Species).Where(s => _host.Sim.Creatures?.Villagers?.Harvest.ContainsKey(s.Id) == true).ToList();

    public string FarmCropName => _host.Sim.World.Ecology.Plant(Tool.Pflanze)?.Species.Name ?? Tool.Pflanze;

    /// <summary>Strahl vom Bildschirm auf die waagrechte Ebene in Höhe y (Koordinaten relativ zum Gelände).</summary>
    private Vector3 RayOnPlane(Vector2 screen, float y)
    {
        var origin = _cam.ProjectRayOrigin(screen) - _terrain.Position;
        var dir = _cam.ProjectRayNormal(screen);
        if (Mathf.Abs(dir.Y) < 1e-4f) return origin;
        return origin + dir * ((y - origin.Y) / dir.Y);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        var w = _host.Sim.World;
        // Ziehen ist die Grundsteuerung zum Bauen und für Äcker: Drücken setzt den Start, Ziehen zeigt die Vorschau,
        // Loslassen platziert; Esc, Rücktaste oder Rechtsklick brechen ab.
        if ((Tool.Werkzeug is Werkzeug.Bauen or Werkzeug.Acker) && HandleDrag(e)) return;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
        {
            if (Tool.Werkzeug == Werkzeug.Lager)
            {
                int f = PickField(mb.Position, out _);
                if (f >= 0) w.Village.SetStorage(w.Terrain, f, !w.Village.Storage[f]);
            }
            else if (Tool.Werkzeug == Werkzeug.Boot)
            {
                int f = PickField(mb.Position, out _);
                if (f >= 0 && w.Village.BoatAt(f) != null)
                {
                    if (mb.CtrlPressed) w.Village.CycleBoatUrgency(f);
                    else w.Village.RemoveBoat(w, f);
                }
                else if (f >= 0) w.Village.PlanBoat(w, f);
            }
            else Pick(mb.Position);
        }
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } rb)
        {
            // Rechtsklick: die Spielfigur geht dorthin
            int f = PickField(rb.Position, out _);
            if (f >= 0 && w.Village.Player is { Alive: true }) CreatureSystem.OrderMove(w, f);
        }
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.Keycode == Key.F && _selected != null) _follow = !_follow;
            if (k.Keycode == Key.K) _chronicle.Visible = !_chronicle.Visible;
            // Werkzeug-Tasten laufen über InputMap-Aktionen (ADR 0017), wie die Knöpfe der Werkzeugleiste.
            if (w.Village.HasArrived)
            {
                if (e.IsActionPressed("werkzeug_lager")) { Tool.Wechsle(Werkzeug.Lager); CancelDrag(); }
                if (e.IsActionPressed("werkzeug_acker")) { Tool.Wechsle(Werkzeug.Acker); CancelDrag(); }
                if (e.IsActionPressed("werkzeug_bauen")) { Tool.Wechsle(Werkzeug.Bauen); CancelDrag(); }
                if (e.IsActionPressed("werkzeug_boot")) { Tool.Wechsle(Werkzeug.Boot); CancelDrag(); }
            }
            if (Tool.Werkzeug == Werkzeug.Bauen)
            {
                if (e.IsActionPressed("bauteil_wechsel")) { Tool.NaechstesBauteil(); GetViewport().SetInputAsHandled(); }
                if (e.IsActionPressed("material_wechsel")) Tool.NaechstesMaterial();
                if (e.IsActionPressed("dringlichkeit_wechsel")) Tool.NaechsteDringlichkeit();
            }
            if (e.IsActionPressed("pflanze_wechsel") && Tool.Werkzeug == Werkzeug.Acker)
            {
                var crops = Crops();
                if (crops.Count > 0) Tool.NaechstePflanze(crops.Select(c => c.Id).ToList());
                GetViewport().SetInputAsHandled();
            }
            if (k.Keycode == Key.P && w.Village.Player is { Alive: true } p) { _selected = p; _follow = true; }
            if (k.Keycode is Key.W or Key.A or Key.S or Key.D) _follow = false;
        }
    }

    /// <summary>Eine Stufe zurück (Esc): Ziehen abbrechen, sonst Modus beenden, sonst Auswahl aufheben.</summary>
    /// <returns>false, wenn es nichts zurückzunehmen gab.</returns>
    public bool StepBack()
    {
        if (Dragging) CancelDrag();
        else if (Tool.Werkzeug != Werkzeug.Beobachten) Tool.Waehle(Werkzeug.Beobachten);
        else if (_selected != null || _field >= 0) { _selected = null; _field = -1; _follow = false; }
        else return false;
        return true;
    }

    /// <summary>Feld unter dem Mauszeiger, oder -1; <paramref name="hit"/> ist der Punkt auf der Deckfläche.</summary>
    private int PickField(Vector2 screen, out Vector3 hit)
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
            hit = p;
            return f;
        }
        hit = default;
        return -1;
    }

    private void Pick(Vector2 screen)
    {
        int f = PickField(screen, out var p);
        if (f < 0) return;
        var w = _host.Sim.World;
        _field = f;
        _selected = null;
        float best = 0.7f;
        foreach (var c in w.Creatures.All)
        {
            if (!w.Village.IsKnown(c.Field)) continue; // im Nebel sieht man niemanden
            var cp = _creatures.LocalPositionOf(c);
            float dist = new Vector2(cp.X - p.X, cp.Z - p.Z).Length();
            if (dist < best) { best = dist; _selected = c; }
        }
        _follow = false;
    }

    public override void _Process(double delta)
    {
        if (_chronicle.Visible)
        {
            UpdateChronicle();
            // unten rechts verankert, wächst nach oben; über der Werkzeugleiste, damit die breite
            // Bau-Unterleiste die Chronik nicht verdeckt (bis sie Schritt 5 zum Fenster macht)
            _chronicle.Size = _chronicle.GetCombinedMinimumSize();
            var leiste = GetNodeOrNull<Control>("../UI/Werkzeugleiste");
            float auf = leiste is { Visible: true } ? leiste.Size.Y + 24 : 12;
            _chronicle.Position = GetViewport().GetVisibleRect().Size - _chronicle.Size - new Vector2(12, auf);
        }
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

    private static string Rate(float x) => x >= 0.7f ? "gut" : x >= 0.35f ? "mäßig" : x > 0.05f ? "schlecht" : "ungeeignet";

    private string DescribeField(int i)
    {
        var w = _host.Sim.World;
        var t = w.Terrain;
        var e = w.Ecology;
        var sb = new StringBuilder();
        var (col, row) = (i % t.Width, i / t.Width);
        sb.AppendLine(t.Layers[i] == 0 ? $"Meer  ({col}, {row})" : $"Feld ({col}, {row}), Schicht {t.Layers[i]}");
        if (t.Layers[i] == 0) { AppendFish(sb, e, i); return sb.ToString(); }
        if (!w.Village.IsKnown(i)) { sb.Append("Unerforscht: die Spielfigur war noch nicht hier."); return sb.ToString(); }
        float windHere = e.WindExposure[i];
        sb.AppendLine($"Wind hier: {(windHere < 0.6f ? "geschützt" : windHere < 0.9f ? "etwas geschützt" : windHere < 1.15f ? "offen" : "ausgesetzt")} ({windHere * 100:0} %, {e.Wind[i]:0.0} m/s)");
        if (w.Village.Storage[i]) sb.AppendLine("Lager");
        if (w.Village.Farms.TryGetValue(i, out var farm))
        {
            string stage = farm.Stage switch
            {
                FarmStage.Planned => "geplant, noch zu roden",
                FarmStage.Tilled => farm.NoSeedUntil > w.Tick ? "gerodet, kein Saatgut zu finden" : "gerodet, wartet auf Saat",
                _ => "gesät",
            };
            sb.AppendLine($"Acker ({e.Plant(farm.Crop)?.Species.Name}): {stage}, Dringlichkeit {farm.Urgency}");
        }
        if (w.Village.BoatAt(i) is { } boat)
            sb.AppendLine(boat.Stage == BoatStage.Built
                ? $"Boot: {(boat.UserId >= 0 ? "draußen beim Fischen" : "liegt am Ufer")}"
                : $"Boot geplant: Holz {boat.Delivered:0}/{boat.Cost}, gebaut {boat.Progress / Boat.WorkDays * 100:0} %, Dringlichkeit {boat.Urgency}" + (boat.NoMaterialUntil > w.Tick ? ", kein Holz zu finden" : ""));
        else if (Tool.Werkzeug == Werkzeug.Boot && !Boat.IsShore(w, i)) sb.AppendLine("Hier kann kein Boot liegen: kein tiefes Wasser (ab 30 cm) daneben");
        var plansHere = w.Building.Plans.Where(p => p.Site.WorkField(t, p.Key) == i).ToList();
        if (plansHere.Count > 0)
        {
            sb.AppendLine($"Baupläne: {plansHere.Count}");
            foreach (var p in plansHere.Take(4))
                sb.AppendLine($"  {ToolState.PartName(p.Key.Kind)} aus {p.Material.Name}: Material {p.Delivered:0}/{p.Cost}, Dringlichkeit {p.Urgency}" +
                              (p.NoMaterialUntil > w.Tick ? ", kein Material zu finden" : ""));
        }
        if (Tool.Werkzeug == Werkzeug.Acker && e.Plant(Tool.Pflanze) is { } crop)
        {
            // wie gut die gewählte Pflanze hier gedeiht: Feuchte und Wärme
            float fit = crop.Species.MoistureFit(e.Moisture[i]);
            float warm = Math.Clamp((e.MeanTemperature[i] - crop.Species.MinTemp) / 0.3f, 0f, 1f);
            sb.AppendLine($"Für {crop.Species.Name}: Feuchte {Rate(fit)}, Wärme {Rate(warm)}");
        }
        foreach (var s in w.Stacks.On(i)) sb.AppendLine($"Stapel: {s.Amount:0} {s.Good.Name}");
        sb.AppendLine($"Temperatur {EcologyState.ToCelsius(e.Temperature[i]):0.0} °C");
        sb.AppendLine($"Feuchtigkeit {e.Moisture[i] * 100:0} %");
        if (e.WaterDepth[i] > 0.005f) sb.AppendLine($"Wasserstand {e.WaterDepth[i]:0.00} Schichten");
        if (e.Snow[i] > 0.01f) sb.AppendLine($"Schnee {e.Snow[i] * 100:0} %");
        if (e.Springs.Contains(i)) sb.AppendLine("Quelle");
        AppendFish(sb, e, i);
        sb.AppendLine("Bewuchs:");
        foreach (var p in e.Plants.Where(p => p.Density[i] > 0.01f).OrderByDescending(p => p.Density[i]))
            sb.AppendLine($"  {p.Species.Name} {p.Density[i] * 100:0} %");
        var here = w.Creatures.On(i);
        if (here.Count > 0)
            sb.AppendLine("Tiere: " + string.Join(", ", here.GroupBy(c => c.Species.Name).Select(g => $"{g.Count()} {g.Key}")));
        return sb.ToString();
    }

    /// <summary>Fischbestände eines Felds (ADR 0015).</summary>
    private static void AppendFish(StringBuilder sb, EcologyState e, int i)
    {
        var fish = e.Fish.Where(f => f.Density[i] > 0.01f).OrderByDescending(f => f.Density[i]).ToList();
        if (fish.Count == 0) return;
        sb.AppendLine("Fische:");
        foreach (var f in fish) sb.AppendLine($"  {f.Species.Name} {f.Density[i] * 100:0} %");
    }

    private string DescribeCreature(Creature c)
    {
        if (c is Foermling fm) return DescribeFoermling(fm);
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

    /// <summary>Infofenster eines Förmlings: Bedürfnisse, Merkmale, Beziehungen, Zuhause, Handlung samt Grund.</summary>
    private string DescribeFoermling(Foermling f)
    {
        var w = _host.Sim.World;
        int daysPerYear = w.Calendar.DaysPerYear;
        var sb = new StringBuilder();
        sb.AppendLine($"{f.Name}{(f.IsPlayer ? " (Spielfigur, Architekt)" : "")}");
        sb.AppendLine($"Förmling, {Thoughts.ShapeName(f.Shape)}, {(f.Female ? "weiblich" : "männlich")}, {f.Age / daysPerYear:0} Jahre");
        if (!f.Alive) { sb.AppendLine($"ist {VillageSystem.DeathText(f.Cause)}"); return sb.ToString(); }
        sb.AppendLine($"{f.Name} {Thoughts.Explain(f, w)}.");
        sb.AppendLine();
        sb.AppendLine($"Hunger {Bar(f.Hunger)}");
        sb.AppendLine($"Durst  {Bar(f.Thirst)}");
        sb.AppendLine($"Müde   {Bar(f.Tiredness)}");
        sb.AppendLine($"Gesund {Bar(f.Health)}");
        sb.AppendLine();
        sb.AppendLine($"Mut          {Bar(f.Courage)}");
        sb.AppendLine($"Fleiß        {Bar(f.Diligence)}");
        sb.AppendLine($"Geselligkeit {Bar(f.Sociability)}");
        sb.AppendLine();
        sb.AppendLine(f.Carried != null ? $"Trägt: {f.CarriedAmount:0} {f.Carried.Name}" : "Trägt nichts");
        sb.AppendLine("Zuhause: noch keins");
        sb.AppendLine("Beziehungen: noch keine");
        sb.AppendLine($"Temperatur {EcologyState.ToCelsius(w.Ecology.Temperature[f.Field]):0} °C");
        sb.Append(_follow ? "F: nicht mehr folgen" : "F: Kamera folgt");
        return sb.ToString();
    }

    /// <summary>Holzfenster aus dem Theme; schluckt Klicks und Mausrad.</summary>
    private static PanelContainer MakePanel() => new() { MouseForcePassScrollEvents = false };

    private static readonly string[] SeasonShort = { "Frühling", "Sommer", "Herbst", "Winter" };

    private void UpdateChronicle()
    {
        var w = _host.Sim.World;
        var entries = w.Village.Chronicle;
        var sb = new StringBuilder("Chronik (K)\n");
        for (int i = Math.Max(0, entries.Count - 11); i < entries.Count; i++)
        {
            var e = entries[i];
            var d = w.Calendar.DateAt(e.Tick);
            sb.AppendLine($"J{d.Year + 1} {SeasonShort[(int)d.Season]} T{d.DayOfSeason + 1}: {e.Text}");
        }
        _chronicleText.Text = sb.ToString().TrimEnd();
    }

    private static string Bar(float v)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(v * 10), 0, 10);
        return new string('■', n) + new string('□', 10 - n);
    }
}
