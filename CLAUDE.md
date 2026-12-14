# Kringelheim – Hinweise für Claude

- Sprache mit dem Nutzer: Deutsch. Code-Bezeichner Englisch, Kommentare Deutsch.
- `sim/` darf niemals Godot referenzieren. Zufall nur über `SimRandom`.
- Neue Regeln als `ISimSystem` mit Test in `sim/Kringelheim.Sim.Tests`.
- Prüfen: `dotnet build Kringelheim.sln` und `dotnet test sim/Kringelheim.Sim.Tests`.
- Godot 4.4 .NET: `C:\Users\leoni\Desktop\Godot_v4.4-stable_mono_win64\Godot_v4.4-stable_mono_win64_console.exe`.
  Bild prüfen: im Ordner `game/` mit `--path . --write-movie <ordner>/f.png --quit-after 20 --resolution 1280x720`.
- Neue ADR: Nummer erst direkt vor dem Anlegen aus `origin/main` (`git fetch`, `docs/adr/`) nehmen. Parallele Threads
  hatten sonst schon dieselbe Nummer vergeben (0011/0012).
- Tasten: F5–F8 gehören dem Godot-Editor (F8 stoppt das laufende Spiel). Spielfunktionen nicht darauf legen.
- Fachbegriffe stehen in `CONTEXT.md` (Feld, Schicht, Bewohner, Bauplan, Architekt …), Entscheidungen in `docs/adr/`.
  Im Code: Feld = `HexCoord` im `TerrainGrid`, Schicht = `Layer`, Bauplatz = `BuildSite`, Bauzelle = Zelle im `BuildSite`,
  Förmling = `Foermling`, Stapel = `Stack`, Lager = `Storage`, Spielfigur = `Player`, Bekanntes Gebiet = `Known`,
  Chronik = `Chronicle`, Ankunft = `Arrival`, Acker = `FarmPlot`, Saatgut = `GoodsCatalog.SeedOf`, Bauplan = `BuildPlan`, Baumaterial = `BuildMaterial`.
- Spiel starten: `Boot.tscn` baut die Welt (2 Jahre Vorlauf). Für Bildprüfungen `res://scenes/Main.tscn` direkt starten
  (8 Tage Vorlauf), `-- --nah` zoomt auf das Dorf, `-- --aecker` legt Probeäcker an, `-- --bauen` plant ein Haus (`-- --bautage=N` baut N Tage daran, `-- --haus` zeigt es, `-- --ohne-schnitt` zeigt Dächer ohne Schnitt-Ansicht), `-- --boote` plant ein Boot am nächsten Ufer,
  `-- --uhr=H` startet zur Stunde H, `-- --nebel` zeigt den Bodennebel voll, `-- --fps` blendet die Bildrate ein,
  `-- --log=aus` schaltet das Ereignis-Log ab, `-- --zuschauer` startet den Zuschauer-Zugang (sonst F9, siehe `docs/zuschauer.md`).
  Bildprüfung Grafik: `-- --tierschau` (jede Tierart als Grundform und Modell neben der Spielfigur), `-- --tag=N` (N Tage
  mehr Vorlauf: 30 = Herbst, 45 = Winter), `-- --alles-sichtbar` (kein Nebel des Unbekannten), `-- --ohne-schnitt`,
  `-- --ohne-baeume`, `-- --tempo=X`, `-- --dachprobe` (Häuser mit L-, T-, U-Grundriss und Innenhof), `-- --wandprobe` (ein Haus mit allen Wandstößen),
  dazu `--haus-nr=N` (Kamera beim N-ten Haus, H springt weiter) und `--ohne-dach`. Modelle: `game/assets/models/QUELLEN.md` (nur CC0).
  Leistung der Darstellung messen: `-- --messen=10` (optional `--zoom=60`, `--ohne-modelle`, `--messbild=<png>`), siehe `docs/leistung.md`.
- Ereignis-Log: `World.Log` nach Thema (`LogTopic`), Dateien rollend in `%APPDATA%\Godot\app_userdata\Kringelheim\logs`,
  im Runner `lauf … --log <ordner>`. Beim Untersuchen von Balance oder Fehlern zuerst dort nachsehen. Neue Ereignisse
  nur hinter `Log.On(thema)` formatieren.
- Zeit: Tagesbedürfnisse in Kalendertagen (15 je Jahreszeit), Wachstum/Alter/Fortpflanzung in Lebenstagen
  (`Calendar.LifeScale`, 40 je Jahr). Neue Raten passend einordnen.
- Sechseck-Raster: Spitze oben, axial (Q, R), gespeichert im odd-r-Versatz; Nachbarmitten liegen 1 auseinander.
- Das Git-Repo ist SHA-256 (wie das GitHub-Repo). `Directory.Build.props` schaltet deshalb die Git-Auswertung von MSBuild ab.
- Balancing und Leistung messen statt schätzen: `tools/Kringelheim.Runner` (`lauf`, `leistung`, `wasser` für Hochwasser), Budget in `docs/leistung.md`.
  Nach Änderungen an Tieren, Pflanzen oder Wasser `lauf` vorher und nachher vergleichen.
- Offene Punkte stehen in `docs/offene-punkte.md`: Neues dort eintragen, Erledigtes streichen.
- Entscheidungen gebündelt umsetzen: Erst wenn ein Thema in ADR/`CONTEXT.md` abgeschlossen ist, größer bauen.
  Fehlt eine Grundgröße (Maßstab, Einheit, Raster), zuerst nachfragen und als ADR festhalten.
