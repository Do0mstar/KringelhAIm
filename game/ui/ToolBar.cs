using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game.Ui;

/// <summary>
/// Werkzeugleiste (ADR 0017) unten: ein Knopf je Werkzeug, das aktive Werkzeug öffnet
/// darüber seine Unterleiste (Bauteil, Material, Dringlichkeit, Pflanze). Knöpfe und
/// Tastenkürzel bedienen denselben <see cref="ToolState"/>, die Zeile darunter zeigt
/// den Hinweis zum Werkzeug und das laufende Ziehen.
/// </summary>
public partial class ToolBar : PanelContainer
{
    private Observer _observer = null!;
    private SimulationHost _host = null!;
    private ToolState _tool = null!;
    private readonly Dictionary<Werkzeug, Button> _werkzeuge = new();
    private readonly Dictionary<PartKind, Button> _bauteile = new();
    private readonly Dictionary<string, Button> _materialien = new();
    private readonly Dictionary<int, Button> _dringlichkeiten = new();
    private readonly Dictionary<string, Button> _pflanzen = new();
    private readonly Dictionary<ShapeKind, Button> _formen = new();
    private readonly Dictionary<string, Button> _formMaterialien = new();
    private readonly Dictionary<string, Button> _gebaeude = new();
    private Control _unterBauen = null!, _unterAcker = null!, _unterFormen = null!;
    private Label _hinweis = null!, _hoehe = null!;
    private Button _rueck = null!;
    private string _gezeigt = "";

    public override void _Ready()
    {
        _hinweis = GetNode<Label>("%Hinweis");
        _unterBauen = GetNode<Control>("%UnterleisteBauen");
        _unterAcker = GetNode<Control>("%UnterleisteAcker");
        _unterFormen = GetNode<Control>("%UnterleisteFormen");
    }

