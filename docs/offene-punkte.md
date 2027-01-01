# Offene Punkte

Neues hier eintragen, Erledigtes streichen. Stand: 24.12.2026.

Feedback der Testsession vom 06.12.2026: siehe [feedback-testsession-2026-12-06.md](feedback-testsession-2026-12-06.md). Erledigt: Bauen per Ziehen mit Vorschau, FPS-Anzeige (F3). Hochwasser (ADR 0013), Decken automatisch (ADR 0016). Offen: Flüsse, Pfützen-Krankheit.

## Beziehungen zwischen Förmlingen (23.12.2026)

Plan in dreizehn Schritten: [plan-beziehungen.md](plan-beziehungen.md), Beginn nach den eigenen Schlafplätzen. Dabei im Code gefunden, noch
nicht behoben:
- Förmlinge sehen rundum, nachts so weit wie am Tag und durch Deckung und Wände, hören aber nichts (`ViewOf`). Plan Schritt 2.4.
  Für das Miterleben von Begegnungen zählen Blick, Licht, Deckung und Wände schon (`CreatureSystem.Miterleben.cs`).
- Erlebnisse entstehen beim Essen am Feuer, beim Arbeiten und beim Reden. Geschenk, Streit, Versprechen und gezeigtes Können
  kennt die Rechnung schon, im Spiel löst sie noch nichts aus.
- Reden (Schritt 3) im Runner `gespraeche` über 60 Tage, je 6 Welten: Mit 5 Gästen am Feuer haben sich 20 bis 47 % der
  Richtungen gern (Zuneigung ab 60), mit 12 Gästen 24 bis 36 %. Kaum jemand mag einen anderen nicht (meist 0 bis 3 %),
  weil ein danebengegangenes Gespräch bis Schritt 8 ohne Folgen bleibt. Mit dem Sticheln neu messen.
- Die Spielfigur wird angesprochen, spricht aber selbst niemanden an; dafür fehlt noch eine Bedienung.
- Gesellige Förmlinge kennen beim Umherziehen den Standort aller anderen (`WanderNearVillage`), gegen ADR 0020. Plan Schritt 4.6.

## Gebäude nach Bauregeln (ADR 0023) und Spielvision (21.12.2026)

**Neue Richtung (Adrian, 22.12.2026):** Frei basteln mit gegriffenen Teilen und Physik statt Formraster, das Spiel
gibt nur Plätze mit einer Aufgabe vor (Feuerstelle, Schlafplatz, Mahlstein), die Konstruktion drumherum ist frei. Plan und offene Fragen: [plan-freies-basteln.md](plan-freies-basteln.md). Der Bauversuch
ist seit 24.12.2026 auf `main`, ADR 0023 und 0025 sind durch [ADR 0026](adr/0026-frei-gebautes-erkennen.md) abgelöst.

Entschieden, noch nicht gebaut. Rahmen ist die [Spielvision](spielvision.md): ein eigener Förmling, Steinzeit, zuerst
Meilenstein 1 „Das erste Lagerfeuer“. Die Spielfigur plant Gebäude und Warenketten, andere helfen freiwillig (21.12.2026). Offen: wie das 0,5-m-Blockraster auf eine Sechseck-Grundstücksform gelegt wird; Blockgewichte je Material;
Vorkommen im Weltbau und ihre Modelle (CC0). Das alte freie Bauen (ADR 0008/0010) bleibt bis dahin hinter einem
Startschalter.

**M1 Schritt 1, Teststand „Lichtung“ (21.12.2026, Branch `claude/m1-lichtung`):** Güter Äste und Feldstein, Sammelziele
(`GatherGoal`), Schalter `--lichtung`, Runner `lichtung`. Offen:
- Feldsteine haben noch kein Vorkommen mit Menge (ADR 0023): Jedes ebene, trockene Feld und jedes Feld am Wasser ist
  eine unerschöpfliche Fundstelle, im Gelände ist nichts zu sehen. Äste kommen aus jedem Gehölz ab Dichte 0,2, also
  auch aus Beerensträuchern (wie Holz).
- Sammelziele kann man im Spiel noch nicht setzen; nur der Teststand legt sie an. Die Spielfigur sammelt nicht von selbst.
- Stapel sind im Bild klein (Äste und Feldsteine im Lager kaum zu erkennen).
- Auf der Lichtung (feste Jahreszeit Sommer) zeigt die Kopfzeile immer „Sommer, Tag 8“, die Chronik „Frühling T1“.

**Altes Lagerfeuer archiviert (24.12.2026, Adrian: „nicht löschen sondern archivieren“):** Werkzeug Formen, Bauraum,
Bauregeln und Gebäudetyp Feuerstelle liegen samt ihren offenen Punkten in [archiv/altes-lagerfeuer](../archiv/altes-lagerfeuer/README.md).

**Versuch „Bauen mit Physik“ (22.12.2026, Branch `claude/m1-bauen-physik`, Adrian: „das zweite Grid bockt nicht“, Teile
greifen, ziehen, fallen lassen):** Der Knopf Feuerstelle startet nach dem Hex-Platzieren statt des Formrasters einen
Versuch: helle Arbeitsfläche ohne Raster, Brett mit 8 Steinen und 6 Stöcken, Greifen mit der linken Maustaste
(Teil unter der Maus leuchtet gelb, gehaltenes orange), Landefleck, Rad dreht, Umschalt+Rad kippt, Loslassen behält den
Schwung (Werfen geht), Staub beim Aufprall, Zielanzeige links, „Anzünden“ setzt die vorhandene Flamme mit Licht auf die
Stöcke, „Neu anfangen“, „Zurück“/Esc. Physik: Jolt (Projekteinstellung), eigener Bereich in Metern 600 m unter der
Welt, 120 Physikschritte je Sekunde nur während des Versuchs, läuft in Echtzeit unabhängig von Tempo und Pause.
Nur Schau, die Simulation weiß nichts davon:
- Das Feuer im Versuch ist kein `Fire` im `FireSystem`, die gelegten Steine und Stöcke kosten kein Material aus dem
  Lager, und nach „Zurück“ ist alles weg (keine Speicherung). Die Förmlinge bauen dort keine Feuerstelle.
Offen:
- Adrians Test steht aus: fühlt sich Greifen, Ziehen und Fallenlassen gut an? Erst danach mehr darauf bauen.
- Förmlinge und ihre Beschriftungen laufen durch die Arbeitsfläche (die Simulation läuft weiter).
- Ein Teil hinter einem anderen ist schwer zu greifen; im Ablauf greift das Skript dann direkt das gewünschte.
- Stöcke sind ein Sechskant-Prisma (rollen kurz, bleiben liegen); Steine eine abgeschrägte Kiste mit flacher Unterseite.
- Ob die eingebaute Godot-Physik schlechter stapelt, ist nicht verglichen: Jolt war von Anfang an an und stapelt sauber.

**Greifen mit Gewicht (22.12.2026, nach Adrians Test: „janky Physics“, „dass man das nach oben ziehen muss“):** Teile
werden am Klickpunkt gepackt; eine gedämpfte Feder mit begrenzter Kraft zieht ihn zur Hand (oranges Seil, Kugel = Hand),
die Drehung ist frei, die Schwerkraft wirkt weiter (die Hand trägt 85 %). Ein am Ende gepackter Stock hängt
(gemessen 82–84°), langsam gezogen pendelt er hängend, schnell gezogen liegt er fast waagrecht in Zugrichtung (3–25°)
und schwingt danach nach. Große Steine (81 kg) hängen tiefer (17 cm) und pendeln länger als kleine (50 kg, 12 cm).
Die Höhe stellt sich von selbst knapp über das, was darunter liegt; von Hand: beim Halten das Mausrad (10 cm je Raste, Höhe
in Metern neben dem Teil, Lot). Umschalt+Rad dreht, Strg+Rad kippt (Adrian 22.12.2026: „tauscht das bitte“). Knopf
„Heben: automatisch / von Hand“, im automatischen Modus (Standard seit 24.12.2026) kommt die Radhöhe dazu. Alle Stellgrößen stehen in `Griff` in
`game/src/Observer.Bauphysik.Griff.cs`. Steine: Reibung 0,7 statt 0,85, damit ein Stapel bei hartem Rammen fällt.
Offen:
- Werfen in einen Stapel (3,5 m/s) stößt den obersten Stein nur an; Durchrammen mit gehaltenem Stein wirft ihn herunter.
- Große Steine pendeln nach einem schnellen Zug bis zu 3 s; das kann wackelig wirken.
- Im Ring-Ablauf landete der letzte Stein mehrmals zu weit innen (Ziel trotzdem erfüllt, größte Lücke 132°).

