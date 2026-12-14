using Godot;

namespace Kringelheim.Game.Ui;

/// <summary>Schlichte Zeile unten mittig zum laufenden Modus, bis Schritt 2 die Werkzeugleiste bringt.</summary>
public partial class ModeLine : PanelContainer
{
    private Observer _observer = null!;
    private Label _title = null!, _hint = null!;
    private string _shown = "";

    public override void _Ready()
    {
        _title = GetNode<Label>("%TitleLabel");
        _hint = GetNode<Label>("%HintLabel");
    }

    public void Setup(Observer observer) => _observer = observer;

    public override void _Process(double delta)
    {
        var (title, hint) = Describe(_observer);
        Visible = title.Length > 0;
        if (_observer.Dragging && _observer.DragInfo.Length > 0) hint = _observer.DragInfo;
        if (title + hint != _shown)
        {
            _shown = title + hint;
            _title.Text = title;
            _hint.Text = hint;
        }
        // jedes Bild unten anlegen: Die Höhe des umbrochenen Texts steht erst nach dem Layout fest
        if (Visible) SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize, 12);
    }

    private static (string Title, string Hint) Describe(Observer o)
    {
        if (o.StorageMode) return ("Lager", "Linksklick macht ein bekanntes Feld zum Lager oder hebt es auf · L oder Esc beendet");
        if (o.FarmMode)
            return ($"Äcker: {o.FarmCropName}", "Ziehen plant Äcker, Klick auf einen Acker hebt ihn auf · Umschalt+Ziehen entfernt · Strg+Klick: Dringlichkeit · Tab: Pflanze · G oder Esc beendet");
        if (o.BoatMode)
            return ("Boote", "Linksklick auf ein Uferfeld neben tiefem Wasser plant ein Boot (8 Holz), Klick auf ein Boot nimmt es zurück · Strg+Klick: Dringlichkeit · N oder Esc beendet");
        if (o.BuildMode)
            return ($"Bauen: {Observer.PartName(o.BuildKind)} aus {o.BuildMaterialName}, Dringlichkeit {o.BuildUrgency}",
                "Ziehen plant · Umschalt+Ziehen entfernt · Strg+Klick: Dringlichkeit · Tab: Bauteil · M: Material · U: Dringlichkeit · B oder Esc beendet");
        return ("", "");
    }
}