    public void Setup(Observer observer, SimulationHost host)
    {
        _observer = observer;
        _host = host;
        _tool = observer.Tool;

        var leiste = GetNode<HBoxContainer>("%Werkzeuge");
        AddWerkzeugKnopf(leiste, Werkzeug.Beobachten, "Beobachten", "", "Klick auf Felder und Tiere zeigt ihre Infos");
        AddWerkzeugKnopf(leiste, Werkzeug.Lager, "Lager", "L", "Linksklick macht ein bekanntes Feld zum Lager oder hebt es auf");
        AddWerkzeugKnopf(leiste, Werkzeug.Acker, "Äcker", "G", "Ziehen plant Äcker, Klick auf einen Acker hebt ihn auf");
        AddWerkzeugKnopf(leiste, Werkzeug.Boot, "Boote", "N", "Linksklick auf ein Uferfeld neben tiefem Wasser plant ein Boot (8 Holz)");
        AddWerkzeugKnopf(leiste, Werkzeug.Bauen, "Bauen", "B", "Ziehen plant Wände, Türen oder Böden");
        AddWerkzeugKnopf(leiste, Werkzeug.Formen, "Formen", "T", "Klick auf ein Feld macht es zum Bauraum, Ziehen plant Formen im 0,5-m-Raster");

        // je Gebäudetyp ein Knopf (Bauablauf aus Spielersicht, M1 Schritt 3)
        foreach (var typ in BuildingTypeCatalog.Default)
        {
            var b = new Button
            {
                Text = typ.Name, ToggleMode = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 48),
                TooltipText = $"Zeigt den Grundriss der {typ.Name} an der Maus, ein Klick legt den Bauraum an",
            };
            b.Pressed += () => _tool.WaehleGebaeude(typ.Id);
            leiste.AddChild(b);
            _gebaeude[typ.Id] = b;
        }
        // Versuch Schlafplatz (Gerüst aus Stöcken): gleicher Ablauf wie die Feuerstelle, ohne Gebäudetyp der Simulation
        var schlaf = new Button
        {
            Text = "Schlafplatz", ToggleMode = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 48),
            TooltipText = "Versuch: Feld wählen, dann ein Gerüst aus Stöcken, Astgabeln und Stangen bauen",
        };
        schlaf.Pressed += () => _tool.WaehleGebaeude(ToolState.SchlafplatzVersuch);
        leiste.AddChild(schlaf);
        _gebaeude[ToolState.SchlafplatzVersuch] = schlaf;

        // Unterleiste Formen: Grundform, Material, Höhe (ADR 0025)
        foreach (var k in new[] { ShapeKind.Box, ShapeKind.Cylinder, ShapeKind.Sphere })
        {
            var b = new Button { Text = ToolState.FormNameOf(k), ToggleMode = true, FocusMode = FocusModeEnum.None };
            b.Pressed += () => _tool.SetzeForm(k);
            GetNode<HBoxContainer>("%Formen").AddChild(b);
            _formen[k] = b;
        }
        foreach (var m in MaterialCatalog.Default)
        {
            var b = new Button { Text = m.Name, ToggleMode = true, FocusMode = FocusModeEnum.None };
            b.Pressed += () => _tool.SetzeFormMaterial(m.Id);
            GetNode<HBoxContainer>("%FormMaterialien").AddChild(b);
            _formMaterialien[m.Id] = b;
        }
        var hoehe = GetNode<HBoxContainer>("%Hoehe");
        var weniger = new Button { Text = "−", FocusMode = FocusModeEnum.None, TooltipText = "niedriger (−)" };
        weniger.Pressed += () => _tool.SetzeFormHoehe(_tool.FormHoehe - 1);
        _hoehe = new Label { CustomMinimumSize = new Vector2(64, 0), HorizontalAlignment = HorizontalAlignment.Center };
        var mehr = new Button { Text = "+", FocusMode = FocusModeEnum.None, TooltipText = "höher (+)" };
        mehr.Pressed += () => _tool.SetzeFormHoehe(_tool.FormHoehe + 1);
        hoehe.AddChild(weniger);
        hoehe.AddChild(_hoehe);
        hoehe.AddChild(mehr);
        _rueck = new Button { Text = "↶ Rückgängig", FocusMode = FocusModeEnum.None, TooltipText = "letzten Schritt zurücknehmen (Strg+Z)" };
        _rueck.Pressed += () => _observer.Undo();
        hoehe.AddChild(_rueck);

        // Unterleiste Bauen: Bauteil, Material, Dringlichkeit
        foreach (PartKind k in new[] { PartKind.Wall, PartKind.Door, PartKind.Floor })
        {
            var b = new Button { Text = ToolState.PartName(k), ToggleMode = true, FocusMode = FocusModeEnum.None };
            b.Pressed += () => _tool.SetzeBauteil(k);
            GetNode<HBoxContainer>("%Bauteile").AddChild(b);
            _bauteile[k] = b;
        }
        foreach (var m in MaterialCatalog.Default)
        {
            if (!m.HasParts) continue; // nur für Formen (ADR 0025)
            var b = new Button { Text = m.Name, ToggleMode = true, FocusMode = FocusModeEnum.None };
            b.Pressed += () => _tool.SetzeMaterial(m.Id);
            GetNode<HBoxContainer>("%Materialien").AddChild(b);
            _materialien[m.Id] = b;
        }
        foreach (int u in new[] { 1, 2, 3 })
        {
            var b = new Button { Text = ToolState.DringlichkeitsName(u), ToggleMode = true, FocusMode = FocusModeEnum.None };
            b.Pressed += () => _tool.SetzeDringlichkeit(u);
            GetNode<HBoxContainer>("%Dringlichkeiten").AddChild(b);
            _dringlichkeiten[u] = b;
        }

        // Unterleiste Äcker: Pflanzen (Arten, die die Förmlinge ernten)
        foreach (var p in _observer.Crops())
        {
            var b = new Button { Text = p.Name, ToggleMode = true, FocusMode = FocusModeEnum.None };
            b.Pressed += () => _tool.SetzePflanze(p.Id);
            GetNode<HBoxContainer>("%Pflanzen").AddChild(b);
            _pflanzen[p.Id] = b;
        }

        _tool.Geaendert += UpdateKnöpfe;
        UpdateKnöpfe();
    }

    /// <summary>Werkzeugknopf mit dem Kürzel klein in der Ecke, wie die Tempo-Knöpfe der oberen Leiste.</summary>
    private void AddWerkzeugKnopf(HBoxContainer leiste, Werkzeug w, string text, string taste, string tooltip)
    {
        var b = new Button
        {
            Text = text, ToggleMode = true, FocusMode = FocusModeEnum.None,
            TooltipText = taste.Length > 0 ? $"{tooltip} ({taste})" : tooltip,
            CustomMinimumSize = new Vector2(0, 48),
        };
        b.Pressed += () => _tool.Wechsle(w);
        if (taste.Length > 0)
        {
            var key = new Label { Text = taste, ThemeTypeVariation = "PaperLabel", HorizontalAlignment = HorizontalAlignment.Right };
            key.AddThemeFontSizeOverride("font_size", 15);
            key.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
            key.GrowHorizontal = GrowDirection.Begin;
            key.OffsetRight = -9;
            key.OffsetTop = 4;
            b.AddChild(key);
        }
        leiste.AddChild(b);
        _werkzeuge[w] = b;
    }

    /// <summary>Knöpfe folgen dem Werkzeugzustand, egal ob Maus, Tasten oder ein Prüfschalter ihn geändert hat.</summary>
    private void UpdateKnöpfe()
    {
        foreach (var (w, b) in _werkzeuge) b.SetPressedNoSignal(_tool.Werkzeug == w);
        foreach (var (id, b) in _gebaeude) b.SetPressedNoSignal(_tool.Werkzeug == Werkzeug.Gebaeude && _tool.GebaeudeTyp == id);
        foreach (var (k, b) in _bauteile) b.SetPressedNoSignal(_tool.Bauteil == k);
        foreach (var (id, b) in _materialien)
        {
            b.SetPressedNoSignal(_tool.MaterialId == id);
            b.Disabled = MaterialCatalog.Get(id)?.Allows(_tool.Bauteil) != true; // nur Materialien, die zum Bauteil passen
        }
        foreach (var (u, b) in _dringlichkeiten) b.SetPressedNoSignal(_tool.Dringlichkeit == u);
        foreach (var (id, b) in _pflanzen) b.SetPressedNoSignal(_tool.Pflanze == id);
        _unterBauen.Visible = _tool.Werkzeug == Werkzeug.Bauen;
        _unterAcker.Visible = _tool.Werkzeug == Werkzeug.Acker;
        foreach (var (k, b) in _formen) b.SetPressedNoSignal(_tool.Form == k);
        foreach (var (id, b) in _formMaterialien) b.SetPressedNoSignal(_tool.FormMaterialId == id);
        _hoehe.Text = $"{_tool.FormHoehe * FormGrid.CellMeters:0.0} m";
        _unterFormen.Visible = _tool.Werkzeug == Werkzeug.Formen;
    }

    public override void _Process(double delta)
    {
        // Die Leiste ergibt erst nach der Ankunft einen Sinn; der Hinweis folgt dem Werkzeug und dem laufenden Ziehen.
        Visible = _host.Sim.World.Village.HasArrived;
        if (!Visible) return;
        _rueck.Disabled = !_observer.CanUndo;
        var hinweis = (_observer.Dragging || _observer.Bauraum != null) && _observer.DragInfo.Length > 0 ? _observer.DragInfo
            : _observer.FormInfo.Length > 0 ? _observer.FormInfo : Hinweis();
        if (hinweis != _gezeigt)
        {
            _gezeigt = hinweis;
            _hinweis.Text = hinweis;
        }
        // jedes Bild unten anlegen: Die Höhe des umbrochenen Texts steht erst nach dem Layout fest
        SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize, 12);
    }

    private string Hinweis() => _observer.BauHausAktiv
        ? "Teil aus dem Baukasten ziehen · beim Halten: Rad hebt und senkt, Leertaste bindet an einen Ast oder gräbt ein · Umschalt+Rad dreht · auf den Baukasten: weg · Rechtsklick auf Bindung: lösen · Klick neben die Fläche: Feld dazu, Rechtsklick: weg · Q/E: Sicht · Mittlere Maustaste ziehen: Sicht drehen · Esc: zurück"
        : _observer.BauPhysikAktiv
        ? "Teil aus dem Baukasten ziehen, loslassen · beim Halten: Rad hebt und senkt (auch rechte Maustaste + Maus hoch/runter) · Umschalt+Rad dreht · Strg+Rad kippt · Leertaste bindet Stöcke · auf den Baukasten: weg · Mittlere Maustaste ziehen: Sicht drehen · Esc: zurück"
        : _tool.Werkzeug switch
    {
        Werkzeug.Lager => "Linksklick macht ein bekanntes Feld zum Lager oder hebt es auf · L oder Esc beendet",
        Werkzeug.Acker => "Ziehen plant Äcker, Klick auf einen Acker hebt ihn auf · Umschalt+Ziehen entfernt · Strg+Klick: Dringlichkeit · Tab: Pflanze · G oder Esc beendet",
        Werkzeug.Boot => "Linksklick auf ein Uferfeld neben tiefem Wasser plant ein Boot (8 Holz), Klick auf ein Boot nimmt es zurück · Strg+Klick: Dringlichkeit · N oder Esc beendet",
        Werkzeug.Bauen => "Ziehen plant · Umschalt+Ziehen entfernt · Strg+Klick: Dringlichkeit · Tab: Bauteil · M: Material · U: Dringlichkeit · B oder Esc beendet",
        Werkzeug.Formen => _observer.Bauraum is { } plot
            ? $"Klick setzt {_tool.FormName} aus {_tool.FormMaterialName}, Ziehen macht sie größer · Tab: Form · M: Material · +/− oder Umschalt+Rad: Höhe · Rechtsklick entfernt den markierten Block · Strg+Z: zurück · "
              + (plot.AllStand ? $"{plot.Shapes.Count} Blöcke, {plot.Volume:0.00} m³, alles steht" : "Rot: kippt") + " · T oder Esc beendet"
            : "Klick auf ein Feld macht es zum Bauraum · T oder Esc beendet",
        Werkzeug.Gebaeude when _tool.GebaeudeTyp == ToolState.SchlafplatzVersuch => "Klick wählt das Feld für den Schlafplatz: grün passt, rot nicht · Esc oder Rechtsklick bricht ab",
        Werkzeug.Gebaeude => $"Klick legt den Bauraum der {_tool.GebaeudeName} an (1 Feld): grün passt, rot nicht · Esc oder Rechtsklick bricht ab",
        _ => "Klick auf Felder und Tiere zeigt ihre Infos · Rechtsklick: die Spielfigur geht dorthin",
    };
}