**Versuch Schlafplatz, Schritt 1: Eingraben, Auflegen, Anlehnen (22./23.12.2026, Branch `claude/m1-bauen-haus`):** Knopf
„Schlafplatz“ neben „Feuerstelle“. Statt eines Bretts mit allen Teilen gibt es links einen Baukasten (Adrian 23.12.2026):
je Teilart ein Feld mit Bild des nächsten Teils (Ast, Stock, Stein; bei der Feuerstelle Stein, Stock). Herausziehen nimmt
es in die Hand, wo man im Bild drückt, wird es gepackt (Mitte: hängt waagrecht, nahe einem Ende: hängt herab). Zurück
auf die Tafel gezogen verschwindet es, was außerhalb der Baufläche zur Ruhe kommt, nach 1 s auch. Rad über dem Feld
blättert. Unbegrenzt, höchstens 80 Teile gleichzeitig. Teilarten stehen als Daten in `TeilArten`
(`game/src/Observer.Bauphysik.Baukasten.cs`); Blätter oder Schilf sind ein Eintrag mehr. Ast: 2–2,6 m, leicht gebogen,
oben eine V-Gabel, 0–3 Abgänge, jeder aus festem Startwert anders (hübsch bis sperrig), Kollision aus einem Prisma je
Stück. Eingraben: Ein kurzer Rechtsklick (oder die Leertaste) gräbt das untere Ende des gehaltenen Asts oder Stocks 20 cm ein, wenn es höchstens 40 cm
über dem Boden ist und mindestens 15° tiefer liegt als das obere; die Neigung bleibt. Sonst steht der Grund kurz am Teil
(zu flach, zu hoch, Gabel unten, etwas darunter). Die Leertaste pausiert im Versuch nicht. Steckend: Das Mausrad stellt die
Tiefe nach (5 cm je Raste, ganz hoch: frei), Ziehen mit der Maus richtet das obere Ende aus (die Spitze bleibt im
Loch, höchstens 75° schräg), Umschalt+Rad dreht um die eigene Achse. Der Boden hält bis zu einem Grenzmoment
(1,5 Nm + 4200 Nm/m² · Tiefe²), mehr drückt den Ast schief, über 80° fällt er heraus. Ruht alles, schläft der Bau.
Werte in `Gerüst` (`Observer.Bauphysik.Haus.cs`) und `Kasten`. Nur Darstellung, `sim/` unverändert.
Gemessen ohne Fenster (`--headless`, 23.12.2026): Äste stecken gerade (Neigung 3–5°, nicht verdreht), schräg
eingegraben bleibt die Neigung, steckend lässt er sich mit der Maus ausrichten und bleibt so stehen; ein First in zwei
30 cm tief eingegrabenen Ästen liegt 10 s ohne Bewegung (0,0 cm) auf 2,35 m.
Test 3 (23.12.2026, Adrians Rückmeldung): Biegsamer Ast lässt sich an jedem Glied greifen (vorher nur am ersten), auch mit
der Gabel nach unten eingraben, Biegesteife 60 → 180, gehaltene Bindung reißt erst nach 45 cm statt 15 cm Zug. Abläufe
`--bauphysik=greifen` und `--bauphysik=ziehen` (`ziehen:N:hoch` zieht nach oben). Offen: Nach oben gezogen reißt der Bast
nur wenig später als vorher (85 → 105 cm Handweg), weil der eingegrabene Ast mitkommt, bis die Bindung schnell spannt.

Beschweren (23.12.2026): Liegt ein Teil, das mindestens fünfmal so schwer ist (ein Stein), auf der Oberseite eines
Blätterbündels, trägt es die Windlast des Bündels (die Blätter sind eingeklemmt und geben sie über die Reibung weiter).
So wird das leichte Bündel nicht zwischen Stein und Stange herausgedrückt. Ablauf `--bauphysik=beschweren`: beschwert
auf 30° und flach (Sparren 30 cm auseinander) bleibt es im Sturm liegen, unbeschwert fliegt es davon. Offen: Liegen die
Sparren so weit auseinander, dass das Bündel nur knapp aufliegt (42 cm), drückt der Stein es zwischen ihnen durch; die
Bündel biegen sich nicht. Die Steine im Baukasten wiegen 50 bis 80 kg, das ist für einen Tragestein viel.

Windprobe (23.12.2026, Plan Schlafplatz und Haus, Schritt 2): Knopf „Windprobe“ neben „Regenprobe“. Fünf Stufen von Brise
(3 m/s) bis Sturm (22 m/s), zusammen 16 s, mit Böen, quer durchs Bild von links nach rechts; feine Striche zeigen den Wind.
Jedes Teil spürt Luftwiderstand nach seiner Fläche zum Wind, flach liegende Blätter dazu Auftrieb; lose Bündel fliegen ab
etwa „stürmisch“ davon. Hinter einem anderen Teil weht nur ein Drittel. Danach steht in der Tafel, wie viele Teile
weggeweht, verschoben oder (eingegraben) gekippt sind. Kosten unter 0,1 ms je Physikschritt. Offen: Windschatten nur als
ein Strahl je Glied, Wind dreht sich nicht, ein Stein auf einem Bündel hält es nur, wenn das Bündel sicher aufliegt;
die Beiwerte sind geschätzt (Stellwerte in `Wind`).

Regenprobe (23.12.2026, Plan Schlafplatz und Haus, Schritt 2): Knopf „Regenprobe“ in der Tafel des Schlafplatzes. Tropfen sind
Strahlen von oben; wo einer den Boden erreicht, wird die Stelle dunkel, unter Blättern bleibt sie hell. Nach dem Regen
trocknet der Boden in etwa 8 s. Kosten: etwa 0,25 ms je Physikschritt auf einem Feld. Ablauf `--bauphysik=wetter`. Offen:
Tropfen fallen senkrecht, rinnen nicht ab und tropfen nicht durch; dünne Lücken zwischen Bündeln lassen Regen durch,
auch wo echtes Laub überlappen würde. Keine Bewertung „trocken“.

Blätter (23.12.2026, Plan Schlafplatz und Haus, Schritt 2, erster Teil): Neue Teilart im Baukasten des Schlafplatzes, ein
weiches flaches Bündel von etwa 50 cm aus 28 bis 40 einzelnen Blättern, jedes Bündel anders gefärbt. Leicht (etwa 0,4 kg),
hoher Luftwiderstand (fällt mit höchstens etwa 2,3 m/s), hohe Haftung ohne Abprall, kein Staub beim Landen. Stellwerte in
`Laub`. Ablauf `--bauphysik=blaetter`. Offen: Auf einer einzelnen runden Stange kippt ein Bündel seitlich herunter, erst
auf zwei Sparren bleibt es liegen; das Bündel biegt sich nicht über eine Stange (es ist starr). Regen, Wind, Schilf und die
Anzeigen „trocken“ und „zieht“ fehlen noch.

Biegsame Äste (23.12.2026, Adrian: „mach die ast ruhig biegsam“): Ein Ast besteht aus 3 starren Gliedern
(`Biegen.Parts`), verbunden durch Jolt-Gelenke (Punkt fest, Drehung als Feder mit Dämpfung; Steife `Biegen.Stiffness`
wächst mit r⁴). Alle Glieder teilen den örtlichen Rahmen des Asts, so bleibt er für Greifen, Eingraben, Binden und
Wegnehmen ein Teil; das Netz biegt sich über ein Skelett mit. Stöcke bleiben starr. Kosten mit 40 Ästen: Physik im Mittel
4,8 ms statt 3,2 ms je Schritt, alle schlafen nach 20 s ein. Ablauf `--bauphysik=biegen` (`biegen:N:1` starr). Offen:
Die Grenze von 30° je Stoß greift unter großer Last nicht ganz (bis 35° gemessen); ein quer in die Gabel gelegter,
nicht gebundener Ast rutscht jetzt eher ab.

Neue Kamera (24.12.2026, Adrian nach dem Test: „Zuallererst die Kamera“, „stecken und binden mit rechter maustaste“; Branch
`claude/project-thread-6yp9ie`, wartet auf Adrians Test): Im Baumodus leichte Perspektive (Sichtfeld 28°,
`CameraRig.FieldOfView`), außerhalb weiter parallel. Überall: rechte Maustaste ziehen dreht und neigt (12° bis 85°), mittlere
ziehen verschiebt (der gegriffene Bodenpunkt bleibt unter dem Zeiger), das Rad zoomt zum Zeiger (mit einem Teil in
der Hand hebt und senkt es das Teil, gezoomt wird dann mit rechter Taste + Rad, siehe unten); WASD und Q/E bleiben. Im Baumodus zeigt F oder der Knopf „Ganzer Bau“ den ganzen Bau. Von selbst bewegt sich die
Kamera nie, auch nicht, wenn ein Feld dazukommt. Kurzer Rechtsklick (unter 6 Bildpunkten Weg, zählt beim Loslassen): mit Teil
in der Hand eingraben oder binden, sonst Reihe abbrechen, Bindung lösen, Feld wegnehmen, Lehm weglegen, außerhalb die
Spielfigur schicken. Umschalt+Rechts ziehen kratzt Lehm ab. Büsche und Bäume vor der Fläche werden ausgeblendet, Hügel
durchscheinend gerastert. Abläufe `--bauphysik=kamera` und `=klick`; `=frei` startet ohne Ablauf im Baumodus.
Offen:
- Adrians Test der Bedienung; danach entscheiden, ob die Leertaste als zweite Möglichkeit bleibt.
- Hebt die Automatik ein Teil an, steigt es im Bild vom Zeiger weg (die Hand behält ihren Platz am Boden).
- Ganz flach, zum Horizont hin, bleibt ein Teil hinter dem Zeiger zurück (Tiefe höchstens `Griff.DepthGainMax` = 3).
- Fertige Bauten auf Nachbarfeldern werden nicht ausgeblendet, wenn sie vor der Fläche stehen.
- Pflanzen werfen im Baumodus keine Schatten (sonst 138 statt 350 Bilder je Sekunde); im Hintergrund fehlen sie dadurch.

