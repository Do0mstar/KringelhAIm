# Jagdweisen, Fliegen, Tagesrhythmus und Reviermarken (Phase 5)

Phase 5 des Tierplans (`docs/plan-jaeger.md`): artspezifische Verhaltensweisen. Anlass ist der Befund zum Waldkauz
([messungen/2026-12-18-phase5-waldkauz.md](../messungen/2026-12-18-phase5-waldkauz.md)). Er fängt 0,33 statt der
nötigen 0,51 Mäuse je Tag. Nur 36 % der Zugriffe treffen, im Winter 20 %. Fehlgriffe sperren rund 22 % seiner Suchzeit.
Die Erfolgschance hängt nicht davon ab, ob die Beute ihn bemerkt hat. Gelände kostet höchstens etwa 15 % der Zugriffe.
Einen Tagesrhythmus gibt es nicht.

Adrian hat den Umfang am 18.12.2026 freigegeben. Dieser Entwurf legt fest, wie die sechs Punkte gebaut werden. Alle
Zahlen sind vorläufige Startwerte; abgestimmt wird in Phase 9. Es gelten die Grundregeln aus ADR 0020: Entscheidungen
lesen nur Wahrnehmung und Gedächtnis, Scheitern ist erlaubt und steht im Log.

**Status: angenommen (18.12.2026).** Adrian hat die offenen Fragen a–h am 18.12.2026 mit „ja zu allem“ im Sinne der
Empfehlungen entschieden; die Entscheidungen stehen am Ende jedes Punkts. Werte bleiben Startwerte bis Phase 9.

Reihenfolge beim Bauen: 1 → 2 → 3 (wirken direkt auf den Befund), dann 5, dann 4, zuletzt 6. Nach jedem Schritt
`jagdbefund` und `jaeger` vorher und nachher messen.

## 1. Überraschung beim Zugriff (alle Jäger)

**Entscheidung.** Die Erfolgschance eines Zugriffs bekommt einen Faktor für die Aufmerksamkeit der Beute:

| Zustand der Beute beim Zugriff | Faktor (Start) |
|---|---|
| schläft | 1,8 |
| wach, hat den Jäger nicht wahrgenommen | 1,5 |
| hat den Jäger wahrgenommen, flieht noch nicht | 1,0 |
| flieht | 0,6 |

`Chance = Geschick × Deckung × Schnee × Aufmerksamkeit`, höchstens 0,95.

- „Wahrgenommen“ heißt: Der Jäger war in der letzten Wahrnehmung der Beute ihr `Threat` oder steht als frische
  Gefahr in ihrem Kurzzeitgedächtnis (`LastThreat`). Die Beute muss ihn also nach den Regeln aus ADR 0018/0021
  gesehen, gehört oder gerochen haben.
- Die Erfolgschance ist Physik, keine Entscheidung. Deshalb darf sie den Zustand der Beute lesen. Der Jäger selbst
  entscheidet weiter nur aus seiner Wahrnehmung.
- **Anschleichen:** Damit Überraschung möglich wird, rennt ein Jäger nicht mehr sofort los. Je Jagdweise
  (siehe Punkt 3) geht er bis auf 2 Felder heran und rennt erst dann oder sobald die Beute flieht. Rennen ist laut
  (volle Hörweite), Gehen halb so laut (`WalkLoudness`).
- Mit der heutigen Verteilung beim Waldkauz (65 % fliehend, 11 % schlafend, 24 % unbemerkt) liegt der mittlere
  Faktor bei 1,01. Die Mechanik ändert also für sich nichts. Mehr Fänge gibt es erst, wenn das Anschleichen wirkt:
  Dann fliehen weniger Mäuse, und ihr Geschick muss nicht nachgestellt werden.
- Log (`LogTopic.Tiere`, hinter `Log.On`): Zugriff mit Zustand der Beute und Chance.

**Alternativen.**
- Fester Bonus für Ansitzjäger, ohne Blick auf die Beute: einfacher, verstößt aber gegen den Gedanken von ADR 0020,
  weil die Beute dann nichts dafür kann, ob sie entkommt.
