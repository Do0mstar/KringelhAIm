# Plan Meilenstein 1: Das erste Lagerfeuer

> Schritt 2 und 3 (Formen, Bauregeln) sind durch das freie Bauen abgelöst ([ADR 0026](adr/0026-frei-gebautes-erkennen.md)), ihr Code ist [archiviert](../archiv/altes-lagerfeuer/README.md).

Bestandsaufnahme (M0) und Umsetzungsplan für Vertical Slice 01 aus der [Spielvision](spielvision.md), Stand 21.12.2026
(`main` nach GUI Schritt 1–3). Richtung bestätigt am 21.12.2026: Spielvision; die Spielfigur plant von Anfang an, andere helfen freiwillig.

## Bestand

| Baustein aus M1 | Vorhanden | Fehlt |
|---|---|---|
| Einen Förmling steuern | `Foermling.IsPlayer`, `Village.Player`, `OrderMove` (Klickziel, eigene Wegsuche) | Aufträge außer Gehen (sammeln, bauen, nachlegen, kochen, einladen); Verhalten ohne Auftrag (die Spielfigur tut heute nichts von selbst) |
| Andere handeln autonom | Förmlinge entscheiden nach Nutzen (`UtilityEvaluator`, Merkmale Mut, Fleiß, Geselligkeit) | – |
| Sammeln und Tragen | `Gather`, `Haul`, `Carried`, Stapel in der Welt (ADR 0009), Holz aus Gehölz, Stein aus Hängen | Äste/Brennholz und Feldsteine als eigene Güter; Vorkommen sichtbar |
| Essen und Trinken | Hunger, Durst, Müdigkeit, Reserve, Gesundheit; Essen aus Lagerstapeln | Rohe vs. zubereitete Nahrung |
| Feuerstelle bauen | Baupläne mit Material und Arbeitstagen (`BuildPlan`, `CreatureSystem.Bauen`) | Bauobjekt „Feuerstelle“ auf einem Feld, unabhängig vom Bauraster |
| Feuer versorgen | Temperatur je Feld, Erfrieren (`DeathCause.Cold`) | Brennstoffvorrat, Brenndauer, Erlöschen; Wärme und Licht des Feuers aufs Feld |
| Nahrung zubereiten | Güter als Daten (`gueter.json`) | Rezepte (roh → gegart), Arbeit am Feuer |
| Mahlzeit teilen, einladen | Geselligkeit lässt Förmlinge zueinander gehen | Einladung, Annehmen/Ablehnen mit Grund, gemeinsames Essen |
| Erinnerung an die Begegnung | Ortsgedächtnis für Tiere (ADR 0019), Chronik als Textliste (max. 500) | Beziehung je Paar (Bekanntheit, Vertrauen), Ereignis mit Id, Beteiligten und Ort |
| Nachvollziehbar scheitern | Infofenster mit Handlung und Grund (GUI Schritt 3), Ereignis-Log je Thema | Gründe für Ablehnung und fehlendes Material im Infofenster |
| Reproduzierbarer Teststand | `Teststand` (ebenes 48×48, Wasserlöcher, Sommer/Winter), Runner, Seeds | Szenario „Lichtung“: Spielfigur, ein Gegenüber, Äste, Steine, Beeren, Fisch |
| Speichern/Laden | – | kommt mit GUI Schritt 6, für M1 nicht nötig |

## Bauablauf aus Spielersicht

Vorstellung Adrian (21.12.2026), Details als Vorschlag:

1. In der Werkzeugleiste unten steht je Gebäudetyp ein Knopf, etwa „Lagerfeuer“.
2. Ein Klick zeigt den Grundriss als Overlay an der Maus: die vorgegebenen Sechseckfelder, grün wo es passt, rot wo
   nicht (Wasser, Hang, belegt). Drehen in 60°-Schritten. Klick platziert, Esc bricht ab.
3. Die Kamera fährt in den **Baumodus** heran: Nur der Bauraum ist hell, rundum ausgegraut, darüber das 0,5-m-Raster.
   Dort zieht man Formen mit Material. Seitlich steht eine Liste der Bauregeln mit Haken (erfüllt) oder Kreuz (fehlt),
   Statikprobleme sind rot.
4. „Fertig planen“ verlässt den Baumodus; Förmlinge holen Material und bauen. Später kann man den Bau wieder öffnen und
   umbauen.

**Detailtiefe:** Überall dasselbe 0,5-m-Raster, ein Sechseckfeld ist also etwa 6 Zellen breit. Formen lassen sich
beliebig groß ziehen, sodass große Gebäude nicht mehr Klicks brauchen, kleine aber fein werden. Pflichtformen dürfen ein
Muster sein. Beispiel Lagerfeuer: 1 Feld, Pflicht „Ring aus mindestens 5 Steinen um eine freie Mitte“, darin
Brennholz; ein Höchstvolumen verhindert, dass ein Lagerfeuer zur Mauer wird. Das ist in einer Minute gebaut.