Blätter streuen, kleines Laub (28.12.2026, Adrian: „deutlich kleiner … für betten braucht man dafür mehr. so als würde man heu
oder laub ausstreuen“, danach „das sah gut aus“):
Kleiner Ring (15 cm Halbmesser), kleine Blätter und Halme ohne Umriss, die Schicht wird erst dichter, dann höher. Ein Bett
braucht im Mittel etwa 12 cm Laub (`SpotFinder.SoftDepth`, `MinSoft`), der Hinweis nennt den Anteil. Laub unter 3,5 cm lässt Regen
durch. Ein Bündel, das auf Gestreutem landet, geht darin auf. Ablauf `--bauphysik=streuen`, Bilder in `docs/bilder/laub/`.
Im Spielstand steht je Haufen nur Nummer, Platz und Menge (Ablauf `speichern:99:laub`); Gestreutes aus älteren Spielständen
kommt als gelegte Bündel zurück.
Offen:
- Doppelbett (ab etwa 1 m Breite): ein Einzug nur für Paare kommt mit Beziehungsplan 11.2. Bis dahin darf jeder auf
  den zweiten Platz.
- Auf gelegte Bündel lässt sich nicht streuen.
- Physik beim Streuen im Mittel 6 bis 7 ms, größter Schritt 14 bis 16 ms (Ziel unter 10). Ein Bett dauert etwa 12 s, ein Dach 20 s.
- Eine Fläche ist starr, krumme Äste können durchragen. Strg+Z holt Weggenommenes nicht zurück.
- Im gemischten Bau des Ablaufs `speichern` wird das Trockengestell mal erkannt und mal nicht, auch schon vor dem Speichern.

Mausrad im Baumodus (28.12.2026, Adrian: „dass mausrad die höhe vom gegenstand änder ausser man drück die rechte maustaste
dann zoomt man“; wartet auf Adrians Test): Mit Teil in der Hand hebt und senkt das Rad das Teil, 10 cm je Raste, sofort und
bis zum Loslassen; ganz unten liegt es auf. Rechte Taste + Rad zoomt immer; wurde in einem Druck gezoomt, ist das Loslassen
kein Rechtsklick. Leere Hand und Querverbindungs-Vorschau: Rad zoomt. Rastet ein Stock gerade ein, tut das Rad nichts.
Ablauf `--bauphysik=rad`.

Querverbindung mit Stock und Ast (28.12.2026, Adrian: „wenn man mit einem stock eine querverbindung machen möchte die höhe stimmt
nicht“; wartet auf Adrians Test): Kommt der Zeiger nahe an stehendes oder gebundenes Holz, rastet der Anfang dort ein;
Loslassen legt ihn fest, der Zeiger zeigt auf ein zweites Holz (bis 10 cm Höhenunterschied genau waagrecht) oder den Boden
(Strebe), Klick setzt und bindet. Umschalt: freie Hand. Rechtsklick oder Esc bricht ab, Strg+Z nimmt die letzte zurück. Die
Vorschau hält die Physik an. Alle Stellgrößen: `Quer` in `Observer.Bauphysik.Quer.cs`. Ursache vorher: Die automatische
Höhe folgt dem, was unter der Hand liegt, nicht dem Zeiger (Zeiger am Pfosten 1,04 m hoch, Stock 0,16 m).
Offen:
- Hängen mehrere Teile zusammen, setzt sich ein Ast in zwei Gabeln in 10 s um 2 bis 5 cm, ein Stock zwischen zwei Pfosten um
  0,6 bis 2 cm. Der Stock trägt 600 N mit 1 bis 6 cm Nachgeben, bei 6000 N reißt er ab (`--bauphysik=quer`). Härtere Bindungen (auch Jolt-Gelenke) schaukelten sich mit drei verbundenen Teilen auf.
- Nur Stock und Ast; Steine, Laub und Lehm bleiben bei der freien Hand.

Code-Review der Querverbindung (28.12.2026): behoben, nachgestellt mit `--bauphysik=querfehler`. Offen, geht nur mit echter Maus:
Ruckt das gehaltene Teil noch nach dem Drehen der Sicht (`CameraRig._warping`), und greift ein Linksklick während des Drehens das richtige Teil?

Endloses Pendeln im großen Gerüst (Adrians Video vom 28.12.2026): Das Nachspannen der Bindungen (`Quer.TightenLater`) hinkte beim
Schwingen hinterher und schob jedes Mal nach. Jetzt spannt eine Bindung in Bewegung (über `Quer.StillPull`) nur noch senkrecht nach,
gegen das Gewicht. Messen mit `--bauphysik=schaukel:99:<startwert>`. Offen:
- Nach kräftigen Stößen pendelt manches Gerüst (Startwert 5) noch über 3 s, liegt nach 11 s aber still. In großen Gerüsten gibt ein
  Querholz bei 150 N 5 bis 16 cm nach, bei 600 N 12 bis 44 cm.
- Beim Beenden stürzt Godot nach dem Ablauf `reihe` ohne Fenster manchmal ab (Signal 11 im Aufräumen der Engine, nach allen
  Messungen; auch ohne diese Änderung). Ob das im Fenster beim Schließen auch geschieht, ist ungeprüft.

Baufläche aus mehreren Feldern (23.12.2026, Adrian: „man soll auch größer als ein hex feld bauen können“): Mit leerer
Hand über ein angrenzendes Feld gleicher Höhe fahren, „+“ erscheint, Klick nimmt es dazu; Rechtsklick auf ein leeres Feld
nimmt es weg, solange die Fläche zusammenhängt (Startfeld bleibt). Höchstens 7 Felder (`Flaeche.MaxFields`). Licht,
Abdunklung, Baum-Ausschnitt und Sicht wachsen mit. Ablauf `--bauphysik=flaeche`. Offen: Baum-Ausschnitt ist ein Kreis um
die Mitte, bei langen Formen schneidet er mehr weg als nötig.

Federn implizit (23.12.2026, Adrian: „es flattert wegen der physik sehr“): Boden (Loch und Richtung), Hand und Bindung
sind weiche Zwangsbedingungen mit implizitem Schritt (Catto 2011, `Observer.Bauphysik.Feder.cs`) statt expliziter
Federkräfte; Dämpfung Boden und Bindung 1,0, Hand 0,85. Messung `--bauphysik=flattern` (ohne Einschlafen, Weg des
Astendes je Physikschritt). Die Anzeige interpoliert schon zwischen den Physikschritten.

Binden mit Bast (23.12.2026): Berührt der gehaltene Ast oder Stock einen anderen (bis 10 cm), bindet ein kurzer Rechtsklick
(oder die Leertaste) beide dort zusammen (Vorschau „Rechtsklick: binden“ an der Stelle); ist er schon gebunden und unten eingrabbar, gräbt der zweite
Klick ein. Die Bindung zieht die Stelle zusammen (Feder, Grenzkraft) und bremst gegenseitiges Drehen (Haftreibung bis
80 Nm, bei steckenden Ästen nur um die eigene Achse: eine Winkelfeder kippte sonst steckende Gabeln). Entlang beider Hölzer
rutscht sie ab 700 N, gehalten schon ab 60 N; losgelassen hält sie die neue Lage. Reißt bei Querzug über 1100 N oder
gehalten über 15 cm Zug. Rechtsklick auf die Schnur löst sie. Werte in `Bast` (`Observer.Bauphysik.Binden.cs`), Ablauf
`--bauphysik=binden:N`.
Offen:
- Binden: Winkel werden nicht fest gehalten, nur gebremst; ein großer Stoß (120 Ns) riss im Ablauf keine Bindung.
  Gehalten lässt sich der First nur etwa 7 cm verschieben. Das gebundene Gerüst schläft selten ganz ein.
- Die eingegrabenen Äste stehen über 2 m hoch, der First liegt auf 2,3 m. Vier steil angelehnte Äste stoßen ihn im
  Prüfablauf meist herunter oder drücken einen Ast 20° schief; flach eingegraben (10 cm) fällt alles.
- Durchscheinend: Unter einem so hohen First verdeckt selten etwas den Stock (im Ablauf 0–1 Teile).
- Ein langer Ast wird zum Waagrecht-Tragen in der Mitte gefasst; ob man das im Bild des Baukastens findet, muss
  Adrian sagen.
- Förmlinge laufen weiter über die Baufläche und verdecken sie.

**Beobachtungen aus dem Teststand (22.12.2026):**
- Das Infofenster rechts verdeckt einen Teil der Chronik.
- Behoben (01.01.2027): Die Kopfleiste zeigte „Sommer, Tag 8“, die Chronik gleichzeitig „Frühling T3“. Ursache war die
  feste Jahreszeit der Lichtung: `World.Date` beachtete `FixedSeason`, die Chronik las aber `Calendar.DateAt`. Jetzt
  liefert `World.DateAt(tick)` das Datum für jeden Tick mit fester Jahreszeit (Test `FesteJahreszeit_GiltAuchFuerChronikTicks`).

**M1 Schritt 4, Feuer (21.12.2026, Branch `claude/m1-feuer-fix`, Ausgangsstand vom lokalen Qwen):** `FireSystem` mit
Brennstoff in Ast-Einheiten, Stärke als Wärmequelle (`EcologyState.HeatSources`) am Feld. Wird eine Feuerstelle fertig,
wandert das eingebaute Brennholz ins Feuer (`FormBlock.Spent`, kommt beim Zurücknehmen nicht wieder); ein Ast brennt
etwa 20 Minuten, danach glüht das Feuer 2 Stunden und geht aus (Chronik, Logthema `Feuer`). Feuer-Panel mit „5 Äste
nachlegen“ aus dem Lager (Spielfigur muss auf dem Feld stehen), Lichtkreis je Feuer (Glut dunkler), Runner
`feuerstelle` meldet Brenndauer und Erlöschen. Offen:
- Die Werte sind Schätzungen ohne ADR: 20 Minuten je Ast, höchstens 30 Äste (10 Stunden), Glut 2 Stunden.
- Förmlinge legen nicht von selbst nach; dass die Wärme sie anzieht und ihnen Freude macht (und sie danach
  wahrscheinlicher bei Bauvorhaben helfen), kommt mit Schritt 6 (Adrian, 21.12.2026).
