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
    private PopulationChart _chart = null!;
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
        [ActionKind.Alert] = "ist wachsam",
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
        _panel.Position = new Vector2(-330, 70);
        _panel.CustomMinimumSize = new Vector2(310, 0);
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
        CreateCone();
        CreatePlaces();
        CreateScent();

        // Chronik unten rechts (Taste K)
        _chronicle = MakePanel();
        _chronicle.CustomMinimumSize = new Vector2(450, 0);
        _chronicleText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(426, 0) };
        _chronicleText.AddThemeFontSizeOverride("font_size", 13);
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
                BuildMode = true;
                _dragStart = new Vector3(x, (f >= 0 ? t.Layers[f] : 0) * HexMetrics.LayerStep, y);
                _dragEnd = _dragStart.Value + new Vector3(2.2f, 0, 0.9f);
                CallDeferred(MethodName.UpdatePreview);
            }
        }
    }

    /// <summary>Lager-Modus (Taste L): Linksklick macht ein Feld zum Lager oder hebt das auf.</summary>
    public bool StorageMode { get; private set; }

    /// <summary>Boot-Modus (Taste N, ADR 0015): Linksklick auf ein Uferfeld plant ein Boot oder nimmt es zurück, Strg+Klick ändert die Dringlichkeit.</summary>
    public bool BoatMode { get; private set; }

    /// <summary>Acker-Modus (Taste G): Linksklick legt einen Acker an oder hebt ihn auf, Umschalt+Klick ändert die Dringlichkeit, Tab die Pflanze.</summary>
    public bool FarmMode { get; private set; }
    /// <summary>Pflanzenart für neue Äcker.</summary>
    public string FarmCrop { get; private set; } = "wildgetreide";

    /// <summary>Anbaubar ist jede Pflanzenart, die die Förmlinge ernten.</summary>
    private List<PlantSpecies> Crops() =>
        _host.Sim.World.Ecology.Plants.Select(p => p.Species).Where(s => _host.Sim.Creatures?.Villagers?.Harvest.ContainsKey(s.Id) == true).ToList();

    public string FarmCropName => _host.Sim.World.Ecology.Plant(FarmCrop)?.Species.Name ?? FarmCrop;

    /// <summary>Bau-Modus (Taste B): Ziehen plant Wände, Türen oder Böden; Decken plant der Bauplatz selbst über geschlossenen Räumen (ADR 0016); Tab Bauteil, M Material, U Dringlichkeit.</summary>
    public bool BuildMode { get; private set; }
    public PartKind BuildKind { get; private set; } = PartKind.Wall;
    public string BuildMaterialId { get; private set; } = "holz";
    public int BuildUrgency { get; private set; } = 2;

    public static string PartName(PartKind k) => k switch
    {
        PartKind.Wall => "Wand", PartKind.Door => "Tür", PartKind.Floor => "Boden", _ => "Decke",
    };

    public string BuildMaterialName => MaterialCatalog.Get(BuildMaterialId)?.Name ?? BuildMaterialId;

    /// <summary>Passt das Material nicht zum Bauteil, das nächste nehmen, das passt.</summary>
    private void FitMaterial(int step = 0)
    {
        var all = MaterialCatalog.Default;
        int i = Math.Max(0, all.ToList().FindIndex(m => m.Id == BuildMaterialId));
        for (int n = 0; n < all.Count; n++)
        {
            var m = all[(i + step + n) % all.Count];
            if (m.Allows(BuildKind)) { BuildMaterialId = m.Id; return; }
        }
    }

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
        if ((BuildMode || FarmMode) && HandleDrag(e)) return;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
        {
            if (StorageMode)
            {
                int f = PickField(mb.Position, out _);
                if (f >= 0) w.Village.SetStorage(w.Terrain, f, !w.Village.Storage[f]);
            }
            else if (BoatMode)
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
            if (k.Keycode == Key.C) _chart.Cycle();
            if (k.Keycode == Key.K) _chronicle.Visible = !_chronicle.Visible;
            if (k.Keycode == Key.V) _showCone = !_showCone;
            if (k.Keycode == Key.O) _showPlaces = !_showPlaces;
            if (k.Keycode == Key.R) ToggleScent(k.ShiftPressed);
            if (k.Keycode == Key.L && w.Village.HasArrived) { StorageMode = !StorageMode; FarmMode = BuildMode = BoatMode = false; }
            if (k.Keycode == Key.G && w.Village.HasArrived) { FarmMode = !FarmMode; StorageMode = BuildMode = BoatMode = false; CancelDrag(); }
            if (k.Keycode == Key.B && w.Village.HasArrived) { BuildMode = !BuildMode; StorageMode = FarmMode = BoatMode = false; CancelDrag(); }
            if (k.Keycode == Key.N && w.Village.HasArrived) { BoatMode = !BoatMode; StorageMode = FarmMode = BuildMode = false; CancelDrag(); }
            if (BuildMode)
            {
                if (k.Keycode == Key.Tab)
                {
                    BuildKind = BuildKind switch { PartKind.Wall => PartKind.Door, PartKind.Door => PartKind.Floor, _ => PartKind.Wall };
                    FitMaterial();
                    GetViewport().SetInputAsHandled();
                }
                if (k.Keycode == Key.M) FitMaterial(1);
                if (k.Keycode == Key.U) BuildUrgency = BuildUrgency % BuildingState.MaxUrgency + 1;
            }
            if (k.Keycode == Key.Tab && FarmMode)
            {
                var crops = Crops();
                if (crops.Count > 0) FarmCrop = crops[(crops.FindIndex(c => c.Id == FarmCrop) + 1) % crops.Count].Id;
                GetViewport().SetInputAsHandled();
            }
            if (k.Keycode == Key.P && w.Village.Player is { Alive: true } p) { _selected = p; _follow = true; }
            if (k.Keycode == Key.Escape) { _selected = null; _field = -1; _follow = false; StorageMode = false; FarmMode = false; BuildMode = false; BoatMode = false; CancelDrag(); }
            if (k.Keycode is Key.W or Key.A or Key.S or Key.D) _follow = false;
        }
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
            // unten rechts verankert, wächst nach oben
            _chronicle.Size = _chronicle.GetCombinedMinimumSize();
            _chronicle.Position = GetViewport().GetVisibleRect().Size - _chronicle.Size - new Vector2(12, 12);
        }
        if (_selected != null && !_selected.Alive && _selected.DiedAtTick >= 0 && _host.Sim.World.Tick - _selected.DiedAtTick > 2000)
            _selected = null;
        UpdateCone();
        UpdatePlaces();
        UpdateScent(delta);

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
        else if (BoatMode && !Boat.IsShore(w, i)) sb.AppendLine("Hier kann kein Boot liegen: kein tiefes Wasser (ab 30 cm) daneben");
        var plansHere = w.Building.Plans.Where(p => p.Site.WorkField(t, p.Key) == i).ToList();
        if (plansHere.Count > 0)
        {
            sb.AppendLine($"Baupläne: {plansHere.Count}");
            foreach (var p in plansHere.Take(4))
                sb.AppendLine($"  {PartName(p.Key.Kind)} aus {p.Material.Name}: Material {p.Delivered:0}/{p.Cost}, Dringlichkeit {p.Urgency}" +
                              (p.NoMaterialUntil > w.Tick ? ", kein Material zu finden" : ""));
        }
        if (FarmMode && e.Plant(FarmCrop) is { } crop)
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
        sb.AppendLine($"Sicht {c.Senses.SightRange(c.Species):0.0} Felder, Kegel {c.Senses.SightAngle:0}°, Gehör {c.Senses.HearingRange:0.0}, Riechweite {c.Senses.Smell:0.0}");
        sb.AppendLine(_showCone ? "V: Sichtkegel aus" : "V: Sichtkegel zeigen");
        sb.AppendLine(ScentInfo());
        if (c.Memory.Count > 0)
        {
            int Count(PlaceKind k) => c.Memory.Count(p => p.Kind == k);
            sb.AppendLine($"Gemerkt: {Count(PlaceKind.Water)} Wasser, {Count(PlaceKind.Food)} Futter, {Count(PlaceKind.Hunt)} Jagd, {Count(PlaceKind.Danger)} Gefahr");
            sb.AppendLine(_showPlaces ? "O: Orte aus" : "O: gemerkte Orte zeigen");
        }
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

    private static PanelContainer MakePanel()
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.12f, 0.13f, 0.12f, 0.82f), ContentMarginLeft = 12, ContentMarginRight = 12,
            ContentMarginTop = 10, ContentMarginBottom = 10, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
            CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
        });
        return p;
    }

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
