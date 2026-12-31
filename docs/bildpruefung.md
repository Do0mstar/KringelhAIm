# Bildprüfung und Bildrate

## Prüflauf

```powershell
$env:KRINGELHEIM_GODOT = "C:\Pfad\zu\Godot_v4.4-stable_mono_win64_console.exe"
powershell -ExecutionPolicy Bypass -File tools\bildpruefung\pruefen.ps1 -Name nachher-nah -Schalter "--nah --uhr=12 --ohne-hud"
```

Das Skript baut, startet `Main.tscn` in einem Fenster (1280×720, ohne VSync), misst nach 3 s Anlauf 5 s lang und speichert
das letzte Bild. Ergebnis: `<Name>.png`, `<Name>.log` und eine Zeile in `messung.csv`, ohne `-Ausgabe` in
`screenshots\pruefung` neben dem Repo. Unter 60 FPS (`-MinFps`) warnt es und endet mit Rückgabewert 2.

Weitere Parameter: `-Sekunden`, `-Aufloesung`, `-Importieren` (nach neuen Assets nötig), `-OhneBauen`, `-Godot`.

Bei einer Grafikänderung vorher und nachher mit denselben Schaltern messen, nah (`--nah`) und weit (ohne). Das Fenster
muss sichtbar bleiben. Nur Werte vergleichen, die direkt nacheinander gemessen sind: Läuft nebenbei etwas auf der
Grafikkarte (z. B. Godot selbst), halbiert sich die Bildrate leicht (am 14.12.2026: 157 statt 325 FPS bei gleichem Stand).
Für den Stand vorher notfalls einen älteren Commit in einem `git worktree` mitmessen. Vergleichswerte: [leistung.md](leistung.md).

**Funktionsprüfungen ohne Fenster** (23.12.2026, Adrian sitzt oft am PC): Abläufe mit gespielter Maus laufen auch mit
`--headless` (Physik, Maus und Knöpfe gehen, nur kein Bild): Godot-Konsolen-Exe mit
`--headless --path game res://scenes/Main.tscn -- --log=aus --messen=<s> --lichtung --bauphysik=<ablauf>:99` starten und
die `MESSUNG-BAU`-Zeilen im Log lesen. Mehrere Fälle so prüfen, keine Fensterserie. Fenster nur am Ende für ein bis
zwei Bilder und die Bildrate, in einem Lauf. Neue Bedienung: kurz prüfen, ein bis zwei Bilder, dann testet Adrian;
die gründlichen Läufe erst danach. Vorher einmal `--headless --path game --import`, wenn der Ordner neu ist.

**Vergleichsmessungen alter Stände** (vorher/nachher) nur in einem eigenen Worktree, nie in dem Ordner, in dem Adrian
testet: Dort blieb am 22.12.2026 nach einer Messung die DLL des alten Stands liegen, und ein normales `dotnet build`
hielt sie für aktuell. Am Ende jeder Arbeit im Testordner `dotnet build Kringelheim.sln --no-incremental` und den
Spielerweg einmal ohne Prüfschalter gehen (nur `--lichtung` o. ä., Knöpfe wie ein Spieler).

## Startschalter

Hinter `--` an `Main.tscn` (8 Tage Vorlauf) oder `Boot.tscn` (Ladebildschirm, 2 Jahre Vorlauf) anhängen. Die Liste steht in
`game/src/Switches.cs`; unbekannte oder falsch benutzte Schalter melden sich beim Start in der Konsole und in der Entwickleransicht (F3).