- Fluchtvorsprung statt Faktor: Die Beute bekommt beim Bemerken einen Schritt Vorsprung. Das wäre genauer, braucht
  aber Bewegung zwischen den Feldern und ist mehr Umbau.

**Entschieden (a).** Auch der Wolf schleicht kurz an (Hetze ab 4 Feldern, Punkt 3). Förmlinge als Jäger bekommen
dieselbe Regel, sobald sie jagen.

## 2. Jagen nach Gehör, Beute unter dem Schnee

Heute wird eine Maus unter dem Schnee ganz normal gesehen; nur beim Zugriff zählt der Schnee (`SnowHide` 0,8).
Das widerspricht Grundregel 1: Was unter dem Schnee lebt, kann man nicht sehen.

**Entscheidung.**
- **Unter dem Schnee unsichtbar:** Bei Arten mit `underSnow` und einer Schneedecke ab 0,3 auf ihrem Feld fällt das
  Sehen weg. Sie sind nur noch zu hören, wenn sie sich bewegen, und das gedämpft (Hörweite × 0,7).
- **Wer die Beute hört, trifft sie auch unter dem Schnee:** Hat der Jäger die Beute in der letzten Wahrnehmung nur
  gehört, wirkt die Schneedecke beim Zugriff schwächer: `SnowHide` 0,3 statt 0,8.
- Wer gut hört, kann so jagen (beim Zugriff zählt die Art, nicht der einzelne Wurf): Gehör ab 9 (`CreatureSystem.HearUnderSnowFrom`), also Waldkauz (12) und Fuchs (9,
  Mäuseln); kein eigener Artwert.
- Der Waldkauz hat Gehör 12, die Maus wird gehört, wenn sie sich bewegt. Eine schlafende Maus unter Schnee findet
  niemand; das ist gewollt.

**Alternativen.**
- `hearsUnderSnow` aus dem Gehör ableiten (ab 9): spart einen Artwert, ist aber verdeckt. Würde Fuchs (9) und
  Waldkauz (12) treffen, Wolf (8) nicht.
- Nur `SnowHide` für Hörjäger senken, Sehen unverändert lassen: kleinster Umbau, verstößt aber weiter gegen
  Grundregel 1.

**Entschieden (b).** Aus dem Gehör abgeleitet (ab 9). Ob der Winter für Marder und Dachs zu hart wird, wird gemessen,
nicht nachgestellt.

## 3. Jagdweise und Erholung nach dem Fehlgriff (Artwerte)

**Entscheidung.** Zwei neue Artwerte in `tiere.json`:

- `huntStyle`: wie ein Jäger an die Beute herangeht.
  - **Ansitz:** wartet oder streicht lautlos, greift aus kurzer Entfernung. Seine Schritte sind nicht zu hören
    (Lautstärke 0 im Flug).
  - **Pirsch:** geht heran, rennt erst auf 2 Felder oder wenn die Beute flieht.
  - **Hetze:** schleicht kurz an und rennt ab 4 Feldern, verfolgt dann ausdauernd.
- `huntRecovery`: Tage Pause nach einem Fehlgriff (heute fest 0,15 für alle).

| Art | Jagdweise | Erholung (Tage, Start) |
|---|---|---|
| Waldkauz | Ansitz | 0,04 (rund 1 Stunde) |
| Baummarder | Pirsch | 0,10 |
| Fuchs | Pirsch | 0,10 |
| Dachs | Pirsch | 0,15 |
| Wolf | Hetze | 0,25 |

Fehlt der Wert, gilt der heutige (Hetze, 0,15). Artdaten werden beim Laden geprüft wie das Gedächtnis
(Erholung 0 bis 1 Tag).

**Alternativen.** Erholung aus der Müdigkeit ableiten (ein Fehlgriff macht müde, Weiterjagen erst unter einer
Schwelle). Das wäre einheitlicher, verschiebt aber den Schlaf aller Jäger und kommt Punkt 5 in die Quere.

**Entschieden.** Jagdweisen wie in der Tabelle; Fehlt der Wert, gilt Hetze mit 0,15 Tagen.