- Das Licht ist nur der Lichtkreis im Bild; keine echte Ausstrahlung (z. B. Helligkeit nachts, Wege im Dunkeln).
- Der Ast-Block im Ring bleibt nach dem Verbrennen sichtbar stehen; nachgelegte Äste sieht man nicht.
- Wird die Feuerstelle wieder geplant, ruht das Feuer mit seinem Brennstoff; wird sie entfernt, bleibt der Rest als
  Stapel liegen. Wieder fertig geplant flammt sie ohne Chronikeintrag auf.

**M1 Schritt 5, Kochen (21.12.2026, Branch `claude/m1-kochen`):** `rezepte.json` (Fisch braten, Fladen backen), gegarte
Güter `fisch_gegart` (sättigt 0,25 statt 0,15) und `fladen` (0,2 statt 0,12) mit `cooked`; `FireSystem.StartCooking`:
bis zu 10 Einheiten roh ans Feuer, 1:1 gegart nur bei Flamme (6 bzw. 4 Minuten je Einheit), Gegartes liegt als
Stapel am Feuer, Förmlinge tragen es ins Lager und essen Gegartes zuerst. Feuer-Panel mit Knopf je Rezept (5 aus dem
Lager); die Spielfigur darf für Nachlegen und Kochen jetzt auch neben dem Feuer stehen. Schalter `--kochen`. Offen:
- Nur die Spielfigur kocht; Förmlinge kochen nicht von selbst (mit Schritt 6 oder später).
- Ein Rezept zur Zeit je Feuer; kein Verderben, rohes und gegartes Essen halten gleich lange.
- Kochen kostet keinen zusätzlichen Brennstoff, nur die Zeit, die das Feuer dafür brennen muss.
- Am Feuer sieht man nicht, was gart; nur Panel, Infofenster und Chronik.

**M1 Schritt 6, Treffpunkt (22.12.2026, Branch `claude/m1-treffpunkt`):** Förmlinge sehen ein brennendes Feuer bis
6 Felder weit (sein Licht) und merken sich, wo es brannte (`Foermling.KnownFire`, darf veraltet sein: wer hinkommt und
es aus findet, vergisst es). Abends (ab 17 Uhr, voll 18–22 Uhr) und bei Kälte gehen sie hin (`ActionKind.Warm`),
gesellige lieber; abends legen sie sich nicht gleich schlafen, Sitzen am Feuer ist auch Ausruhen. Am brennenden Feuer
wächst die Freude (`Foermling.Joy`, voll nach gut 2 Stunden, halbiert sich in einem Tag ohne Feuer); Freude macht Bauen
bis zu 50 % attraktiver (Adrian, 21.12.2026). Infofenster: „wärmt sich am Feuer, weil es Abend ist, und freut sich
darüber“, Zeile „Freude“. Schalter `--treffpunkt`, `--auswahl=foermling`. Offen:
- Essen am Feuer ergibt sich nur, wenn dort Gegartes liegt (Stapel am Feuer); kein eigenes „gemeinsam essen“.
- Förmlinge legen nicht nach; brennt das Feuer abends nicht, gibt es keinen Treffpunkt.
- Kein Platz am Feuer: alle stehen auf dem Feld oder daneben, sie sitzen nicht sichtbar im Kreis.
- Flamme und Licht (22.12.2026): Low-Poly-Flammenzungen flackern, Glut als dunkelroter Kern, warmes `OmniLight3D` ohne
  Schatten; Feuer-Panel sitzt unter der Kopfleiste. Schalter `--glut` für Bilder der Glut.
- Freude wirkt nur auf das Bauen, noch nicht auf Beziehungen (nächster Schritt: Interaktionen, Spielvision Kap. 9).
- Werte geschätzt: Lichtweite 6, Freude 10 je Tag, Abklingen 0,5 je Tag, Bau-Boost 0,5, Abendlust 0,7.

## Welt: Küste und Gebirge (06.12.2026, ADR 0012)

- **Langzeitlauf** ([Messung](messungen/2026-12-06-kueste-gebirge.md), 10 Jahre, Seeds 1–3): Auf 192×128 bleiben am
  Ende 11, 11 und 10 von 11 Arten (Insel 96×96: 10, 9, 8). Reh, Hase und Stockente sterben nie mehr ganz aus;
  Waldkauz, Baummarder, Fuchs und Wolf weiter in jedem Lauf zeitweise.
- **Schichtenzahl fürs Gebirge:** Mit 13 Schichten ist das Gebirge nur etwa 12 m hoch und steigt über rund 40 Zeilen
  sanft an, Felsstufen (zwei Schichten zwischen Nachbarn) gibt es kaum noch. Mehr Schichten (z. B. 25) hieße:
  Höhenbänder der Arten und der Ankunft von Anteilen (`Elevation`) auf Schichten umstellen.
- **Biome je Feld:** Bisher entstehen Lebensräume nur aus Höhe, Feuchte und Temperatur. Für weitere Biome
  (Moor, Heide, Steppe …) neue Landformen anlegen und klären, ob Arten zusätzlich ein Biom-Merkmal je Feld brauchen.
- **Flüsse (ADR 0014):** Abflussrichtung, Flussnetz aus dem Weltbau und langsame Erosion sind da. Offen: Bäche
  bringen Starkregen zu langsam zum Meer (Hochwasserspitzen im Tiefland höher, [Messung](messungen/2026-12-09-fluesse.md)),
  Mäander und Ufererosion, breitere Flüsse bei großem Einzugsgebiet. Nicht alle Bäche erreichen sichtbar das Meer
  (Testsession 09.12.2026): Bachbetten ohne Quelle führen nur nach Regen Wasser, manche enden am Kartenrand.
- **Nach dem Hochwasser-Umbau (ADR 0013) und den Flüssen (ADR 0014, [Messung](messungen/2026-12-09-fluesse.md)):**
  Der Einbruch der Pflanzenfresser in Jahr 4 bleibt aus, Arten am Ende 8, 8, 7, 10, 9 (vorher 6, 6, 2, 2, 9); die
  Stockente überlebt in allen Läufen. Waldkauz und Wolf sterben weiter aus (Hunger).

## Fische und Boote (ADR 0015, 09.12.2026)

- **Fische:** Bachforelle, Hecht, Hering als Bestand je Feld; Stockente, Fischotter und Förmlinge fischen.
  Messung `fische` (2 Jahre, Seeds 1–3): Bäche sind nur bei Hochwasser auf längeren Strecken 30 cm tief
  (Sommer Jahr 2: 600–1600 Felder, sonst 30–400), Fische leben deshalb vor allem in Teichen und tiefen Senken.
  Forelle 8–350 (Tief im Frühjahr), Hecht 13–156, Hering stabil. Fischotter fallen von 45 auf 7–25 (Durst 56 %).
  `lauf` mit/ohne Fische: Arten am Ende 11, 10, 12 statt 11, 8, 10 (von 12 bzw. 11); Stockente Ende Ø 80 statt 92.
  Mit Fischgründen (10.12.): Hering auf etwa einem Drittel des Meers, Forelle 6–140, Hecht 6–55; Fischotter sterben
  in Seed 2 bis Herbst Jahr 2 aus (Seeds 1/3: 3–6), Stockenten fallen auf ein Drittel bis ein Sechstel.
  Fischotter als bessere Jäger (10.12., schneller fangen, weiter sehen, Fisch stillt Durst): Ende 17, 17, 24, keiner
  stirbt aus. Stockenten enden bei 60–118 (Durst 54 %).
  Offen: große Bäche tiefer und breiter (siehe Flüsse), Stockenten im zweiten Jahr, `lauf` dauerte mit
  Fischen 136–151 s statt 107–116 s je Seed; `leistung` (192×128, 4 Tage, Ryzen 7 3700X) misst 1,249 ms je Tick
  (2,1× über dem Budget von 0,6 ms), davon `FishSystem` nur 0,036 ms (3 %), `CreatureSystem` 0,604 ms (48 %): Die
  Mehrzeit kommt nicht vom `FishSystem` selbst, vermutlich von mehr fischenden Tieren ([Messung](messungen/2026-12-10-leistung-fische.md)), Fische im Zuschauer-Viewer.
- **Boote (erste Stufe gebaut):** planen mit N am Ufer, 8 Holz, fischen mit dem Netz bis 10 Felder hinaus. Offen:
  Waren über Wasser fahren und neue Ufer erreichen, mehrere Förmlinge je Boot, Boot treibt beim Tod draußen nicht
  ab (springt zum Liegeplatz), Boote im Zuschauer-Viewer.

## Zuschauer-Viewer (Testversion, 06.12.2026)

Siehe [zuschauer.md](zuschauer.md). Offen: Häuser, Äcker und Stapel fehlen im Viewer noch; kein HTTPS (PIN geht
unverschlüsselt durchs Netz); für echten Internetbetrieb ein Vermittlungsserver statt offenem Port am Router.

## Ökosystem (Meilenstein 1)

