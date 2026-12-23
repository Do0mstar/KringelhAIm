# Kringelheim – Hinweise für Claude

- Sprache mit dem Nutzer: Deutsch. Code-Bezeichner Englisch, Kommentare Deutsch.
- `sim/` darf niemals Godot referenzieren. Zufall nur über `SimRandom`. Neue Systeme holen ihren Strom mit
  `SimRandom.Derive(seed, salz)`: Ein zusätzlicher `Fork` verschiebt alle späteren Zufallsfolgen.
- Neue Regeln als `ISimSystem` mit Test in `sim/Kringelheim.Sim.Tests`.
- Prüfen: `dotnet build Kringelheim.sln`, `dotnet test sim/Kringelheim.Sim.Tests` und `dotnet test game/Kringelheim.Game.Tests`.
- Godot 4.4 .NET: `C:\Users\leoni\Desktop\Godot_v4.4-stable_mono_win64\Godot_v4.4-stable_mono_win64_console.exe`.
  In der Linux-Cloud macht `tools/godot-bild.sh <ordner> --nah` ein Probebild (OpenGL statt Vulkan).
- Neue ADR: Nummer erst direkt vor dem Anlegen aus `origin/main` (`git fetch`, `docs/adr/`) nehmen. Parallele Threads
  hatten sonst schon dieselbe Nummer vergeben (0011/0012).
- Tasten: F5–F8 gehören dem Godot-Editor (F8 stoppt das laufende Spiel). Spielfunktionen nicht darauf legen.
- Verhalten: Lebewesen reagieren nur auf Wahrgenommenes/Gelerntes, Erinnerungen dürfen falsch sein, Scheitern muss
  nachvollziehbar sein (ADR 0020). Entscheidungen lesen nur `Perception` und Gedächtnis, nie direkt die Welt.
- Fachbegriffe stehen in `CONTEXT.md` (Feld, Schicht, Bewohner, Bauplan, Architekt …), Entscheidungen in `docs/adr/`.
  Im Code: Feld = `HexCoord` im `TerrainGrid`, Schicht = `Layer`, Bauplatz = `BuildSite`, Bauzelle = Zelle im `BuildSite`,
  Förmling = `Foermling`, Stapel = `Stack`, Lager = `Storage`, Spielfigur = `Player`, Bekanntes Gebiet = `Known`,
  Chronik = `Chronicle`, Ankunft = `Arrival`, Acker = `FarmPlot`, Saatgut = `GoodsCatalog.SeedOf`, Bauplan = `BuildPlan`, Baumaterial = `BuildMaterial`, Sammelziel = `GatherGoal`, Bauraum = `FormPlot`, Block = `FormBlock`, Formraster = `FormGrid`, Gebäudetyp = `BuildingType`, Bauregel = `RuleResult` aus `BuildingType.Check`, Feuer = `Fire` im `FireSystem`, Rezept = `Recipe`, Platz = `Spot`, frei Gebautes = `CraftSite`, Sitzplatz am Feuer = `FireSeats`, Blick = `Gaze`, Bildblase = `Picture`.
- Spiel starten, Startschalter, Bilder und Bildrate prüfen: `docs/bildpruefung.md` (Skript `tools/bildpruefung/pruefen.ps1`).
  Nach jeder Grafikänderung vorher und nachher messen (`--messen`) und die Bildrate im Bericht nennen.
  Neue Schalter in `game/src/Switches.cs` und in der Tabelle dort eintragen.
- Modelle nur CC0, Quelle und Lizenz je Datei in `game/assets/models/QUELLEN.md`.
- Ein Branch je Thema. Doku, Tests, Bugfixes und Leistung gleich mergen, wenn die CI grün ist; Gameplay erst nach
  Adrians Test-OK. Fertig ist ein Thema erst auf `main`: Ein PR in einen anderen Branch zählt nicht als gemergt.
  Während ein Gameplay-Test aussteht, mit dem nächsten Schritt weitermachen. Ausnahme neue Bedienung (Werkzeug,
  Baumodus, Steuerung): Adrian testet sie zuerst, erst danach darauf aufbauen (Entscheidung 22.12.2026).
  Neue Spielmechanik nur technisch prüfen (Build, Tests, startet, löst aus, kein Absturz) und dann Adrian hinstellen. Wie
  sie sich spielt, beurteilt er; keine langen Probeläufe oder Fensterserien vorher (Adrian, 23.12.2026).
  Vor der Arbeit an einem Bereich nachsehen, ob ein anderer Thread dort einen ungemergten Branch hat (`git fetch`, `git branch -r --no-merged origin/main`).
- Code-Aufgaben macht entweder die Cloud oder der PC; vor Beginn festlegen, wer.
- Ereignis-Log: `World.Log` nach Thema (`LogTopic`), Dateien rollend in `%APPDATA%\Godot\app_userdata\Kringelheim\logs`,
  im Runner `lauf … --log <ordner>`. Beim Untersuchen von Balance oder Fehlern zuerst dort nachsehen. Neue Ereignisse
  nur hinter `Log.On(thema)` formatieren.
- Zeit: Tagesbedürfnisse in Kalendertagen (15 je Jahreszeit), Wachstum/Alter/Fortpflanzung in Lebenstagen
  (`Calendar.LifeScale`, 40 je Jahr). Neue Raten passend einordnen.
- Sechseck-Raster: Spitze oben, axial (Q, R), gespeichert im odd-r-Versatz; Nachbarmitten liegen 1 auseinander.
- Das Git-Repo ist SHA-256 (wie das GitHub-Repo). `Directory.Build.props` schaltet deshalb die Git-Auswertung von MSBuild ab.
- Balancing und Leistung messen statt schätzen: `tools/Kringelheim.Runner` (`lauf`, `leistung`, `wasser` für Hochwasser, `durst` für Trinken, `lichtung` und `feuerstelle` für M1), Budget in `docs/leistung.md`.
  Nach Änderungen an Tieren, Pflanzen oder Wasser `lauf` vorher und nachher vergleichen.
- Offene Punkte stehen in `docs/offene-punkte.md`: Neues dort eintragen, Erledigtes streichen.
- Entscheidungen gebündelt umsetzen: Erst wenn ein Thema in ADR/`CONTEXT.md` abgeschlossen ist, größer bauen.
  Fehlt eine Grundgröße (Maßstab, Einheit, Raster), zuerst nachfragen und als ADR festhalten.
