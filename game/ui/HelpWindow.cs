using Godot;

namespace Kringelheim.Game.Ui;

/// <summary>Hilfe-Fenster mit allen Tasten (Knopf „?“ oder F1). Neue Tasten hier eintragen.</summary>
public partial class HelpWindow : PanelContainer
{
    /// <summary>Je Spalte die Karten, je Karte Überschrift und Zeilen (Taste, Wirkung).</summary>
    private static readonly (string Title, (string Key, string What)[] Rows)[][] Columns =
    {
        new (string, (string, string)[])[]
        {
            ("Umsehen", new[]
            {
                ("WASD / Pfeile", "Kamera schwenken"), ("Mausrad", "zum Zeiger zoomen"), ("Rechte Maustaste ziehen", "Sicht drehen und neigen"),
                ("Mittlere Maustaste ziehen", "Sicht verschieben"), ("Q / E", "Sicht um 90° drehen"),
                ("P", "zur Spielfigur"), ("F", "Auswahl folgen"), ("H", "von Haus zu Haus"), ("X", "Schnitt-Ansicht"),
            }),
            ("Auswählen", new[]
            {
                ("Linksklick", "Infos zu Feld, Tier, Förmling"), ("Rechtsklick (kurz)", "Spielfigur hinschicken"),
            }),
            ("Zeit", new[]
            {
                ("Leertaste", "Pause"), ("1 2 3 4", "Tempo x1, x4, x20, x100"),
            }),
        },
        new (string, (string, string)[])[]
        {
            ("Werkzeuge", new[]
            {
                ("B", "Bauen"), ("G", "Äcker"), ("L", "Lager"), ("N", "Boote"),
                ("Ziehen", "planen"), ("Umschalt+Ziehen", "entfernen"), ("Strg+Klick", "Dringlichkeit ändern"),
                ("Tab", "Pflanze wechseln (Äcker)"), ("Rücktaste", "Ziehen abbrechen"),
            }),
            ("Beim Bauen", new[]
            {
                ("Ziehen", "Teil aus dem Baukasten nehmen und ablegen"), ("Blätter, Lehm", "Kachel anklicken: Pinsel, mit linker Taste streichen"), ("Umschalt+Rechts", "mit Pinsel: wegnehmen"), ("F", "ganzen Bau zeigen"),
                ("Mausrad", "gehaltenes Teil höher oder tiefer"), ("Rechte Maustaste + Mausrad", "zoomen, auch mit Teil in der Hand"), ("Strg+Mausrad", "gehaltenes Teil kippen"),
                ("Umschalt+Mausrad", "gehaltenes Teil drehen"), ("Rechtsklick (kurz)", "Ast eingraben oder festbinden (auch Leertaste)"),
                ("Stock an stehendes Holz halten", "rastet ein: loslassen, aufs zweite Holz oder den Boden zeigen, Klick setzt"),
                ("Umschalt halten", "frei bewegen, ohne Einrasten"), ("Strg+Z", "letzte Querverbindung zurück"),
                ("Knopf Fertig", "Förmlinge dürfen es benutzen"),
            }),
            ("Fenster", new[]
            {
                ("K", "Chronik"), ("F1", "Hilfe"), ("F3", "Entwickleransicht"), ("C", "Kurven wechseln (Entwickleransicht)"), ("F9", "Zuschauer (Handy)"),
                ("Esc", "Schritt zurück, dann Menü"),
            }),
        },
    };

    public override void _Ready()
    {
        GetNode<Button>("%CloseButton").Pressed += Hide;
        var box = GetNode<Container>("%Columns");
        foreach (var cards in Columns)
        {
            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", 10);
            box.AddChild(column);
            foreach (var (title, rows) in cards) column.AddChild(Card(title, rows));
        }
    }

    private static PanelContainer Card(string title, (string Key, string What)[] rows)
    {
        var card = new PanelContainer { ThemeTypeVariation = "PaperCard", CustomMinimumSize = new Vector2(530, 0) };
        var box = new VBoxContainer();
        card.AddChild(box);
        box.AddChild(new Label { Text = title, ThemeTypeVariation = "PaperTitle" });
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 6);
        box.AddChild(grid);
        foreach (var (key, what) in rows)
        {
            var cap = new PanelContainer { ThemeTypeVariation = "KeyCap", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            cap.AddChild(new Label { Text = key, ThemeTypeVariation = "PaperLabel" });
            // feste Spaltenbreite, damit die Texte aller Karten untereinander stehen
            var cell = new HBoxContainer { CustomMinimumSize = new Vector2(180, 0) };
            cell.AddChild(cap);
            grid.AddChild(cell);
            grid.AddChild(new Label { Text = what, ThemeTypeVariation = "PaperLabel" });
        }
        return card;
    }
}