- **Winterfutter (06.12.2026, [Messung](messungen/2026-12-06-winterfutter.md)):** Gehölze verlieren beim Fraß nur
  einen Teil ihres Bestands (`browseLoss`), ein Feld zählt als Futter, wenn es eine Mahlzeit hergibt (`MinMeal`),
  hungrige Tiere ohne Futter in Sicht ziehen in fester Richtung weiter (`Forage`), Feldmäuse sind unter Schnee
  geschützt (`underSnow`). Ohne Zuwanderung bleiben nach 5 Jahren (Seeds 1–5) im Mittel 5,8 statt 3,2 von 11 Arten.
  Die Pflanzenfresser verhungern nicht mehr zu Winterbeginn; Eichhörnchen fressen den Wald nicht mehr kahl.
- **Räuber und Beute gleichen sich nicht aus.** Erst alle Tier-Mechaniken bauen, dann ein gemeinsames Balancing in
  Phasen: [plan-jaeger.md](plan-jaeger.md). Woran die Jäger scheitern: [Diagnose](messungen/2026-12-15-jaeger-diagnose.md).
  Ziel bleibt: ohne Zuwanderung über 20 Jahre die meisten Arten erhalten.
- **Durst der Förmlinge** (Adrian, 23.12.2026: „haben oft großen Durst“): Im Sommer und Herbst trocknen alle Trinkstellen
  aus, die einer kennt. Er vergaß sie und irrte allein bis zu 50 Felder weg. Jetzt fragt er andere in Hörweite und geht dafür
  zum Lager zurück. Ein Dorfjahr vorher und nachher, je ein Lauf: Welt 1337 mit 1 → 0 und 0 → 0 Durst-Toten, Welt 5 mit
  3 → 2. Offen: Trocknet die ganze Gegend aus, hilft Fragen nicht. Dafür ist der Startplatz an tiefem Wasser da (ADR 0030),
  dazu kommen Töpfe mit Wasser am Lager. Weniger Durst je Tag (0,6 statt 1,0) half in den Läufen kaum.
- **Durst im ersten Sommer** (15.12.2026, [Messung](messungen/2026-12-15-durst-sommer.md)): Gedächtnis für 4 Trinkstellen,
  gerichtete Suche und Vorrang bei großem Durst senken die Durst-Tode im Referenzlauf von 12006 auf 3056. Offen: erster
  Sommer 801 Tode (2 Jahre, Seeds 1–3), danach Start nahe Teichufern (Entscheidung Adrian): 327, meist zugleich verhungernd. Hitze erhöht
  den Durst nicht. Hunger ist jetzt bei fast allen Arten die häufigste Todesursache. Ältere Untersuchung vom
  10.12.2026: [Durst im ersten Sommer](messungen/2026-12-10-durst-sommer.md). Beim Durst-Tod steht der Abstand zum
  nächsten Wasser im Log.
- **Zeitskala 15 Tage je Jahreszeit (06.12.2026):** Mit der Lebensuhr (`Calendar.LifeScale`) liegt der Langzeitlauf
  (5 Jahre, Seeds 1–3, Zuwanderung an) nahe am alten Stand: am Ende 11, 11 und 8 von 11 Arten (vorher 10, 11, 11),
  Tierbestände im Mittel ähnlich. Krautige Pflanzen und Beeren enden etwas tiefer (Wildblumen 26 % statt 42 %,
  Beeren 56 % statt 86 %). Noch prüfen: Sammeln der Förmlinge und Wetter laufen im Tagestakt und zehren über eine
  längere Jahreszeit mehr.
- **Tiere zeichnen (16.12.2026, [leistung.md](leistung.md)):** `CreatureView` 4,5 → 1,7 ms je Bild, ohne Modelle
  135 → 229 FPS. Offen: Mit Modellen bremst die Grafikkarte (12 ms je Bild, 78 FPS), davon rund 8 ms die **Baummodelle**;
  das ist der nächste Hebel. Bildraten-Messungen in `Kringelheim-arbeit` (damals `Kringelheim-jaeger`) liefen bisher ohne Modelle (Ordner nicht importiert).
- **Phase 3 Gedächtnis (16.12.2026, [Messung](messungen/2026-12-16-phase3-gedaechtnis.md)):** Ortsgedächtnis und
  Kurzzeitgedächtnis. Offen: Feldmaus stirbt in allen Referenzläufen aus (gefressen, Phase 6); Durst-Tode im Sommer leicht
  höher bei mehr Tieren, beobachten; Bildrate 145 → 134 FPS durch `CreatureView` (4,1 → 4,5 ms je Bild); behoben, siehe
  „Tiere zeichnen“; Gefahrenorte wirken erst in Phase 6; Hör-Suche aus Phase 2 (+16 %) noch nicht billiger.
- **Phase 3.1 Korrekturen (16.12.2026, [Messung](messungen/2026-12-16-phase3-1-korrekturen.md), ADR 0020):** Erledigt:
  Wissen über den Tod außer Sicht, mehrfaches Abwerten, Kadaver doppelt, Rennen zum alten Jagdort, Gefahrenorte und
  trockene Trinkstellen nur nach Abstand; Verfolgen zwischen zwei Entscheidungen (Phase 6.1, 20.12.2026). **Noch nicht
  nach Grundregel 1** (ADR 0020), größer, je mit Phase:
  - *Vorrat und Gedränge* (`FoodSupply`, `Crowding`): rundum in Tagessichtweite gezählt, ohne Kegel, Licht und Deckung.
    Steuert die Fortpflanzung (`BreedFoodDays`); sauber wäre ein gelerntes Bild der Gegend (gemittelt über das Gesehene).
    Ändert die Bestände, deshalb **Phase 7** (Fortpflanzung) mit Messung.

  - *Paarung*: Der Partner-Check liest `IsPregnant` und `FatherlessCooldown` des anderen Tieres (innere Zustände).
    Vertretbar als „sichtbar/riechbar paarungsbereit“, gehört aber als eigenes Signal in **Phase 7** (geplant als
    Brunft-Geruch im Geruchsfeld, siehe plan-jaeger.md, Pheromone).
  - *Kadaver*: gefunden über die Sicht und seit Phase 4 über den Geruch (ADR 0021).
  - *Förmlinge* sehen rundum ohne Licht und Deckung und kennen Lager und Stapel des Dorfs; so gewollt (Dorfwissen), bei
    Bedarf eigene ADR.
- **Phase 4 Geruch (17.12.2026, [Messung](messungen/2026-12-17-phase4-geruch.md), ADR 0021):** Offen: Förmlinge riechen
  nicht und reagieren nicht auf Tiergeruch; Tiere riechen Förmlinge nur als „Mensch“ (keine Einzelnen); Wetter außer
  Regen (Temperatur, Feuchte) wirkt nicht auf den Geruch; Duftspur unterscheidet nicht nach Alter (der Jäger weiß nicht,
  in welche Richtung die Spur läuft); Riechschwelle, Halbwertszeiten und Windmaßstab sind Entwurf und werden in
  **Phase 9** abgestimmt. Leistung: Geruchsfeld 0,08 ms je Tick (alle 20 Ticks), Phase 4 gesamt +0,11 ms.
- **Phase 2 Wahrnehmung (16.12.2026, [Messung](messungen/2026-12-16-phase2-wahrnehmung.md)):** Sichtkegel, Deckung, Licht,
  Gehör, Sinne je Tier. Offen: Förmlinge sehen noch rundum ohne Deckung und Licht; Wetter wirkt nicht auf die Sinne;
  Vererbung der Sinneswerte (Phase 7). Leistung +16 % (1,29 → 1,50 ms je Tick).
  Waldkauz verhungert weiter (mehr Fänge, Bilanz unverändert −0,08 je Tag).
- **Phase 1 Hunger (15.12.2026, [Messung](messungen/2026-12-15-phase1-hunger.md)):** Hysterese, Kadaver, Rennen kostet.
  Offen: Kadaver im Spiel zeichnen, Hysterese fürs Trinken, Stoffwechsel für Förmlinge. Arten am Ende 10/9/9 → 10/8/11;
  Waldkauz und Wolf verhungern weiter, Baummarder 3/3 → 2/3 Läufe (nicht nachgestellt, Balancing in Phase 9).
- **Waldkauz und Baummarder** sind auch mit Zuwanderung meist bei 0 bis 2 Tieren (über 210 Tage je Lauf ganz weg).
  Ohne Zuwanderung verhungert der Waldkauz (88 %), der Baummarder verdurstet (79 %).
- **Waldkauz nach Phase 5** (20.12.2026): 0,28 Fänge je Tag, braucht 0,42; 69 % der Zugriffe auf fliehende Beute (Erfolg
  24 %). Stirbt weiter in allen Läufen aus. Hebel: Anschleichen an schlafende Beute. Siehe `messungen/2026-12-20-phase5.md`.
- **Verdursten nimmt mit dem Tagesrhythmus zu** (0,4 → 1,0 je 1.000 Tiertage, alle Arten): Wer schläft, trinkt seltener.
  Förmlinge: in Seed 2 verdursten 2 von 5 (main: 1). Balancing Phase 9.
- **Waldkauz ohne Revier:** Er markiert nicht (ADR 0022 e). Revier über einen Lautkanal (Rufe) später, mit Hören.
- **Beute meidet Räubermarken** noch nicht (ADR 0022 f, Phase 6; ADR 0024 Punkt 5).
- **Baummarder: Befund fehlt.** Verhungert (162 von 171 Toten in 2 Jahren, `jaeger`), 0,07 Fänge je Tag. Vor Klettern
  (ADR 0022, nicht Phase 5) mit `jagdbefund --art marder` untersuchen wie beim Waldkauz.
- **Wildblumen und Schilf** gehen auf 10 % und 26 % ihres Startbewuchses zurück, Schilf fällt in 1 von 5 Läufen
  zeitweise unter 1 %. Wiesengras, Laub- und Nadelbäume nehmen dagegen zu.

