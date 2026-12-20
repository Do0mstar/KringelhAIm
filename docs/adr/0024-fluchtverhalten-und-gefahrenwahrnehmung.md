# Fluchtverhalten und Gefahrenwahrnehmung (Phase 6)

Phase 6 des Tierplans (`docs/plan-jaeger.md`). Heute flieht ein Tier nur in eine Richtung: weg vom nächsten Räuber, den es
wahrnimmt, Schritt für Schritt zum Nachbarn mit dem größten Abstand (`StepAway`), mit halber Schrittzeit, bis es erschöpft
ist. Deckung, ein Ausgang aus der Ecke, ein gemerkter Gefahrenort oder eine Raubtiermarke spielen keine Rolle. Zwischen
zwei Entscheidungen folgt `Act` dem Ziel am echten Standort (Verstoß gegen Grundregel 1, offener Punkt aus Phase 3.1).
Gefahrenorte und Raubtiermarken werden schon angelegt, wirken aber noch nicht; einen Alarmgeruch gibt es nicht.

Der Entwurf baut auf Phase 5 (ADR 0022, Branch `claude/phase5-waldkauz`) auf. Es gelten die Grundregeln aus ADR 0020:
Entscheidungen lesen nur Wahrnehmung und Gedächtnis, Erinnerungen dürfen falsch sein, Scheitern ist erlaubt und steht im
Log. Alle Zahlen sind vorläufige Startwerte; abgestimmt wird in Phase 9. Nichts wird nachgestellt, um einen Bestand zu retten.

**Status: Entwurf (20.12.2026).** Die offenen Fragen (a–i) am Ende der Punkte entscheidet Adrian, dann wird gebaut. Noch
nichts gebaut. Nummer 0024, weil 0023 auf dem offenen Branch `claude/project-thread-ye2v3l` (Bauregeln) liegt.

Reihenfolge beim Bauen: 1 → 2 → 3 → 4 → 5, danach entscheidet die Messung über 6. Nach jedem Schritt `fluchtbefund` (neu),
`jagdbefund`, `jaeger`, `referenz` und `leistung` vorher/nachher messen; Änderungen an der Darstellung zusätzlich
`pruefen.ps1 --messen`.

## 1. Zwei Entscheidungen lang wirklich wahrnehmen (Verfolgen und Flucht)

Heute merkt sich `Decide` das Ziel in `TargetCreature`; `Act` liest danach bei jedem Schritt `target.Field` und prüft
`Alive`. Ein Jäger weiß so sofort, dass Beute außer Sicht gestorben ist, und läuft ihr hinterher, auch wenn er sie längst
nicht mehr sieht; ein fliehender Hase weicht dem echten Standort des Fuchses aus, obwohl er ihn nicht mehr wahrnimmt
(ADR 0020, Regel 1). Bei der Flucht zählt zusätzlich nur der letzte gesehene Ort (`LastThreat.Field`), nicht die Richtung.

**Entscheidung.**
- Vor jedem Schritt, solange `TargetCreature` gesetzt ist, prüft das Tier nach denselben Sinnen wie in `Perceive`
  (Sichtkegel, Licht, Deckung, Gehör nach Lautstärke, Geruch an der Nase), ob es das Ziel noch wahrnimmt
  (`PerceivesCreature`). Nur dann ist der aktuelle Standort des Ziels die Richtschnur.
- Wird das Ziel nicht mehr wahrgenommen, wird `TargetCreature` gelöst und aufs Kurzzeitgedächtnis umgeschaltet:
  Flucht zum vermuteten Ort des Räubers, Jagd zum vermuteten Ort der Beute (`Predict`). Ein totes oder verschwundenes Ziel
  ist für das Tier einfach nicht mehr da; es merkt es erst am vermuteten Ort („verliert die Spur“, Log).
- Für den Räuber gilt dieselbe Vermutung wie für die Beute: ein Feld weiter in seiner letzten Laufrichtung (`Predict`),
  nicht mehr nur der letzte Standort.
- Gilt für Jäger und Beute (Tiere und Förmlinge als Beute). Kein `Alive`-Blick mehr aus `Act`.

