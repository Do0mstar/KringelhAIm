# Plan Meilenstein 1: Das erste Lagerfeuer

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

## Schritte

Jeder Schritt einzeln auf Adrians PC testen, mit Screenshots, Merge erst nach OK.

1. **Teststand „Lichtung“** und Güter `aeste` und `feldstein`. *Fertig, wenn* der Runner das Szenario bitgleich
   wiederholt und beide Güter als Stapel gesammelt werden.
2. **Aufträge für die Spielfigur:** Rechtsklick auf Stapel, Feuerstelle oder Förmling zeigt passende Handlungen.
   Ohne Auftrag stillt sie nur dringende Bedürfnisse selbst (Vorschlag). *Fertig, wenn* sie sammeln, tragen und
   ablegen kann, und andere Förmlinge unverändert handeln.
3. **Feuerstelle:** Bauobjekt auf einem Feld (Feldsteine plus Äste), Brennstoff, Brenndauer, Erlöschen, Wärme und
   Licht aufs Feld. *Fertig, wenn* Bauen ohne Material sichtbar wartet, Unterbrechen kein Material doppelt verbraucht
   und ein unversorgtes Feuer ausgeht.
4. **Kochen:** Rezept roh → gegart am brennenden Feuer, gegarte Nahrung sättigt mehr. *Fertig, wenn* die Bilanz aus
   Rohware, Brennstoff und Hunger stimmt.
5. **Einladen und gemeinsam essen:** Der eingeladene Förmling bewertet nach Hunger, Müdigkeit, Entfernung und
   bisheriger Erfahrung; Ablehnung mit Grund im Infofenster. Gemeinsames Essen erzeugt ein Ereignis und einen Eintrag
   „Vertrauen“ beim Gegenüber, nur wenn beide tatsächlich dort gegessen haben. *Fertig, wenn* eine spätere
   Entscheidung (nächste Einladung) die Erfahrung sichtbar berücksichtigt und keine Zustimmung erzwungen ist.
6. **Spieltest** nach Kap. 4.3 der Spielvision, `lauf` vorher/nachher (Ökosystem unverändert).

Schätzung: 5–7 Abende.

## Offene Fragen

- Was tut die Spielfigur ohne Auftrag? Vorschlag: nur dringende Bedürfnisse selbst stillen.
- Gehören gesammelte Stapel der Spielfigur oder allen? Vorschlag für M1: alles gemeinsam, Besitz ab M2.