## Wind (ADR 0011)

- **Wind je Feld wirkt bisher nur auf den Geruch** (Phase 4), sonst nur Darstellung und Feld-Info. Nächste Schritte: Verdunstung in `MoistureSystem`/`HydrologySystem` mit
  Penman-Windfaktor (etwa 1 + 0,54 · u₂), Sturmschaden an reifem Getreide und Ästen, Schneewehen im Lee, Samenflug in
  Windrichtung, gefühlte Kälte für Förmlinge. Danach `lauf` vorher/nachher vergleichen.
- **Keine Hauptwindrichtung:** Die Richtung wandert zufällig. Für Luv/Lee-Regen (Regenschatten) braucht das Wetter
  eine Vorzugsrichtung. Seit Phase 4 trägt der Wind je Feld den Geruch (ADR 0021); eine Hauptwindrichtung würde
  Reviere und Jagdwege ausrichten.
- **Windkarte im Spiel fehlt** (Overlay zum Prüfen von Windschatten und Kuppen); das Geruchs-Overlay (Taste R) zeigt
  die Wirkung indirekt.

## Leistung

- **Welt jetzt 192×128:** Ein Tick kostet auf dem Cloud-Rechner (4 Kerne) jetzt 1,1–1,3 ms statt 2,6 ms, flüssig bis
  etwa x45–50 statt x23; Verhalten bitgleich. Budget für x100 ist 0,6 ms. Größter Posten sind die Tiere (die Hälfte),
  sie rechnen nacheinander. Weiter nur mit kleinen Verhaltensänderungen, Ansätze in [leistung.md](leistung.md).
  Vor den Förmlingen angehen.
- **P0-Baseline und Thread-Matrix (27./28.12.2026, Branch `perf/p0-baseline`,
  [Bericht](messungen/2026-12-27-p0-leistung.md)):** 150 Läufe über fünf Karten (64×64 bis 512×512) und
  fünf Threadlimits, bei ruhiger Maschine; dazu die Lebewesen-Analyse (P0d, 10 Läufe). Befund:
  `CreatureSystem` ist der größte Hebel (44 % der Tickzeit bei 64×64 bis 81 % bei 512×512) und skaliert
  mit den Threads kaum (0,99–1,52×), weil `Decide`/`Perceive` je Tier seriell laufen; die Feldsysteme
  (Hydrology/Vegetation/Scent/Moisture) skalieren gut (bis ~4–4,9×), sind aber schon klein. 8 Kerne ist
  der Sweet spot (Limit 16 ist langsamer). Nächster Versuch mit Widerlegungskriterium: die Tier-Schleife
  über `FieldParallel` parallelisieren; Rohdaten in `messungen/p0c/` und `messungen/p0d/`.
- **P1a Snapshot-Wahrnehmung (28.12.2026, Branch `perf/p1a-snapshot`,
   [Bericht](messungen/2026-12-28-p1a-snapshot-wahrnehmung.md)):** bitgleiche Parallelisierung der
   Wahrnehmung ist unmöglich (Tick-Innen-Abhängigkeiten,
   [Analyse](messungen/2026-12-28-p1a-wahrnehmung-parallelisierbar.md)); Option A freigegeben:
   Wahrnehmung zu Tickbeginn parallel (`SnapshotPerception`-Schalter, alter Pfad bleibt Default).
   Nachweis ohne Diagnose: CreatureSystem −23,9 % (1,101 → 0,838 ms), Gesamttick −14,5 %
   (1,770 → 1,514 ms); Determinismus bitgleich bei Threadlimit 1 vs 8 über vier Welten, Ökosystem
   über drei Seeds stabil. Im Spiel Default an (`SimulationHost`), Vergleichsschalter
   `--wahrnehmung=seriell`; Godot-Spielstart geprüft (Simulation −24 %, Bildzeit 8,55 → 7,95 ms bei
   Tempo x20). Förmlinge bleiben seriell; PR nach `main` gestellt.

## Dorf und Äcker (Meilenstein 2)

- **Äcker tragen im ersten Jahr kaum.** Probe 96×96, 12 Äcker Wildgetreide nah am Lager: Saatgut zu finden dauert
  rund 12 Tage, gesät wird erst im Sommer; die Felder am Wasser sind nach dem Roden oft zu nass (Feuchte 100 %) und
  im Hochsommer zu trocken. Bis zum Winter bleibt fast nichts über der Erntegrenze, das Dorf verhungert weiter im
  ersten oder zweiten Winter. Ansätze: Saatgut in den Startvorrat, Erntegrenze für Äcker senken, Feuchte nach dem
  Roden dämpfen, Vorräte länger halten.

## Bauen (Versuch zu ADR 0010)

- **Wege durch Türen sind angenähert.** Förmlinge gehen von Feldmitte zu Feldmitte; ein Weg darf eine Wand kreuzen,
  wenn höchstens 0,6 daneben eine Tür ist. Bei ungünstiger Lage kann ein Raum unerreichbar bleiben.
- **Einebnen erzeugt keine Erde.** Abgetragene Schichten verschwinden, aufgeschüttete kommen aus dem Nichts
  (Terraforming mit Erde als Stapel folgt).
- **Abriss gibt kein Material zurück**, Geschosse, Treppen und Möbel fehlen noch.
- Unterschiedlich gedrehte Bauplätze können nicht direkt aneinanderstoßen (gewollt: eine Bauzelle Abstand).
- Häuser sind innen leer, man sieht nur den Boden.
- **Dächer (14.12.2026):** Jeder Raum bekommt ein Walmdach nach seinem Umriss (`RoofShape`, gleiche Neigung wie
  Straight Skeleton, exakt für achsparallele Grundrisse). Offen: Satteldach mit Giebel als Wahl, Dachhöhe bei großen
  Räumen begrenzen (ein 12 × 8 Raum wird rund 2 m hoch), ein gemeinsames Dach über mehrere Räume eines Hauses.
  Decken plant der Bauplatz selbst (ADR 0016); der Architekt kann eine Decke derzeit nicht mehr von Hand entfernen
  (Tab bietet nur Wand, Tür, Boden).
- **Wandstöße (14.12.2026):** Ecken, T-, Kreuzstöße und freie Enden schließen nach Stoßtyp (`WallJoints`), stumpf statt
  auf Gehrung. Offen: Geplante Wände zeigen weiterhin einfache Quader ohne Stöße.

## Darstellung

- Der Schnitt in der Bildmitte blendet nur Häuser und Bäume aus, nicht das Gelände. Ein Hügel vor dem Haus
  verdeckt weiterhin die Sicht.
- **Ruckler bei Tempo x20 durch die Simulation:** Einzelne Bilder brauchen 25–35 ms in `Sim.Advance` (Mittel 1,5–2 ms).
  Ursache noch nicht gesucht; messen mit `Main.tscn -- --messen=10 --tempo=20` (Zeile `MESSUNG-ABSCHNITT Simulation`).
- Ferne Bäume zeichnen vereinfachte LOD-Stufen; Tiere nutzen eine feste vereinfachte Fassung (siehe `docs/leistung.md`).
- **Viele Tiere im Bild:** Mit `--alles-sichtbar --ohne-baeume` zeigt die Messung 8,3 Mio. Dreiecke (134 FPS), vermutlich weil
  alle Tiere einer Art eine MultiMesh ohne Kacheln sind und nichts wegfällt. Noch nicht untersucht.

## Benutzeroberfläche (14.12.2026, ADR 0017)

- **GUI in sechs Schritten** nach ADR 0017: Schritt 1 (Grundgerüst), Schritt 2 (Werkzeugleiste unten mit `ToolState`)
  und Schritt 3 (Infofenster rechts mit Reitern Tier/Feld, Knöpfen Kamera folgt und Schließen, Worte statt Zahlen,
  Rohwerte der Auswahl in der Entwickleransicht F3) sind gebaut; als Nächstes die Dorfleiste links.
  Die Chronik steht vorläufig über der Werkzeugleiste, bis sie Schritt 5 zum Fenster macht.
- **Spielstände** (ADR 0031): Adrians Test steht aus. Offen: automatisches Speichern, eigene Namen.
- **Grafiken für den verspielten Look** aussuchen (Holzrahmen, Papierkarten, Symbole, Schrift), nur CC0/OFL.

## Ideen für später (Notizen 14.12.2026)

Erst nach dem Ökosystem-Balancing (Phase 9 in [plan-jaeger.md](plan-jaeger.md)), das Gedächtnis schon in Phase 3.
Je Idee der kleinste sinnvolle Versuch.

- **Bodenfruchtbarkeit:** Nährstoffvorrat und tote Biomasse je Feld; Entnahme und Rückführung bilanzieren.
- **Trampelpfade:** Nutzung je Feld zählen und abklingen lassen; viel begangene Felder kosten weniger Weg.
- **Landschaft und Feuer:** Sedimenttransport, vom Wind getriebene Brände, Erholung danach; ein Brand auf einer Testwelt.
- **Gedächtnis (Phase 3):** Futterstellen mit Zeitstempel merken; Probe: eine Quelle versiegen lassen.
- **Genetik:** eine vererbbare Eigenschaft mit Kosten, z. B. Tempo gegen Nahrungsbedarf.
- **Ereignisprotokoll mit Ursache und Folge:** Ereignisse verketten, vermutete Ursachen gesondert markieren.
- **Förmlinge lernen durch Zuschauen:** eine Tätigkeit; Wissen, Können und erwarteten Nutzen trennen; zwei Gruppen vergleichen.
- **Sozialregeln:** fünf einzeln abschaltbare Regeln (bei Gefahr Nähe suchen, Bekannte bevorzugen, Erfolg wiederholen,
  letzte Begegnung je Gegenüber merken, gelegentlich nachahmen); Gegenprobe an einer Wasserstelle, Spieltheorie
  (Gefangenendilemma, Hirschjagd) als Vergleich.