**Alternativen.** Die Prüfung nur einmal je Entscheidung (billiger, verletzt aber Regel 1 zwischen zwei Entscheidungen);
Wahrnehmung in jedem Tick (zu teuer, `DecisionInterval` 10–13 Ticks ist Absicht).

**Offene Fragen an Adrian.**
- (a) Soll die Prüfung je Schritt für Jäger und Flucht gleich gelten? (Empfehlung: ja, ein Weg für beide.)

## 2. Flucht mit Ausdauer, Deckung und Ausgang

Heute wählt `StepAway` unter den betretbaren Nachbarn den mit dem größten Abstand zum Räuber (bei Gleichstand den ersten),
rennt immer (halbe Schrittzeit, bis `Tiredness >= Exhausted` 0,9: dann nur noch gehen) und läuft auch an einer Uferkante,
einer Wand oder in eine Ecke, aus der es nur zurück zum Räuber geht.

**Entscheidung.**
- **Ziel der Flucht:** nicht „für immer weg“, sondern ein sicherer Ort: ein Feld mit Deckung ab `HideCover` (Start 0,5)
  in erreichbarer Nähe, sonst so weit weg, bis der Räuber aus der Wahrnehmung verschwunden ist und noch `FleeExtraSteps`
  (Start 2) Schritte weiter. Ein Tier, das in Deckung steht und den Räuber nicht mehr wahrnimmt, bleibt dort stehen
  (ducken), bis das Kurzzeitgedächtnis abläuft. Deckung senkt schon Sicht und Zugriffschance (`CoverHide`, 0,6);
  wer duckt, bleibt darin stehen. Es flieht nur vor dem, was es wahrnimmt oder erinnert.
- **Deckung:** Beim Wählen des nächsten Feldes zählt neben dem Abstand zum Räuber die Deckung des Feldes (`CoverMap`,
  was das Tier im Sichtkegel sieht, plus eigenes Feld). Ein Schritt auf ein Feld mit höherer Deckung ist besser als einer
  ins Freie, wenn er nicht näher an den Räuber führt (`CoverBonus`, Start 1,5 Felder).
- **Ausgang:** Jeder betretbare Nachbar wird geprüft, ob er selbst einen Ausgang hat (einen betretbaren Nachbarn, der
  nicht näher am Räuber liegt). Ein Schritt in eine Sackgasse fällt weg, solange es einen Nachbarn mit Ausgang gibt. Hat
  keiner einen Ausgang, wählt das Tier den mit dem größten Abstand und bleibt berechenbar gefangen (Log: „in die Enge
  getrieben“). Es wird nicht versteckt; es ist Scheitern mit Ursache.
- **Ausdauer:** Gerannt (halbe Schrittzeit, doppelter Verbrauch, `RunTiring` 4) wird nur, solange der Räuber in
  Wahrnehmung ist und näher kommt oder höchstens `FleeRunShare` der eigenen Wahrnehmungsweite entfernt ist (Start 0,5).
  Sonst geht das Tier zügig weg (normale Schrittzeit). Erschöpft (`Exhausted` 0,9) geht es wie bisher nur noch. Ein
  erinnerter oder nur gerochene Räuber kostet kein Rennen (heute schon so bei gerochener Gefahr: ausweichen, nicht
  rennen).
- **Ausweichen vor Schlechtem:** Schritte auf ein Feld mit Raubtiermarke oder in einen gemerkten Gefahrenort werden
  beim Fliehen nach denselben Regeln wie in den Punkten 4 und 5 gemieden.
- Log (`LogTopic.Tiere`, hinter `Log.On`): Fluchtbeginn mit Abstand und Grund (gesehen/gehört/gerochen/erinnert), Laufart,
  Ducken in Deckung, Sackgasse.

**Alternativen.**
- Flucht nur nach Abstand (heute) und Ausgang erst bei Stillstand prüfen: weniger Umbau, aber Tiere laufen weiter in
  Sackgassen und in die offene Fläche.
- Einen Fluchtweg über mehrere Felder im Voraus planen (Breitensuche): schöner, kostet aber Rechenzeit in der heißesten
  Schleife; ein Schritt mit Ausgangsprüfung ist billig und reicht für den Anfang.