## 4. Fliegen (Bewegungsmodell) und Abgrenzung Klettern

**Entscheidung.** Neuer Artwert `flies` (ja/nein) neben dem bestehenden `swims`: Waldkauz und Stockente fliegen.
Ein fliegendes Tier:

- überquert Wasser jeder Tiefe und Steilstufen; Wände von Bauplätzen überfliegt es auch. Felder mit Häusern meidet es
  (Nachtrag beim Bauen: Ein Schritt endet immer auf dem Feld, und auf Dächern sitzen Tiere bisher nicht).
- landet nur auf Wasser, wenn es auch schwimmt (Wasservögel wie die Ente). Ein Waldkauz überquert Wasser nur: Über Wasser schläft
  er nicht; gewinnt dort Schlafen, fliegt er erst zum nächsten Landfeld.
- bleibt in seinem Höhenbereich (`elevation`). Es gibt keine dritte Dimension: Fliegen ändert, wohin ein Tier kommt,
  nicht, was es sieht.
- Bäume behindern nicht; die Deckung wirkt beim Sehen und beim Zugriff weiter wie bisher.
- kostet nicht mehr Energie als Gehen. Der Waldkauz ist mit `stepTicks` 4 schon schnell, sein Verbrauch steckt in
  `hungerRate`.
- hinterlässt im Flug keine Duftspur am Boden (ADR 0021), wohl aber Körpergeruch in der Luft.

Der Befund sagt: Fliegen allein bringt höchstens etwa 15 % mehr Zugriffe. Es kommt deshalb nach den Punkten 1–3.

**Klettern (Baummarder, Eichhörnchen): nicht in Phase 5.** Nur abgegrenzt: Klettern hieße Schutz in Bäumen vor
Bodenjägern und Jagd auf Eichhörnchen im Gehölz. Der Marder verhungert (laut `jaeger` 162 von 171 Toten in zwei
Jahren) und fängt nur 0,07 Beute je Tag; vor dem Klettern soll ein eigener Befund wie beim Waldkauz zeigen, woran
das liegt (`jagdbefund --art marder`). Als offener Punkt eingetragen.

**Alternativen.**
- Höhe als echte Dimension (Flughöhe, Sicht von oben): mehr Sicht, aber Umbau von Wahrnehmung und Darstellung, und
  der Befund zeigt kein Sichtproblem (Beute ist 54 % der Zeit in Sicht).
- Ansitz als Sichtbonus (+2 Felder auf einem Baum): einfach. Offen, ob es nötig ist, wenn Überraschung (Punkt 1)
  wirkt.

**Entschieden (c, d).** Die Ente fliegt und schwimmt; nur Wasservögel landen auf Wasser. Godot zeigt fliegende Tiere
in der Bewegung etwas über dem Boden mit einem Schatten darunter. Klettern kommt als eigene ADR nach dem Befund zum
Marder.

## 5. Tagesrhythmus je Art

Heute schlafen Tiere nur nach Müdigkeit (ab 0,35, bis fast 0). Die Tageszeit dämpft nur die Handlungen
(`Wakefulness`). Waldkauz und Maus sind zu jeder Stunde 53–79 % wach.

**Entscheidung.** Schlafdruck aus Müdigkeit und Tageszeit:

- **Einschlafen:** ab `Müdigkeit ≥ 0,1 + 0,4 × Wachheit`. In der Ruhezeit der Art (Wachheit 0) reicht schon wenig
  Müdigkeit, in der Aktivzeit (Wachheit 1) erst 0,5.
- **Aufwachen:** wenn die Müdigkeit verbraucht ist **und** die Wachheit über 0,4 liegt. Bis dahin döst das Tier
  weiter, auch ausgeschlafen.
- **Ausnahmen:** Ein dösendes Tier wacht auf bei Gefahr in der Wahrnehmung (wie heute), bei kritischem Durst
  (`CriticalThirst`) oder großem Hunger (`StarvingFrom`). Hunger wiegt also mehr als Rhythmus.
