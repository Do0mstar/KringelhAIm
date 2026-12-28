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
/// Beobachter-Modus: Klick auf Feld oder Tier wählt es, das Infofenster (ADR 0017) beschreibt es;
/// F folgt dem gewählten Tier, V, O und R schalten Sichtkegel, gemerkte Orte und Geruchsfeld um
/// (ADR 0018/0019/0021), K zeigt die Chronik.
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
    private MeshInstance3D _marker = null!;
    private PanelContainer _chronicle = null!;
    private Label _chronicleText = null!;

    private int _field = -1;
    private Creature? _selected;
    private bool _follow;

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _rig = GetNode<CameraRig>(CameraRigPath);
        _cam = _rig.GetNode<Camera3D>("Camera3D");
        _terrain = GetNode<Node3D>(TerrainPath);
        _rig.PointAt = PointAt;
        _rig.ScriptPointer = () => _scriptMouse;
        _rig.ShiftRightTaken = () => _brush;
        _rig.RightDown += () => (_rightOn, _rightLash) = ((_held, _row), _lashHover);
        _rig.ShortRightClick += click =>
        {
            // im Baumodus zwischen Drücken und Loslassen gegriffen oder losgelassen: der Klick galt etwas anderem
            if (!BauPhysikAktiv || _rightOn == (_held, _row)) Dispatch(click);
        };
        _rig.PanStarted += () => _follow = false;
        _creatures = GetNode<CreatureView>(CreaturesPath);

        var layer = new CanvasLayer();
        AddChild(layer);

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
        CreateForms(layer);
        CreateBuildingTool(layer);
        CreateFireTool(layer);
        CreateBauPhysik(layer);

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
            // "-- --toepferei": Kamera aufs Lager, dort stehen die Schalen
            if (Switches.Has("--toepferei") && _host.Sim.World.Village.StorageFields.Count > 0)
            {
                var land = _host.Sim.World.Terrain;
                int store = _host.Sim.World.Village.StorageFields[0];
                _rig.Position = HexMetrics.Center(land, store, land.Layers[store]) + _terrain.Position;
            }
            // "-- --runde": Kamera aufs Feuer
            if (WorldBuilder.Round && _host.Sim.World.Building.Fires.FirstOrDefault() is { } round)
            {
                var land = _host.Sim.World.Terrain;
                _rig.Position = HexMetrics.Center(land, round.Field, land.Layers[round.Field]) + _terrain.Position;
            }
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
            case "basteln": Tool.Waehle(Werkzeug.Basteln); break;
            case "formen": Tool.Waehle(Werkzeug.Formen); break;
        }
        // für Bildprüfungen: "-- --formen" legt neben der Spielfigur ein Bauvorhaben mit Steinring an (ADR 0025)
        if (Switches.Has("--formen")) SetupFormDemo();
        // "-- --bauablauf=N": spielt den Bauablauf mit gespielten Mausereignissen bis Schritt N (Observer.Bauablauf.cs)
        // "-- --bauphysik=ring:N", "=stapel:N", "=geruest:N" …: Bau-Versuch mit gespielter Maus (Observer.Bauphysik.Ablauf.cs, .Geruest.cs)
        if (Switches.Text("--bauphysik") is { Length: > 0 } bauphysik) SetupBauPhysikScript(bauphysik);
        if (Switches.Text("--bauablauf") is { Length: > 0 } ablauf && int.TryParse(ablauf, out int schritte)) SetupBuildScript(schritte);
        // für Bildprüfungen: "-- --feuerstelle" wählt das Feld der Feuerstelle (Feuerzustand im Infofenster und Feuer-Panel)
        if (Switches.Has("--feuerstelle"))
            _field = _host.Sim.World.Building.FormPlots.FirstOrDefault(p => p.Type?.Id == FireSystem.FireplaceId)?.Field ?? -1;

        // für Bildprüfungen: "-- --auswahl=tier", "--auswahl=foermling" (der erste, der nicht die Spielfigur ist) oder
        // "--auswahl=feld" wählt gleich für das Infofenster vor
        switch (Switches.Text("--auswahl"))
        {
            case "tier": if (_host.Sim.World.Village.Player is { Alive: true } p) _selected = p; break;
            case "feld": if (_host.Sim.World.Village.Player is { } wahl) _field = wahl.Field; break;
            case "foermling": if (_host.Sim.World.Village.Members.FirstOrDefault(m => !m.IsPlayer && m.Alive) is { } other) _selected = other; break;
        }
    }

    /// <summary>Werkzeugzustand (ADR 0017): Werkzeugleiste und Tastenkürzel bedienen denselben Zustand.</summary>
    public ToolState Tool { get; } = new();

    /// <summary>Das gewählte Tier, oder null; das Infofenster zeigt es im Reiter Tier.</summary>
    public Creature? Auswahl => _selected;

    /// <summary>Das gewählte Feld oder -1; das Infofenster zeigt es im Reiter Feld.</summary>
    public int Feldauswahl => _field;

    /// <summary>Folgt die Kamera dem gewählten Tier (F-Taste oder Knopf im Infofenster)?</summary>
    public bool Follow => _follow;

    /// <summary>Folge um (F-Taste oder Knopf im Infofenster).</summary>
    public void WechsleFollow() { if (_selected != null) _follow = !_follow; }

    /// <summary>Ein bestimmtes Tier oder einen Förmling auswählen (Klick auf eine Person im Infofenster).</summary>
    public void WaehleTier(Creature tier) { _selected = tier; _field = -1; _follow = false; }

    /// <summary>Auswahl aufheben (Knopf „Schließen" im Infofenster oder die Esc-Stufe).</summary>
    public void AuswahlAufheben() { _selected = null; _field = -1; _follow = false; }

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

    /// <summary>Der Mauszeiger, auch der gespielte eines Ablaufs; beim Drehen der Sicht steht er still.</summary>
    private Vector2 Pointer => _rig.Pointer;

    /// <summary>Weltpunkt unter einem Bildpunkt, für Zoom und Verschieben der Kamera.</summary>
    private Vector3 PointAt(Vector2 screen)
    {
        if (BauPhysikAktiv) return BuildPointAt(screen);
        // beim Folgen bleibt das Tier in der Mitte
        if (_follow) return _rig.Position;
        return PickField(screen, out var hit) >= 0 ? hit + _terrain.Position : _rig.OnViewPlane(screen, _rig.Position);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        // Rechte Taste: ziehen dreht die Sicht, ein kurzer Klick kommt beim Loslassen von der Kamera (ShortRightClick);
        // nur der Lehm-Pinsel kratzt schon beim Drücken
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right } right)
        {
            if (_scraping || right is { Pressed: true, ShiftPressed: true }) HandleBrush(e);
            return;
        }
        Dispatch(e);
    }

    /// <summary>Verteilt eine Eingabe an Baumodus, Werkzeuge und Auswahl.</summary>
    private void Dispatch(InputEvent e)
    {
        var w = _host.Sim.World;
        // Ziehen ist die Grundsteuerung zum Bauen und für Äcker: Drücken setzt den Start, Ziehen zeigt die Vorschau,
        // Loslassen platziert; Esc, Rücktaste oder Rechtsklick brechen ab.
        if (HandleBauPhysik(e)) return;
        if ((Tool.Werkzeug is Werkzeug.Bauen or Werkzeug.Acker) && HandleDrag(e)) return;
        if (Tool.Werkzeug == Werkzeug.Formen && HandleForms(e)) return;
        if (Tool.Werkzeug == Werkzeug.Basteln && HandleBuildingTool(e)) return;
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
            if (k.Keycode == Key.F) WechsleFollow();
            if (k.Keycode == Key.K) _chronicle.Visible = !_chronicle.Visible;
            if (k.Keycode == Key.V) _showCone = !_showCone;
            if (k.Keycode == Key.O) _showPlaces = !_showPlaces;
            if (k.Keycode == Key.R) ToggleScent(k.ShiftPressed);
            // Werkzeug-Tasten laufen über InputMap-Aktionen (ADR 0017), wie die Knöpfe der Werkzeugleiste.
            if (w.Village.HasArrived)
            {
                if (e.IsActionPressed("werkzeug_lager")) { Tool.Wechsle(Werkzeug.Lager); CancelDrag(); }
                if (e.IsActionPressed("werkzeug_acker")) { Tool.Wechsle(Werkzeug.Acker); CancelDrag(); }
                if (e.IsActionPressed("werkzeug_bauen")) { Tool.Wechsle(Werkzeug.Basteln); CancelDrag(); }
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
        if (_span != null) CancelSpan(); // erst das Angefangene abbrechen, nicht gleich den Baumodus beenden
        else if (_row != null) CancelRow();
        else if (BauPhysikAktiv) FinishBauPhysik();
        else if (Dragging) CancelDrag();
        else if (Tool.Werkzeug != Werkzeug.Beobachten) Tool.Waehle(Werkzeug.Beobachten);
        else if (_selected != null || _field >= 0) AuswahlAufheben();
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
        UpdateCone();
        UpdatePlaces();
        UpdateScent(delta);
        ProcessForms();
        ProcessBuildingTool();
        ProcessFire();
        ProcessBauPhysik();
        ProcessStands();

        if (_selected != null)
        {
            var pos = _creatures.LocalPositionOf(_selected) + _creatures.Position;
            _marker.Position = pos + new Vector3(0, 0.03f, 0);
            _marker.Visible = _selected.Alive;
            if (_follow && _selected.Alive) _rig.Position = _rig.Position.Lerp(pos, 0.15f);
        }
        else if (_field >= 0)
        {
            var t = _host.Sim.World.Terrain;
            _marker.Position = HexMetrics.Center(t, _field, t.Layers[_field]) + _terrain.Position + new Vector3(0, 0.03f, 0);
            _marker.Visible = true;
        }
        else _marker.Visible = false;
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

    /// <summary>
    /// Sinneszeilen fürs Infofenster (ADR 0018/0019/0021): wie weit das Tier sieht und riecht, was es gemerkt hat,
    /// dazu die Tipps der Tasten V (Sichtkegel), O (gemerkte Orte) und R (Geruchsfeld).
    /// </summary>
    internal string SinnenInfo(Creature c)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Sicht {c.Senses.SightRange(c.Species):0.0} Felder, Kegel {c.Senses.SightAngle:0}°, Gehör {c.Senses.HearingRange:0.0}, Riechweite {c.Senses.Smell:0.0}");
        sb.AppendLine(_showCone ? "V: Sichtkegel aus" : "V: Sichtkegel zeigen");
        sb.AppendLine(ScentInfo());
        if (c.Memory.Count > 0)
        {
            int Count(PlaceKind k) => c.Memory.Count(p => p.Kind == k);
            sb.AppendLine($"Gemerkt: {Count(PlaceKind.Water)} Wasser, {Count(PlaceKind.Food)} Futter, {Count(PlaceKind.Hunt)} Jagd, {Count(PlaceKind.Danger)} Gefahr");
            sb.AppendLine(_showPlaces ? "O: Orte aus" : "O: gemerkte Orte zeigen");
        }
        return sb.ToString();
    }
}