**Offene Fragen an Adrian.**
- (b) Reicht sichtbare Deckung (eigenes Feld und Nachbarfelder) als Ziel, oder sollen Tiere auch gemerkte Deckung
  ansteuern? (Empfehlung: sichtbare Deckung, Grundregel 1.)
- (c) Sollen Förmlinge dieselbe Fluchtregel bekommen (Ausgang, Deckung, Ausdauer)? Sie fliehen heute schon mit `Flee`,
  sehen aber noch rundum ohne Deckung und Licht (ADR 0018). (Empfehlung: ja, dieselbe Schrittregel; ihre Sinne kommen
  später.)

## 3. Wachsamkeit statt Fehlalarm

Heute löst jeder wahrgenommene Räuber Flucht aus, sobald sein Abstand den Fluchtnutzen über den anderer Handlungen hebt
(`UtilityEvaluator`: 2,5 × (1 − Abstand / (Wahrnehmungsweite + 1))). Wer fast rundum sieht (Hase 350°, Reh 320°, Maus
300°), bemerkt einen Räuber früh und flieht auch dann, wenn der nur vorbeizieht oder sich entfernt. Das kostet Futterzeit,
Müdigkeit und Nahrung – der Fehlalarm der Rundumseher (offener Punkt aus Phase 2).

**Entscheidung.**
- **Annäherung:** Ein wahrgenommener Räuber gilt als nahe, wenn er höchstens `FleeRunShare` (0,5) der eigenen
  Wahrnehmungsweite entfernt ist oder seit der letzten Wahrnehmung näher gekommen ist (Abstand jetzt < Abstand in
  `LastThreat`; beim ersten Sehen gilt er als sich nähernd). Nur dann wählt das Tier die Handlung Flucht (Bewegung
  nach Punkt 2).
- **Wachsam (`ActionKind.Alert`):** Ist der Räuber weiter weg und kommt nicht näher, bleibt das Tier stehen, dreht den
  Blick zum Räuber und frisst nicht. Die Lust auf Fressen, Trinken und Schlafen ist gedrosselt (`AlertDamp`, Start 0,4;
  Schlaf 0), Wachsam hat einen festen Nutzen (`AlertWeight`, Start 0,4). Wachsam kostet Zeit und Futter, aber kein Rennen
  und keine Müdigkeit. Es endet, sobald der Räuber aus der Wahrnehmung ist, nah kommt oder `AlertMaxHours` (Start 0,5
  Spielstunden) um sind; danach kehrt das Tier zu seiner Tätigkeit zurück, solange der Räuber nicht näher kommt.
- **Nähe schlägt alles:** Kommt der Räuber näher oder unterschreitet er die Schwelle, gewinnt Flucht wie bisher, auch
  gegen großen Hunger oder Durst (bestehende Regel bleibt).
- **Kein Schlaf bei Gefahr in Sicht:** Ein wahrgenommener Räuber weckt auch aus dem Schlaf; das gilt weiter.
- Wachsam ist eine eigene Handlung, damit sie im Infofenster und in der Entwickleransicht sichtbar ist (ADR 0017);
  eigene Darstellung im Spiel erst, wenn die Tiere wieder gezeichnet werden (keine neue Grafik in Phase 6).
- Log: Wachsam mit Abstand; Fluchtbeginn mit Grund.

**Alternativen.**
- Nur die Fluchtschwelle erhöhen (Flucht erst ab halber Reichweite): billiger, aber das Tier frisst seelenruhig weiter,
  statt wachsam zu sein; der Fehlalarm kostet dann gar nichts.
- Wachsamkeit als Modifikator ohne eigene Handlung (Fressen halbiert): weniger Code, aber nicht sichtbar und schlechter
  zu messen.

**Offene Fragen an Adrian.**
- (d) Wachsam als eigene Handlung (Empfehlung) oder nur das Fressen drosseln?
- (e) Soll Wachsam nach `AlertMaxHours` von selbst enden (Empfehlung), oder anhalten, solange der Räuber in Sicht ist?

## 4. Gefahrenorte wirken