## Schritte

Jeder Schritt einzeln auf Adrians PC testen, mit Screenshots, Merge erst nach OK. Die Feuerstelle ist der erste
Gebäudetyp nach den Bauregeln aus ADR 0023 (Entscheidung Adrian, 21.12.2026), damit das neue Bauen gleich sichtbar wird.

1. **Teststand „Lichtung“** und Güter `aeste` und `feldstein`. *Fertig, wenn* der Runner das Szenario bitgleich
   wiederholt und beide Güter als Stapel gesammelt werden.
2. **Formen ziehen:** Grundformen (Würfel, Zylinder, Kugel …) mit Material im 0,5-m-Raster auf einem Feld ziehen, mit
   Vorschau; einfache Statik (Schwerpunkt über der Auflage, sonst rot). *Fertig, wenn* Formen als Baupläne in der
   Simulation liegen und die Statik im Test kippende Formen erkennt.
3. **Gebäudetyp Feuerstelle** als Daten: 1 Feld, Pflichtform Steinring, Mindest- und Höchstvolumen. Regelprüfung mit
   Anzeige, was fehlt; Förmlinge bauen sie mit Material aus der Welt. *Fertig, wenn* sie erst nach erfüllten Regeln als
   Feuerstelle gilt und Unterbrechen kein Material doppelt verbraucht.
4. **Feuer:** Brennstoff, Brenndauer, Erlöschen, Wärme und Licht aufs Feld; die Spielfigur kann nachlegen.
   *Fertig, wenn* ein unversorgtes Feuer ausgeht und die Temperatur am Feuer steigt.
   Erledigt 21.12.2026 (Branch `claude/m1-feuer-fix`, Ausgangsstand vom lokalen Qwen): `FireSystem` (Brennholz aus
   dem Ring wandert ins Feuer, ein Ast etwa 20 Minuten, höchstens 30, Glut 2 Stunden, Erlöschen mit Chronikeintrag),
   Feuer-Panel mit „5 Äste nachlegen“ (Spielfigur auf dem Feld), Lichtkreis je Feuer; Tests `FeuerTests`, Runner
   `feuerstelle` meldet Brenndauer. Werte sind Schätzungen ohne ADR: Ein Feuer muss versorgt werden.
5. **Kochen:** Rezept roh → gegart am brennenden Feuer, gegarte Nahrung sättigt mehr. *Fertig, wenn* die Bilanz aus
   Rohware, Brennstoff und Hunger stimmt.
   Erledigt 21.12.2026 (Branch `claude/m1-kochen`): `rezepte.json`, gegarte Güter sättigen gut 1,6-mal so viel, Garen 1:1
   nur bei Flamme, Förmlinge essen Gegartes zuerst, Knöpfe im Feuer-Panel; Tests `KochenTests` (Bilanz: 10 Fisch werden
   10 gebratene und kosten gut eine Stunde Brennzeit, etwa 3 Äste).
6. **Treffpunkt:** Förmlinge kommen abends von selbst ans brennende Feuer, um zu essen und sich zu wärmen (erster
   Social Hub). Adrian (21.12.2026): Die Wärme soll die Förmlinge anziehen und ihnen Freude machen; wer sich über die
   Wärme freut, hilft danach wahrscheinlicher bei weiteren Bauvorhaben (Freude als Boost für Bauaufträge).
   *Fertig, wenn* das Infofenster den Grund nennt und das Ökosystem im `lauf` unverändert bleibt.
   Erledigt 22.12.2026 (Branch `claude/m1-treffpunkt`): Feuer wahrnehmen und merken (ADR 0020), abends ans Feuer
   (`ActionKind.Warm`), Freude als Bau-Boost, Grund im Infofenster; Tests `TreffpunktTests`, `lauf` unverändert.

Danach (nächster Schritt, eigene Entscheidung): Interaktionen zwischen Förmlingen wie Einladen, Teilen, gemeinsam
essen und Vertrauen (Spielvision Kap. 9).

Schätzung: 5–7 Abende.

## Offene Fragen

- Was tut die Spielfigur ohne Auftrag? Vorschlag: nur dringende Bedürfnisse selbst stillen.
- Wie das 0,5-m-Raster auf dem Sechseckfeld liegt (Schritt 2).
- Gehören gesammelte Stapel der Spielfigur oder allen? Vorschlag für M1: alles gemeinsam, Besitz ab M2.