| Schalter | Wirkung |
|---|---|
| **Welt und Vorlauf** | |
| `--uhr=H` | Start zur Stunde H (Standard 9) |
| `--tag=N` | N Tage mehr Vorlauf: 30 = Herbst, 45 = Winter |
| `--schnell` | über den Ladebildschirm nur 8 Tage statt 2 Jahre Vorlauf |
| `--vorlauf-rechnen` | die 2 Jahre Vorlauf rechnen, auch wenn der exportierten Datei eine fertige Startwelt beiliegt (im Editor liegt keine bei) |
| `--beobachter` | ohne Ankunft: nur die Welt, keine Förmlinge |
| `--alles-sichtbar` | kein Nebel des Unbekannten |
| `--tempo=X` | Start mit Tempo X |
| `--laden=neuester`, `=<datei>` | lädt einen Spielstand statt eine Welt zu bauen (ADR 0031) |
| `--bauphysik=speichern:99` | mit `--lichtung`: baut aus allen Sorten, speichert, lädt und vergleicht (`MESSUNG-SPEICHERN`); `:datei` legt einen Spielstand an, `:wechsel` lädt ihn im Spiel, `:laub` nimmt stattdessen ein gestreutes Dach und Bett |
| `--log=aus` | kein Ereignis-Log |
| **Probeaufbauten** | |
| `--aecker` | zehn Probeäcker am Lager |
| `--bauen` | geplantes kleines Haus am Lager, Dach entsteht automatisch |
| `--bautage=N` | so lange wird daran gebaut (Standard 1,5; ab 2 liegt Holz bereit, nach etwa 9 Tagen fertig) |
| `--boote` | Boot am nächsten Ufer, Kamera darauf |
| `--haus` | sechs fertige Probehäuser, Kamera beim ersten; mit `--bauen` beim geplanten |
| `--dachprobe` | Häuser mit L-, T-, U-Grundriss und Innenhof |
| `--wandprobe` | ein Haus mit allen Wandstößen |
| `--haus-nr=N` | Kamera beim N-ten Haus (Taste H springt weiter) |
| `--tierschau` | jede Tierart als Grundform und als Modell |
| `--lichtung` | Teststand „Lichtung“ (M1) statt der Insel: Waldlichtung mit Teich, Spielfigur, ein Förmling, der Äste und Feldsteine ins Lager sammelt; ohne Vorlauf, `--tag=N` lässt N Tage sammeln |
| `--runde` | Teststand „Runde am Feuer“ (Plan Beziehungen, Schritt 1): die Lichtung um 17 Uhr mit fünf Förmlingen von fester Persönlichkeit und brennendem Feuer; `--uhr=20` lässt sie bis dahin laufen |
| `--ohne-tiere` | mit `--lichtung`: ohne die Wildschweine, Hasen und Enten, die sonst zum Fangen herumlaufen |
| `--feuerstelle` | nur mit `--lichtung`: Feuerstelle neben dem Lager, wie frei gebaut (Steinkreis, drei Stöcke); abends zünden die Förmlinge sie an; wählt das Feuerstellenfeld an (Feuer-Panel und Feuerzustand im Infofenster) |
| `--kochen` | nur mit `--lichtung --feuerstelle`: 10 Fisch im Lager, das Feuer brennt von Anfang an; die Spielfigur geht hin und legt 5 zum Braten ans Feuer (M1 Schritt 5) |
| `--stern=gefuehl\|vermutung\|liste` | die Runde am Feuer mit vorgegebenen Beziehungen (Vergleichsprofile aus dem Beziehungsstern), dazu `--auswahl=foermling` (Stern oder Liste) oder `--auswahl=tier` (Liste der Spielfigur) |
| `--gespraech` | die Runde am Feuer in dem Moment, in dem zwei miteinander reden, mit dem Thema in der Bildblase |
| `--toepferei` | nur mit `--lichtung`: Lehmplatz am Teich (rotbraunes Ufer), Töpfertisch und Feuerstelle neben dem Lager, 60 Äste im Lager; mit `--tag=N` stechen, formen, brennen und füllen die Förmlinge N Tage lang Schalen |
| `--treffpunkt` | nur mit `--lichtung --feuerstelle`: Das Feuer wird im Vorlauf aus dem Lager versorgt (Teststand füllt notfalls Äste nach), damit es abends brennt und die Förmlinge sich daran treffen (M1 Schritt 6); dazu `--auswahl=foermling` |
| `--glut` | nur mit `--treffpunkt`: in den letzten 5 Stunden des Vorlaufs kein Nachlegen mehr, damit das Feuer beim Start nur noch glüht |
| `--bauphysik=frei` | mit `--lichtung`: startet gleich im Baumodus, ohne gespielten Ablauf, zum Testen von Hand |
| `--bauphysik=kamera:N`, `=klick:N` | mit `--lichtung`: Kamera im Baumodus (drehen, zoomen, verschieben mit Teil in der Hand; 1 flach, 2 steil) und Stecken/Binden mit kurzem Rechtsklick (1 Vorschau eingraben, 2 Vorschau binden, 3 fertig); Messwerte als `MESSUNG-KAMERA` und `MESSUNG-KLICK` im Log |
| `--bauphysik=geruest:N`, `=wackel:N`, `=schraeg:N` | mit `--lichtung`: Versuch „Schlafplatz“ mit gespielter Maus bis Schritt N; Teile kommen aus dem Baukasten. geruest: 1 Baukasten, 2 Ast mit Leertaste eingegraben (Tiefe angezeigt), 3–4 zwei Äste stecken 30 cm, 5 First über den Gabeln, 6 gesenkt, 7 aufgelegt (danach 10 s Ruhe gemessen), 8–11 vier Äste angelehnt, 12 nach 30 s, 13 Stock unter dem First, 14 Sicht mit Q gedreht, 15 Ast herausgezogen, 16 nach dem Einsturz. wackel: dasselbe 10 cm tief, bis 12. schraeg: Leertaste ohne Teil (keine Pause), waagrecht (Hinweis), schräg eingraben, mit der Maus ausrichten, Tiefe nachstellen, mit dem Rad heraus. Ohne Fenster prüfen (siehe oben), für ein Bild bis 7 etwa `-Sekunden 115` |
| `--bauphysik=ring:N`, `=stock:N`, `=stapel:N`, `=gewicht:N` | mit `--lichtung`: Versuch „Bauen mit Physik“ mit gespielter Maus bis Schritt N (Schritte stehen als `MESSUNG-BAU schritt` im Log). ring: 1 Anfang, 2–9 acht Steine, 10–13 vier Stöcke über den Ring gehoben, 14 Feuerstelle erkannt. stock: 1 am Ende gepackt, 2 hängt (danach mit Umschalt+Rad gedreht), 3 langsam gezogen, 4 mitten im schnellen Zug (eingefroren), 5 ausgependelt. stapel: 1–2 Steine, 3 dritter Stein mit dem Mausrad über den Stapel gehoben (Höhe angezeigt), 4 abgelegt, 5 nach 30 s, 6 nach dem Durchrammen. gewicht: großer und kleiner Stein im Vergleich. Messwerte als `MESSUNG-BAU` im Log; mit `-Sekunden 40` bis `65` messen, damit der Ablauf durchläuft |
| `--bauphysik=quer:N`, `=quer:N:0\|1\|2` | mit `--lichtung`: Querverbindung mit gespielter Maus aus drei Blickwinkeln (1 Anfang eingerastet, 2 Ende eingerastet und waagrecht, 3 Ast in zwei Gabeln, 4 Strebe zum Boden, 5 zu kurzer Stock, 6 fertig gesetzt); Messwerte als `MESSUNG-QUER` im Log. In allen anderen Abläufen ist die Hand frei wie mit Umschalt. Vierter Teil bei allen Abläufen (`=quer:4:0:ufer`): baut am nächsten Lehmufer (`ufer`), unter einem Hang (`huegel`) oder am Töpfertisch (`tisch`); geht auch ohne `--lichtung` auf der Insel |
| `--bauphysik=querfehler:99` | mit `--lichtung`: stellt die Funde aus dem Code-Review vom 28.12.2026 nach (Rechtsklick beim Einrasten, Strg+Z nach dem Umbauen, Balken von Hand in Gabeln, herausgezogener Ast zurück, alter Platz besetzt, Pause, Weiterbauen); je Fall eine Zeile `MESSUNG-QUERFEHLER … gut` oder `FEHLER` im Log |
| `--bauphysik=rad:N` | mit `--lichtung`: Mausrad mit Teil in der Hand (heben, senken, Tiefe), rechte Taste + Rad (zoomt, löst keinen Klick aus), leere Hand, einrasten und Vorschau; 1 hält mit angehobenem Ast und Höhenanzeige an; Messwerte als `MESSUNG-RAD` |
| `--bauphysik=streuen:N`, `=streuen:N:krumm` | mit `--lichtung`: Laub mit dem Pinsel streuen, mit gespielter Maus: 1 beim Decken, 2 fertiges Dach, 3 dünn gestreut, 4 Bett am Boden, 5 nach dem Sturm; dazwischen Lücke, Strg+Z, Regen, Wegnehmen, Sicht mit Pinsel; `krumm` mit losen, krummen Ästen als Sparren; Messwerte als `MESSUNG-STREUEN` |
| `--bauphysik=schaukel:99:<startwert>` | mit `--lichtung`: Gerüst aus vier Pfosten, zwei Balken und Querhölzern, je Holz ein Stoß; `MESSUNG-SCHAUKEL` sagt, was 3 s nach jedem Stoß und 11 s nach dem letzten noch pendelt (soll am Ende: 0 m/s, alles schläft), danach Last mit 150 und 600 N; Laufzeit `--messen=58` |
| `--bauphysik=bruecke:99:<startwert>` | mit `--lichtung`: Brücke aus vier Pfosten, zwei Balken und Querhölzern, dann vier Streben, je ein Stoß (soll: 0 cm); löst ein Querholz und legt Steine auf, bis ein Balken bricht. `bruecke:99:alt` rechnet mit den Federn von früher (auch bei anderen Abläufen: `<ablauf>:99:alt`), `ohnespann` dazu ohne Nachspannen. 2 Farben, 3 überlastet; Laufzeit `--messen=45` |
| `--bauphysik=ueber:N` | mit `--lichtung`: Brücke von Ufer zu Ufer, vergleicht die Auslastung in Baumodus und Welt, dann geht die Spielfigur hinüber. `ueber:N:duenn` bricht unter ihr, `ueber:N:duenn-offen` bei offenem Baumodus. 1 gebaut, 2 auf der Brücke oder gebrochen, 3 am Ufer, 4 wieder geöffnet, 5 gespeichert; Laufzeit `--messen=58` |
| `--bauphysik=sturm:N` | mit `--lichtung`: Laubdach auf 5,6 cm dicken Pfosten in der Windprobe, `:streben` mit zwei Streben, `:dick` mit 10 cm. `:welt` (auch `welt-streben`) setzt stattdessen im laufenden Spiel neun Stunden Sturm ins Feld, `-stufen` dazu steigert ihn. 1 gebaut, 2 überlastet oder gebrochen, 3 vorbei, 4 wieder geöffnet; Laufzeit `--messen=75` |
| `--bauphysik=erkennen:N` | mit `--lichtung` (ADR 0026): 1 fast eine Feuerstelle, 2 alles liegt (Steinkreis, Bett unter Dach, Trockengestell), 3 erkannt, 4 „Fertig“, 5 wieder geöffnet, 6 wieder fertig; läuft auch ohne Fenster |
| `--bauphysik=dorf:N`, `=dorf:feuer\|fisch\|bett\|schmuck` | mit `--lichtung`: wie `erkennen` bis 4, dann benutzen es die Förmlinge; mit Namen hält der Ablauf (und die Zeit) an, sobald das Feuer brennt, Fisch hängt oder jemand im Bett liegt; am besten `--uhr=16 --tempo=20` |
| `--bauphysik=gehege:N` | mit `--lichtung` (ADR 0026): 1 Zaun mit Lücke (Hinweis), 2 geschlossen und erkannt, 3 „Fertig“, 4 ein Förmling führt ein Tier, 5 Tier im Gehege, 6 versorgt; am besten `--uhr=7 --tempo=20` |
| `--bauphysik=steg:N` | mit `--lichtung` (ADR 0027): 1 Steg bis in die Teichmitte gebaut, 2 Spielfigur unterwegs darauf, 3 am Ende, 4 zurück an Land, 5 ein Förmling angelt; am besten mit `--uhr=8 --tempo=4` |
| `--bauphysik=oben:N` | mit `--lichtung` (ADR 0027): 1 Boden auf Pfosten mit Laub ohne Rampe (Hinweis), 2 mit Rampe erkannt und übernommen, 3 ein Förmling geht hinauf, 4 er schläft oben; am besten mit `--uhr=20` |
| `--bauphysik=groesse:5` | mit `--lichtung`: alte und neue Größe der Förmlinge neben der Hütte, einer geduckt unterm Dach, einer in einer engen Lücke |
| `--koerpergroesse=M` | Größe der Förmlinge in Metern (Standard 0,8), zum Vergleichen |
| `--vorschau` | laufendes Ziehen im Bau-Modus neben der Spielfigur |
| `--werkzeug=lager\|acker\|boot\|basteln\|bauen` | startet in diesem Werkzeug, die Werkzeugleiste zeigt seine Unterleiste |
| `--auswahl=tier\|foermling\|feld` | wählt beim Start die Spielfigur, den ersten anderen Förmling bzw. das Feld der Spielfigur, das Infofenster rechts zeigt es |
| **Kamera und Darstellung** | |
| `--nah` | Kamera nah am Dorf (Bildhöhe 9 statt 28) |
| `--zoom=S` | Bildhöhe S in Feldbreiten, hat Vorrang vor `--nah` |
| `--ohne-hud` | alle Anzeigen aus, für freie Prüfbilder |
| `--fenster=hilfe`, `--fenster=pause` | Hilfe-Fenster bzw. Pausemenü beim Start offen |
| `--fps` | Entwickleransicht beim Start offen: Bildrate, Seed, Tick, Tempo, alle Zahlen, Populationskurven (Taste F3, C wechselt die Kurven) |
| `--nebel` | Bodennebel voll |
| `--ohne-schnitt` | Schnitt-Ansicht aus (Taste X) |
| `--ohne-baeume`, `--ohne-dach` | Bäume bzw. Dächer weglassen |
| `--ohne-modelle` | Grundformen statt der CC0-Modelle |
| `--orte=<art>` | ein Tier der Art mit vielen gemerkten Orten wählen, ihm folgen und seine Orte zeigen (Taste O) |
| `--geruch=<art>` | nächstes Tier der Art wählen, ihm folgen und das Geruchsfeld seiner Art zeigen (Taste R; Umschalt+R schaltet durch alle Arten, Mensch, Aas) |
| `--revier=<art>` | nächstes Tier der Art wählen, ihm folgen und die Reviermarken seiner Art zeigen (violett; Umschalt+R schaltet nach den Gerüchen durch die Reviermarken, ADR 0022) |
| `--sichtkegel=<art>` | nächstes Tier der Art wählen, ihm folgen und seinen Sichtkegel zeigen (Taste V für das gewählte Tier) |
| **Messung** | |
| `--messen=N` | N Sekunden messen, Ergebnis als Zeile `MESSUNG …`, dann beenden |
| `--messbild=<png>` | dabei das letzte Bild speichern; ohne `--messen` mit `--bauphysik=…:N`: Bild, sobald der Ablauf anhält, dann Ende |
| **Zuschauer** (siehe [zuschauer.md](zuschauer.md)) | |
| `--zuschauer` | Zuschauer-Zugang starten (Taste F9) |
| `--zuschauer-port=P` | anderer Port dafür |