`PlaceKind.Danger` wird seit Phase 3 angelegt (ADR 0019): Artgenossen, die einen Riss wahrnehmen (Sicht oder Laut),
und wer knapp entkommt, merken sich die Stelle (höchstens 2 je Tier, geerbt). `PlaceValue` gibt ihnen heute immer 1,
und niemand liest sie. Zugleich stirbt die Feldmaus in allen Referenzläufen aus (gefressen); sie soll Schutz gegen Jäger
mit Ortsgedächtnis bekommen (Plan, Phase 6).

**Entscheidung.**
- **Meiden:** Solange ein Tier nicht hungert (`Hunger < StarvingFrom`) oder kritisch dürstet, zieht es beim Umherziehen,
  Suchen und auf der Flucht keinen Schritt in Richtung eines gemerkten Gefahrenortes, der näher als seine Sichtweite
  liegt, und tritt nicht auf ihn. Es kennt die Stelle aus dem Gedächtnis; es muss sie nicht sehen (Regel 2: die Stelle
  kann längst ungefährlich sein). Bei großem Hunger oder Durst überwiegt Futter bzw. Wasser (wie fremdes Revier, ADR 0022).
- **Wachsamer:** Liegt ein Gefahrenort innerhalb der eigenen Sichtweite, flieht das Tier früher: für die
  Annäherungsregel (Punkt 3) zählt `FleeRunShare + DangerVigilance` (Start 0,5 + 0,2) statt 0,5. Es schaut sich öfter um
  (`LookAroundChance` mal `DangerLookFactor`, Start 1,5).
- **Verfall:** Die Stärke eines Gefahrenortes halbiert sich alle `DangerHalfLifeDays` (Start 3 Tage). Unter
  `ForgetBelow` (0,1) wird er vergessen. Ein Ort, an dem das Tier eine Entscheidung ohne wahrgenommene Gefahr verbringt
  (eigenes Feld oder Nachbar), verliert die Hälfte seiner Stärke (`DangerSafeDrop` 0,5, einmal je Besuch wie beim leeren
  Futterort): Die Erinnerung wird durch eigene Erfahrung korrigiert und darf dabei falsch bleiben.
- **Sichtbares Merken und Prüfen:** `SeenPlaces` gilt künftig für alle Arten von Orten, nicht nur für Wasser, damit ein
  Gefahrenort in Sicht nicht blind gemieden wird, wenn er längst verfallen ist. Die Prüfung kostet nur für Tiere mit
  Gefahrenorten etwas; messen.
- Gilt für Tiere und Förmlinge mit Gefahrenorten; Förmlinge legen bisher keine an.
- Log: Gefahrenort gemieden, Gefahrenort vergessen.

**Alternativen.**
- Gefahrenorte dauerhaft behalten: einfach, macht alte Rissplätze aber zu Dauer-Sperrgebieten, obwohl dort längst wieder
  gejagt werden kann; widerspricht dem Sinn des Verfallens.
- Nur die Fluchtschwelle senken, ohne Meiden: ändert am Ort selbst nichts.

**Offene Fragen an Adrian.**
- (f) Verfall (Halbwertszeit 3 Tage) und Löschen bei sicherem Besuch (Empfehlung), oder Gefahrenorte dauerhaft behalten?
- (g) Sollen Gefahrenorte nur Artgenossen der Beute schützen (heute so angelegt) oder auch andere Arten, die den Riss
  wahrnehmen? (Empfehlung: erst Artgenossen; andere Arten riechen das Aas und finden den Kadaver selbst.)

## 5. Beute meidet Raubtiermarken

Fuchs, Wolf, Dachs und Baummarder setzen seit Phase 5 Reviermarken am Boden (ADR 0022, Punkt 6; ein Kanal je Art).
Artgenossen meiden fremde Marken bereits; Beute achtet noch nicht darauf (offener Punkt, ADR 0022 f). Marken treiben
nicht mit dem Wind, halten rund 3 Tage und werden vom Regen ausgewaschen.