- **Kriegskunst als erlernbare Fähigkeit:** Können und Bereitschaft zur Eskalation getrennt führen.

## Maussteuerung beim Halten (claude/m1-maus, 23.12.2026)
- Die Hand folgt dem Mausweg statt dem Mausstrahl: rechts/links im Bild, hoch/runter weg von der Kamera/zu ihr hin
  (Tiefe ×1/sin Neigung, höchstens `Griff.DepthGainMax` = 3,0, seit 24.12.2026 auch in der Perspektive). Das Mausrad ändert nur die Höhe; 10 Rasten verschieben
  die Hand bei 12°/35°/85° um 0,0 cm (vorher 470/143/9 cm). Heben mit der rechten Maustaste entfernt.
- Lot vom Griffpunkt zum Boden mit Höhenzahl immer beim Halten, am Fuß ein dezentes Kreuz in die beiden Mausrichtungen.
- Offen: Bei 12° läuft das Teil in die Tiefe nicht mehr unter dem Zeiger (Deckel 3,0 statt 4,8), Zeiger und Teil laufen
  dann auseinander. Ob das stört, entscheidet Adrian. Der Gerüst-Ablauf (binden) streut auch im alten Stand stark
  (5–6 Bindungen), mit neuer Steuerung 8–12.

## Frei Gebautes (claude/project-thread-d4bbat, 23.12.2026, ADR 0026)
- **Wartet auf Adrians Test:** über Stege und Brücken laufen, Angelsteg (ADR 0027), eigenes Bett (ADR 0028).
- Bettschmuck kostet noch nichts; die Spielfigur hat kein eigenes Bett.
- Schwimmendes und fest Stehendes gelten beim Laufen gleich. Oben werden bisher nur Betten benutzt.
- Plätze suchen dauert bei 36 Stöcken 60 bis 80 ms (Debug, Cloud), das meiste in `SpotFinder`. Im Baumodus läuft es im
  Hintergrund, bei „Fertig“ (`CommitCraft`) weiter in einem Zug.
- Roher Fisch verdirbt noch nicht. Getrockneter macht bisher nur satter, haltbar ist beides.
- Teile aus dem Baukasten kosten noch nichts. Wind wirft Fertiges nicht um, die Windprobe gibt es nur im Baumodus.
- Förmlinge garen noch nicht von selbst am Feuer, das tut weiter die Spielfigur.
- Frei Gebautes versperrt Förmlingen keinen Weg und verdrängt kein Gras. Tiere hält nur ein geschlossener Zaun auf.
- Gehege: Nutztiere bringen noch nichts (Eier, Milch, Fleisch, Wolle?), und Schafe, Ziegen und Rinder gibt es nicht. Beides
  entscheidet Adrian; Vorschlag: zuerst Enteneier. Der Trog verbraucht noch keine Ware. Die Spielfigur fängt und füttert nicht selbst.
- Nach Adrians OK entfernen: Werkzeuge `Bauen` (Wände, Türen, Böden) und `Formen` samt Unterleisten, die keinen Knopf mehr
  haben, und in der Hilfe die Tasten „Bauteil wechseln“ und „Material / Dringlichkeit“.

## Gabelzug (claude/m1-gabelzug, 23.12.2026)
- Gehaltene Äste und Stöcke, die höchstens 50° steil liegen, zieht eine nahe, nach oben offene Gabel sanft in die Kerbe:
  nur quer zur Achse, ab 30 cm Abstand weich ansteigend, höchstens 45 N je Gabel (3 % der Handkraft), nach langsamem
  Loslassen noch 0,5 s. Stellwerte in `Gabelzug` (Observer.Bauphysik.Gabel.cs).
- Messung (Ablauf `gabelzug`, zwei gleich hohe feste Gabeln, Balken 5/10/15/20 cm daneben abgesenkt): ohne Zug 1 von 4
  nach 10 s in beiden Gabeln, mit Zug 2 von 4. Bei 10 und 20 cm bleibt ein Ende auf der Zinke hängen und der Balken
  fällt. Ein senkrecht gehaltener Ast wird nie gezogen. Ob es sich gut anfühlt, entscheidet Adrian.

## Reihe weiterziehen (claude/m1-reihe, 23.12.2026)
- Umschalt + Teil packen und ziehen: Vorschau-Teile im Abstand und in der Haltung des nächsten gleichen Nachbarn
  (bis 1 m, bis 15° Unterschied), ohne Nachbarn dicht an dicht. Loslassen setzt (alle 0,08 s eines), Rechtsklick/Esc bricht
  ab, Umschalt+Rechtsklick auf ein Teil der letzten Reihe nimmt sie zurück. Eingegrabene gleich tief, Gebundene an
  denselben Balken, Lose fallen 3 cm von oben. Neue Äste in der Länge ±8 % am Muster, passt einer mit seinen Abgängen
  nicht, wird ein anderer Wuchs probiert. Stellwerte in `Reihe` (Observer.Bauphysik.Reihe.cs).
- Messung (Ablauf `reihe`): Wand 10/10 steckend, Zaun 8/8 gebunden, lehnende Stangen 6/6, Belag 10/10, nach 10 s alle
  an Ort und schlafend; 36 Teile 2,6 ms je Physikschritt.
- Offen: Das ganze Gerüst schläft immer wieder ein und wird wieder geweckt (rund 50-mal in 20 s), vermutlich durch die
  Bindungen; kostet nichts Sichtbares, aber Rechenzeit. Lehm und Stroh für Lücken kommen als eigener Schritt.

## Bauen im flachen Wasser (claude/m1-wasserbau, 23.12.2026)
- Wasserfelder bis `BuildingState.MaxWaterDepth` (1,2 m) gehören zur Baufläche, auch als Weg von Ufer zu Ufer (Brücke);
  Nachbarfelder dürfen eine Schicht auseinanderliegen. Jedes Feld liegt auf seiner Höhe (`BuildingState.GroundOf`), die
  Stufe ist fest. Eingraben, Lot, Landefleck, Regen, Hand (bis 5 m), Rand und Wegräumen rechnen mit dem Boden am Ort.
- Wasser (Observer.Bauphysik.Wasser.cs): Oberfläche der Welt beim Bauen durchscheinender, Auftrieb an Stichproben je Stück,
  Widerstand als Abklingen (auf und ab stärker). Holz und Blätter schwimmen, Steine sinken, Eingegrabene halten. Wind greift
  nur über Wasser.
- Unter Jolt zählt der Abstand einer WorldBoundary-Ebene verkehrt herum: Die Rand-Ebene auf -0,05 lag auf +0,05. Der
  Boden trägt deshalb weiter 5 cm über dem Feld (`FloorLift`), die Ebene wird über die Lage gesetzt.
- Offen: Zwei aneinander gebundene lose Äste (Steg-Balken) zeigen dauernd ~16 cm/s Tempo, ohne sich zu bewegen; der Bau
  schläft dann nicht ein. Reihen setzen jetzt wirklich frei fallend (vorher schliefen neue Teile sofort in der Luft ein):
  Im Ablauf `reihe` rutschen lehnende Stangen auf 45 cm, beim Belag passt einer nicht.
- Einschlafen: Gebundene und steckende Teile zeigen im gelesenen Tempo den Schwerkraftanteil eines Schritts, den die
  Bindung gleich wieder aufhebt (Stegbalken bis 16 cm/s, ohne dass sie sich bewegen); deshalb schläft so ein Bau nie ein.
  Versucht: Motion() aus der Lage im letzten Schritt. Dann schläft alles ein, aber beim Wiederöffnen (Ablauf erkennen)
  fällt das Dach 89 cm und im Ablauf wasser rutscht der Belag ab: Bindungen und Fassungen überspringen schlafende Körper
  (`if (A.Sleeping && B.Sleeping) continue`) und halten danach nicht mehr. Erst das Wecken sauber machen, dann umstellen.
- Weiche Landung der Reihe (`Reihe.SettleDamp`): Die Abläufe reihe und wasser reagieren auf kleine Änderungen chaotisch.
  Dämpfung 10: Reihe 10/8/6/10, aber der Steg kriecht 3,6 cm; 4: Steg 0,3 cm, Belag der Reihe 9/10; 3 und 6 schlechter
  (6: Steg 8 cm). Gewählt 4. Ein einzelner Lauf ist eine Stichprobe: Für Entscheidungen mehrere Muster oder Startwerte messen.
- Lehm (Observer.Bauphysik.Lehm.cs, Ablauf `lehm`), offen:
  - Die Simulation kennt `CraftKind.Clay` und `CraftKind.ClayLayer` (mit Umriss), wertet sie aber noch nirgends aus:
    WalkFinder, SpotFinder und Gehege übergehen sie (Förmlinge laufen noch nicht auf Lehmböden). `Knete` sieht einen
    Lehmboden wie ein Dach (über `HeightAt`).
  - Ein Boden liegt mit Kontakt auf seinen Teilen, eine Wand hängt an weichen Haftstellen (Punktfedern, je Teil bis zu 3).
    Die Wand steift über die starre Fläche aus; eigene Winkelfedern zwischen den Teilen gibt es nicht.
  - Beginnt ein Strich in einer Lücke, entsteht dort zuerst eine kleine Fläche auf dem Boden dahinter.
  - Klecks beim Tropfen ist nur Bild. Kein Trocknen, keine Risse, kein Aufweichen, kein Verbrauch aus dem Lager.
  - Das Aussehen (Lehmfarbe, Strohhalme, Unebenheit) ist nur kopflos geprüft, nicht im Bild.