- **Förmlinge** (Nachtrag beim Bauen): Sie stehen schon bei Hunger oder Durst ab 0,6 auf, und bei kritischem Durst oder
  größtem Hunger schlafen sie auch müde nicht weiter. Sonst verdursteten in Seed 2 vier von fünf, weil sie 12 Stunden
  schliefen und ihr Wasser oft erst suchen müssen (Tiere haben dafür Zuschläge auf Trinken und Fressen).
- Aktivzeiten bleiben die heutigen (`activity`: Day, Night, Dusk, Always). Dämmerungsaktive haben zwei Spitzen.
- Im Schlaf sinkt der Verbrauch wie heute.

Erwartung: Nachtaktive schlafen tagsüber, tagaktive nachts. Ein Nachtjäger trifft nachts auf wache Beute,
tagsüber auf schlafende (Überraschung, Punkt 1). Messen mit dem Tagesgang aus `jagdbefund`.

**Alternativen.** Eine feste Schlafzeit je Art (Uhrzeit von bis): einfach, aber starr. Bei Hunger würde ein Tier
nicht aus dem Rhythmus fallen.

**Entschieden (g).** Der Schlafdruck gilt auch für Förmlinge (eigener Commit nach den Tieren). Die Winterruhe bleibt,
wie sie ist.

## 6. Reviermarken (Geruch am Boden)

Pheromon-Plan vom 18.12.2026: Reviermarken in Phase 5, Alarmgeruch in Phase 6, Paarungsbereitschaft in Phase 7.

**Entscheidung.**
- **Eigener Kanal je markierender Art** im Geruchsfeld (ADR 0021), nur in der Bodenschicht. Er treibt nicht mit dem
  Wind und steigt nicht in die Luft. Halbwertszeit 3 Spieltage statt 8 Stunden; Regen wäscht wie bei der Duftspur.
- **Wer markiert:** erwachsene Füchse, Wölfe, Dachse und Baummarder. Etwa alle 2 Spielstunden im Wachsein eine
  Marke der Stärke 1 auf dem eigenen Feld, am Rand des eigenen Streifgebiets öfter (doppelt).
- **Eigenes Streifgebiet:** Jedes markierende Tier merkt sich ein Revierzentrum, den Mittelpunkt seiner gemerkten
  Orte (Gedächtnis, ADR 0019). Marken innerhalb von 6 Feldern davon (`MarkHomeRadius`; `territory` ist die Dichtegrenze und
  dafür zu klein) gelten als eigene, weiter weg als fremde. Die Unterscheidung kann falsch sein (Grundregel 2).
- **Wer meidet:** Artgenossen. Fremde Marken an der Nase senken beim Umherziehen die Lust, weiterzugehen; sie drehen
  ab. Bei Hunger überwiegt das Futter: Ein hungriges Tier jagt auch im fremden Revier.
- **Kosten:** 4 Kanäle × rund 0,005 ms je Tick (Messung Phase 4).

**Alternativen.**
- Marken je Tier statt je Art (wer war es?): genauer, aber ein Kanal je Tier ist zu teuer.
- Reviere als feste Flächen (Polygon): einfach zu zeigen, verstößt aber gegen Grundregel 1, weil niemand Grenzen
  kennt, die er nicht gerochen hat.

**Entschieden (e, f, h).** Der Waldkauz bleibt in Phase 5 ohne Revier; ein Schallkanal für Rufe kommt später
(offener Punkt). Beutetiere meiden Raubtiermarken erst in Phase 6. Das Geruchs-Overlay (Taste R) zeigt die
Reviermarken als eigene Kanäle.

## Folgen

- Neue Artwerte in `tiere.json`: `huntStyle`, `huntRecovery`, `flies`, `marks`. Beim Laden geprüft.
- Neue Begriffe in `CONTEXT.md`: Jagdweise, Überraschung, Fliegen, Schlafdruck, Reviermarke.
- `jagdbefund` zählt zusätzlich die Aufmerksamkeit der Beute beim Zugriff und die Schlafzeiten je Stunde (gibt es
  schon) zum Vergleich vorher und nachher.
- Jeder Punkt kommt als eigener Commit mit Test (`ISimSystem` oder Erweiterung von `CreatureSystem`) und Messung.