**Entscheidung.**
- **Riechen:** Eine Beuteart riecht an der Nase (eigenes Feld und sechs Nachbarn, wie alle Gerüche) die Markenkanäle ihrer
  Räuber, sofern sie über `MarkNotice` (0,3) liegen. Die Leseregel gibt es schon (`MarkAt`), es kommt kein neuer Kanal
  dazu. Neu: `ScentField.PredatorMarkChannels(Art)` liefert die Kanäle der Arten, die diese Art jagen und markieren.
  In `Perception` stehen `ThreatMarkField` und `ThreatMarkStrength`.
- **Meiden:** Solange eine Raubtiermarke an der Nase ist, zieht das Tier beim Umherziehen und Suchen nicht auf das
  markierte Feld und nicht in seine Richtung und wertet das Feld auf der Flucht als schlechten Schritt (wie eine
  Sackgasse). Fressen und Trinken dort nur, wenn es hungrig (`StarvingFrom`) oder kritisch dürstig ist; die Marke ist
  ein Warnhinweis, kein Befehl.
- **Keine Panik:** Eine Marke allein löst keine Flucht aus; sie kann von einem Räuber stammen, der längst woanders ist
  (Grundregel 2). Wer den Räuber selbst wahrnimmt, flieht nach den Punkten 2 und 3.
- Welche Beute welche Marken riecht, ergibt sich aus dem Fraßnetz: Fuchs gegen Hase, Maus, Ente; Wolf gegen Reh,
  Wildschwein, Hase; Marder gegen Eichhörnchen, Maus; Dachs gegen Maus.
- Log: Raubtiermarke gewittert (nur hinter `Log.On`).

**Alternativen.**
- Marken je Feld als eigene Karte führen: mehr Speicher, kein Nutzen gegenüber dem vorhandenen Kanal.
- Marken auch als Gefahrenort ins Ortsgedächtnis übernehmen: würde die Marke über ihren Zerfall hinaus erinnern; der
  Geruch reicht und ist billiger.

**Offene Fragen an Adrian.**
- (h) Reicht Meiden und Wachsamkeit an der Nase, ohne Panik und ohne Gedächtnis (Empfehlung)?

## 6. Alarmgeruch (nur wenn es sich lohnt)

Plan und ADR 0022 sehen vor: Ein fliehendes Tier hinterlässt Angstgeruch, Artgenossen werden wachsam. Es ist der
letzte Schritt: Er kostet einen weiteren Geruchskanal und wirkt vor allem auf andere Tiere, nicht auf den Fliehenden
selbst. Deshalb wird er nur gebaut, wenn die Messung nach den Punkten 1–5 zeigt, dass Beutearten davon profitieren, und
wieder entfernt, wenn er nichts messbar verbessert oder das Budget in `docs/leistung.md` sprengt.

**Entscheidung (Vorschlag).**
- **Ein gemeinsamer Kanal „Angst“** im Geruchsfeld (wie „Aas“), keine Kanäle je Art. Er zählt damit rund 0,005 ms je
  Tick und einen Kanal Speicher. (Alternative: je Beuteart ein eigener Kanal, sechsmal teurer; dann warnt nur die
  eigene Art.)
- **Abgabe:** Jedes fliehende Tier (Tiere, die `Flee` ausführen und rennen) gibt `Körpermasse × AlarmRate` (Start 1 je
  Stunde) in die Luft und halb so viel auf den Boden ab, solange es flieht. Transport, Wind, Regen und Wasser wie beim
  übrigen Geruch (ADR 0021); Halbwertszeiten zunächst die allgemeinen (Luft 1,5 h, Boden 8 h), Feineinstellung in
  Phase 9. Der Kanal wird nicht von Raubtieren und nicht von Förmlingen abgegeben.
- **Aufnahme:** Beutearten (alle mit Räubern im Fraßnetz) riechen den Kanal an der Nase über ihrer normalen Riechschwelle
  (`Perception.AlarmField`, `AlarmStrength`). Wer Alarm riecht, wird wachsam, ohne sofort zu fliehen: Fressen, Trinken
  und Schlafen sind gedrosselt (`AlarmDamp`, Start 0,5; Schlaf bleibt erlaubt, wenn das Tier schon schläft), und der
  nächste Schritt führt nicht zur vermuteten Quelle. Erst ein wahrgenommener Räuber löst Flucht aus (Punkte 2 und 3).
