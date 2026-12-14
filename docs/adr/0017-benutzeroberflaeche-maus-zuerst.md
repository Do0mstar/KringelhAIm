# Benutzeroberfläche: Maus zuerst, verspielt, Worte statt Zahlen

Adrian möchte eine richtige GUI statt Textzeilen und Tasten (Wunsch vom 14.12.2026). Abgestimmt im Thread
„GUI für Kringelheim planen“, Plan im Dokument „Kringelheim: Plan für die Benutzeroberfläche“.
Die Nummer 0016 ist im Dächer-Branch vergeben (Decken entstehen automatisch), deshalb 0017.

## Festlegungen

- **Maus zuerst.** Alle Werkzeuge und Einstellungen sind Knöpfe in sichtbaren Leisten. Jede heutige Taste bleibt als
  Kürzel und steht auf ihrem Knopf. Tasten laufen über die InputMap (Aktionen statt `Key.B`), F5–F8 bleiben frei.
- **Aufbau:** obere Leiste (Datum, Wetter, Dorfwerte mit Warnsymbolen, Zeitsteuerung, Menü), Werkzeugleiste unten
  mit Unterleiste je Werkzeug, Infofenster rechts mit Reitern und Knöpfen, Dorfleiste links, Meldungen unten rechts,
  Fenster für Chronik, Statistik und Hilfe. Esc wirkt stufenweise: Ziehen abbrechen, Werkzeug schließen, Auswahl
  aufheben, Pausemenü.
- **Deutlich verspielter Look:** Holzrahmen, Papierkarten, handgezeichnet wirkende Symbole, alles in einem Theme
  (`game/ui/theme.tres`). Grafiken und Schriften nur CC0 bzw. OFL, Quelle je Datei in `game/assets/ui/QUELLEN.md`.
- **Nur Worte und Symbole für Spieler:** Bedürfnisse, Wetter, Feldwerte erscheinen als Worte („hungrig“, „sehr
  durstig“) und Symbole, ohne Zahlen. Alle Zahlen, Seed, FPS, Tierkurven und Startschalter-Warnungen stehen in einer
  eigenen **Entwickleransicht** auf F3.
- **Auto-Pause** bei wichtigen Ereignissen (Tod, Hochwasser, Raubtier) ist je Ereignisart einstellbar, standardmäßig aus.
- **Hauptmenü und Spielstände** gehören zum Plan: Neue Welt mit Seed, Speichern, Laden, Einstellungen. Speichern
  braucht ein eigenes Speicherformat im Sim-Kern (eigene ADR, Test „speichern, laden, gleich weiterlaufen“).
- **Maß 1920 × 1080**, skaliert mit (`content_scale_mode = canvas_items`), Größe der Oberfläche zusätzlich einstellbar.
- **Dorfleiste** ist einklappbar, nach der Ankunft offen; eingeklappt bleiben die Warnsymbole sichtbar.
- **Technik:** GUI als eigene Szenen unter `game/ui/`. Der Werkzeugzustand (Werkzeug, Bauteil, Material,
  Dringlichkeit, Pflanze) wandert aus dem `Observer` in ein eigenes `ToolState`, das Knöpfe und Tasten gleich bedienen.
  `sim/` bleibt frei von Godot.

## Reihenfolge

1. Grundgerüst (Theme, obere Leiste, Hilfe statt Tastenzeile, Esc-Stufen, kleines Pausemenü), erst nach dem Merge
   des Dächer-Branchs. 2. Werkzeugleiste mit `ToolState`. 3. Infofenster neu. 4. Dorfleiste. 5. Meldungen, Chronik,
   Statistik. 6. Hauptmenü, Spielstände, Einstellungen. Das Speicherformat kann parallel zu 1–5 entstehen.