- Dachdecken (Observer.Bauphysik.Dach.cs, Ablauf `dach`), offen:
  - Eine Dachfläche bekommt selbst keinen Wind (sie hält als Ganzes); der Sturm reißt nur Bündel am Rand ab. Steine und
    Querstangen halten Bündel bis 50 cm um sich; dabei hält ein Stein auch das Nachbarbündel (Ablauf `beschweren`: das
    „freie“ Bündel liegt jetzt neben dem beschwerten in einer Fläche und bleibt).
  - Ein Bett am Boden ist im Sturm unbeschwert und fliegt ganz davon.
  - Reißt eine Fläche in der Mitte auseinander (Bündel herausgenommen), bleibt sie ein Körper.
  - Umschalt + ziehen auf einer Fläche löst das gepackte Bündel als Muster heraus; es schließt danach wieder an. Ohne
    Muster-Nachbarn gilt der Abstand „eine Teilbreite“.

## Runde am Feuer (Plan Beziehungen, Schritt 1, 23.12.2026)
- Adrian testet: `--runde` oder im normalen Spiel abends am Feuer. Fragen: Sieht es nach einer Runde aus? Versteht man die
  Bildblasen ohne Erklärung? Gefallen die neuen Augen mit Weiß und Pupille?
- Noch ohne Wirkung: Wer träumt, verpasst bisher nur, wer sich dazusetzt. Herz, Blitz und Träne sind gezeichnet, kommen aber
  erst mit den Empfindungen (Schritt 2 und später). Außerhalb der Runde träumt noch niemand sichtbar.
- Die Spielfigur setzt sich noch nicht selbst dazu.
- Sitzt ein Bündel auf dem Kopf, bleibt es auch in der Runde dort.

## Hochwasser am Startplatz (23.12.2026, ADR 0030)
- Seed 1337, voller Vorlauf, 45 Tage nach der Ankunft: vorher Lager 16 Tage nass und ein Toter (verdurstet), jetzt trocken und
  alle sechs leben. Mit erzwungenem altem Startplatz ziehen sie zweimal um und überleben, leiden im Sommer aber oft Durst.
- Schnellstart (8 Tage Vorlauf): vorher verdurstete Vera an Tag 18, jetzt leben nach 48 Tagen alle.
- Offen: Durstige Förmlinge fragen einander nicht nach Wasser.

## Absturz beim freien Bauen (24.12.2026)
- Adrians Testrechner, `ERROR: Condition "!success" is true. at: _ref (core/variant/array.cpp:61)`, kurz nach „Erkannt: Bett“.
  Ursache: Godot 4.4 hält Listen, Wörterbücher und Abfragen, die man einem Aufruf übergibt, unter Windows nicht fest (unter
  Linux trat es nicht auf). Löst ein anderer Thread in dem Augenblick das Aufräumen von .NET aus, hier die Suche nach
  Plätzen im Hintergrund, greift Godot auf Freigegebenes zu. Unter Wine nachgewiesen. Abhilfe: `SpaceQuery`, alle Strahlen
  und Formabfragen gehen dort durch; Netze aus Listen mit `using` bis zum Ende festhalten.
- Offen: Neu angelegte Materialien und Netze, die man direkt zuweist (`x.Mesh = new …`), haben dieselbe Lücke, aber nur
  beim Anlegen und nicht je Bild. Godot-Version mit Korrektur abwarten oder prüfen.

## Beim Bauen eingemauert (24.12.2026)

- Behoben: Lief eine Wand genau durch die Feldmitte (schon beim 2×2-Haus) oder schlossen sich Wände um einen Förmling,
  kam er nicht mehr heraus und verdurstete. Jetzt klettert er hinaus (`BuildingState.WalledIn`). Gemessen mit einem
  2×2-Haus in zehn Testwelten: vorher lebten am Ende 2 bis 6 von 6, jetzt überall alle sechs.
- Behoben (27.12.): Tiere, die beim Bauen eingeschlossen werden, kommen jetzt auch hinaus (`CreatureSystem.CanEnter`:
  wer `WalledIn` steht, darf Wand und Feldmitte auch als Tier passieren); vorher kletterten nur die Förmlinge.
  Test `Eingemauert_TierKommtHinaus_AberNichtWiederRein`; `lauf` (2 Jahre, Seed 1) vorher und nachher identisch,
  denn ohne Gebäude ist die Änderung ein No-op.
- Offen: Das Hinausklettern ist nicht zu sehen; Förmlinge und Tiere gehen einfach durch die Wand.

## Töpfern (claude/m1-toepfern, 24.12.2026)

Erster Schnitt aus `docs/plan-freies-basteln.md`: Lehmufer (rotbraun), Lehmplatz (3–4 Stöcke in einer Reihe am Wasser,
Trittfläche aus flachen Stöcken), Töpfertisch (Lehmklumpen auf einem waagrechten Tisch), Förmlinge stechen, formen, brennen
und füllen Schalen von selbst; Durstige trinken daraus. Prüfstand: `--lichtung --toepferei`, Runner `toepfern`.

- [ ] Trocknen vor dem Brennen fehlt noch (frische Schalen gehen gleich ins Feuer); Milch, Ziegen, Suppe kommen später.
- [ ] Der Lehmplatz zeigt nicht, wie viel gestochen ist (nur im Infofenster „N Lehm gestochen“); keine Grube im Boden.
- [ ] Getragene Schalen zeigt der Träger nicht; Schalen am Lager sind zur Sichtbarkeit etwas größer als echt gezeichnet.
- [ ] Runner `toepfern` (3 Seeds, 60 Tage, 96×96): Durst in der Chronik 30 → 25, Tage mit großem Durst 201 → 196, verdurstet
  0 → 0; Seed 2 stirbt in beiden Läufen fast aus (Hunger/Kälte, nicht Durst). Der Effekt ist klein, weil nur ein Förmling
  töpfert und 1 Gefäß je Kopf vorgesehen ist; Menge und Fassung nach Adrians Spieltest einstellen.
- [x] Behoben (01.01.2027): Trinken und Essen behielten auch bei gestilltem Bedürfnis den Bonus fürs Weitermachen
  (Commitment 0,2), Förmlinge „tranken“ so noch ohne Durst weiter. Jetzt gibt es den Bonus für Trinken/Essen nur,
  solange Durst bzw. Hunger über `NeedForCommit` (0,02, dieselbe Schwelle, bei der die Handlung endet) liegt. Ein erster
  Versuch mit 0,05 verschob das Abendverhalten und brach `PlaetzeTests.Abends_MachtErFeuerImSteinkreis_UndHoltHolzDafuer`;
  mit 0,02 bleibt der Tagesablauf gleich. Tests `CommitmentTests`; `toepfern`-Wirkung folgt im Spieltest.

## Tragwerk: Bauen, das hält (Prototyp 29.12.2026, wartet auf Adrians Test)

Adrian baute eine Brücke, sie wabbelte, und Querstreben machten es schlimmer. Nachgestellt mit `--bauphysik=bruecke:99:alt`:
Balken schwankten nach einem Stoß meist um 10 cm oder mehr, zwei von drei Brücken pendelten schon ohne Streben nach. Streben beruhigten zwei
von drei Brücken; bei der dritten hielt das Nachspannen (`Quer.TightenLater`) den Ring in Bewegung, ohne Nachspannen kam sie
zur Ruhe. Der Einsturz selbst ließ sich dabei nicht nachstellen.

Jetzt (`FrameMath`, `Observer.Bauphysik.Tragwerk.cs`): Was eingegraben oder über Bindungen mit dem Boden verbunden ist, steht
starr. Grenzen: 2,8 m frei zwischen zwei Stützen, 1,8 m Überstand (beides waagrecht), Biegung nach Dicke und Last, 1100 N je
Bindung. Umriss grün, ab 80 % gelb, über 100 % rot mit Grund; nach 1,5 s bricht das überlastete Teil. Offen:

- Grenzwerte sind gesetzt, nicht erspielt.
- Fest Verbautes lässt sich nicht greifen, erst die Bindung lösen. Ein Pfosten mit Bindung lässt sich auch nicht mehr tiefer
  setzen oder ausrichten.
- Wind und Wasser drücken nicht auf starre Teile; ein Sturm bricht nur noch lose Dächer.
- Verbundenes ohne Halt am Boden (Rahmen im Liegen, Floß) hängt weiter an den weichen Federn.
- Förmlinge zählen mit 25 kg als Last (`BuildingState.Last.cs`, geschätzt). Getragenes, geführte Tiere, Lehm und die
  Grenzlast der Bindungen zählen dabei noch nicht. An Land gehen sie weiter unter einer Brücke durch (ADR 0027).
- Bricht etwas unter einem Förmling, fallen genau diese Teile herunter und verschwinden nach 4 s (`Observer.Gebrochen.cs`),
  der Grund steht 6 s da. Das Holz ist dann weg und liegt nicht als Stapel herum. Einzelne lose Bohlen, die die Simulation
  liegen lässt, können beim Wiederöffnen des Baumodus noch herunterfallen.
- Beim Bruch rechnet die Simulation einmal rund 0,1 s (Debug, 78 Teile; vorher 0,9 s), fast alles davon die Suche nach
  Trockengestellen (`SpotFinder.Racks`).