- **Nur Beute:** Raubtiere reagieren nicht auf den Kanal (sie riechen ihre Beute ohnehin über deren Körperkanal).
- Log: Alarm gerochen (vermutete Quelle).

**Alternativen.**
- Kein Alarmgeruch in Phase 6: Die Punkte 1–4 sind die tragenden Mechaniken; der Alarm ist Zusatz und kann auch nach
  Phase 9 als eigener kleiner Versuch kommen.
- Kanal je Beuteart: genauer („nur Artgenossen“), aber sechsmal so teuer; erst sinnvoll, wenn der gemeinsame Kanal zu
  viele Fehlalarme zwischen Arten erzeugt.

**Offene Fragen an Adrian.**
- (i) Überhaupt bauen, und wenn ja: gemeinsamer Kanal für alle Beutearten (Empfehlung, wenn die Messung Nutzen zeigt)
  oder je Art? Erst nach den Messungen der Punkte 1–4 entscheiden.

## Messung und Prüfung

- **Neuer Befund `fluchtbefund`** im Runner (wie `jagdbefund`, aber für Beute): je Art und Lauf Fluchtbeginn (Grund,
  Abstand), gerannte und gegangene Schritte, Müdigkeit am Ende der Flucht, Fluchten in Deckung beendet, Ducken,
  Sackgassen, Wachsam-Entscheidungen und -Dauer, gemiedene Gefahrenorte und Raubtiermarken, Fluchten mit/ohne Alarm;
  dazu die bestehenden Zahlen aus `jaeger`, `referenz` und `lauf`. Er zählt außerdem, wie oft ein Ziel zwischen zwei
  Entscheidungen aus der Wahrnehmung verschwindet (Punkt 1).
- **Teststand** (`Auswertung/Teststand`): Szenarien Hase mit Fuchs in Deckung (Flucht endet in Deckung), Hase am Ufer
  (Sackgasse wird gemeldet, nicht versteckt), erschöpfter Hase (geht, wird gefasst), Räuber zieht vorbei (wachsam statt
  Flucht), Gefahrenort (meiden, verfallen, bei sicherem Besuch schwächer), Fuchsmarke (meiden), Alarmgeruch (Artgenosse
  wird wachsam).
- **Funktionstests** in `sim/Kringelheim.Sim.Tests` je Punkt (`FlightTests`, `DangerPlaceTests`, `ThreatMarkTests`,
  `AlarmScentTests`), dazu die bestehenden Grundregel-Tests (`RaeuberStirbtAusserSicht`, Jäger-Tests).
- **Leistung:** Der Fluchtschritt prüft höchstens 6 Nachbarn × 6 Ausgänge; das läuft nur, solange ein Tier flieht.
  Vorher/nachher `leistung --tage 4`, Budget in `docs/leistung.md`. Geruchskanal nur, wenn Punkt 6 gebaut wird.
- **Erwartung:** Flucht kostet weniger Müdigkeit bei Fehlalarmen (Punkt 3) und endet öfter in Deckung (Punkt 2), was
  Zugriffe für Jäger schwerer macht; Gefahrenorte und Raubtiermarken schützen Beute zusätzlich. Ob das reicht, um
  Feldmaus und Waldkauz zugleich zu helfen, ist offen und wird gemessen, nicht nachgestellt (Balancing Phase 9).

## Folgen

- Neue Handlung `Alert` („Wachsam“) und neue Begriffe in `CONTEXT.md`: Flucht, Wachsamkeit, Alarmgeruch; Gefahrenort und
  Reviermarke ergänzt.
- Neue Artwerte sind nicht nötig; die Schwellen sind Systemwerte (`CreatureSystem`/`UtilityEvaluator`) wie bisher.
  Sollte sich in Phase 9 zeigen, dass Arten unterschiedlich ausdauernd sind, kommt ein Artwert `fleeDurance` dazu.
- Neue Felder in `Perception`: `ThreatMarkField`, `ThreatMarkStrength`, `AlarmField`, `AlarmStrength` (die letzten
  beiden nur, wenn Punkt 6 gebaut wird).
- Jeder Punkt kommt als eigener Commit mit Test und Messung; Punkt 6 zuletzt und nur nach Messung.
