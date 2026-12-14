# Roadmap Kringelheim (Stand 15.12.2026)

Gesamtplan aus drei Strängen: **Ökosystem** (Adrians Phasen 0–10), **Benutzeroberfläche** (ADR 0017, sechs Schritte)
und **Kampf/Begegnungen** (Entwurf 0.2 „Plan für das Kampfsystem“). Ideen aus den Arbeitsnotizen vom 14.12.2026 kommen
nach dem Ökosystem-Balancing. Alle Zeitangaben sind **Schätzungen** aus dem bisherigen Tempo, keine Zusagen.

## Grundsätze

- **Erst Mechanik, dann gemeinsames Balancing.** Während der Phasen 1–8 nur plausible vorläufige Werte.
  Jede Phase hat einen **Funktionstest** (tut die Mechanik, was sie soll?), das Balancing (bleibt das Ökosystem
  langfristig stabil?) kommt gebündelt in Phase 9.
- **Von Anfang an messen.** Nach jeder größeren Änderung derselbe Referenzlauf, Ergebnis automatisch archiviert,
  ohne nachzujustieren. So lässt sich später nachvollziehen, welche Mechanik eine Population kippen ließ.
- **Eine Phase, eine Änderung.** Neue große Themen (Geruch, Fliegen, Speicherformat) zuerst als ADR.
- **Ablauf je Schritt:** auf Adrians PC bauen, in Godot testen (Screenshots), nach Adrians OK PR und Merge.

## Zeitmaß

Ein **Abend** = ein, zwei größere Funktionen samt Test bei Adrian. Annahme: **2–3 Abende pro Woche**, davon etwa
zwei Drittel Ökosystem und ein Drittel GUI/Kampf. Engpass ist Adrians Testzeit, nicht das Programmieren: Die Cloud
kann vorarbeiten, gemergt wird trotzdem nur nach Test.

| Strang | Abende (Schätzung) |
|---|---|
| Ökosystem Phasen 0–8 | 13–20 |
| GUI Schritte 2–6 (Schritt 1 ist fertig) | 8–12 |
| Kampf Schritte 0–6 | 6–9 |
| **Summe bis zum Balancing** | **27–41**, also etwa 10–14 Wochen |
| Ökosystem Phasen 9–10 | Wochen, vor allem Rechenzeit und Ausprobieren |

Nur das Ökosystem allein wäre in 6–8 Wochen bis zum Beginn des Balancings machbar. Mit GUI und Kampf auf denselben
Abenden verschiebt sich das ausbalancierte Ökosystem eher auf **Ende März bis April 2027**. Die frühere Schätzung
„1–2 Monate“ galt nur für das Ökosystem.

## Etappen

### Etappe A · 15.12.–28.12.2026 (≈ 5 Abende)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| GUI | Schritt 1 testen und mergen (Branch `claude/gui-schritt-1`) | Adrians Test-OK |
| Ökosystem | **Phase 0** Teststand und Referenz-Archiv (läuft, Branch `claude/project-thread-8hapt3`) | Szenarien laufen in Sekunden, Referenzlauf landet automatisch in `docs/messungen/` |
| Ökosystem | **Phase 1** Hunger, Sättigung, Energiestoffwechsel (inkl. Jäger-Diagnose und Hysterese aus `plan-jaeger.md`) | ein Waldkauz gewinnt nach dem Fressen Energie; Zähler Sichtung → Versuch → Fang → Aufnahme |
| Kampf | Schritt 0 (Uhr prüfen, Tickdauer und Intervalllänge dokumentieren), **Schritt 1** reine C#-Kontaktfunktion mit zwei anonymen Zahlenprofilen, Schritt 2 Begegnungsphasen im Teststand | Abnahmetests „Phase 0“ grün (Rechenprobe 33/0 und 64 Ausdauer, Rückzug, Symmetrie, Gleichstand, Erschöpfung, keine Doppelereignisse); globale Tickrate unverändert |

### Etappe B · 29.12.2026–17.01.2027 (≈ 7 Abende)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| Ökosystem | **Phase 2** Wahrnehmung: Sehen, Hören, Riechen (Riechen zunächst ohne Wind) | Tier kennt nur, was es wahrnimmt; Deckung und Tageszeit wirken |
| Ökosystem | **Phase 3** Kurz- und Langzeitgedächtnis | versiegte Futterstelle: Tier sucht neu statt festzuhängen |
| GUI | Schritt 2 Werkzeugleiste mit `ToolState` | alle Werkzeuge per Maus, Tasten als Kürzel |
| GUI | Schritt 3 Infofenster neu | Bedürfnisse und Wissen eines Tiers als Worte sichtbar |
| Kampf | Schritt 4 Fang und Abbruch durch die Nahrungslogik (nach Phase 1) | vorgegebener Fang erzeugt genau eine Ressource, Energie einmal verbucht |
| Kampf | Schritt 3 (optional) Godot-Szene mit zwei Rehböcken oder Platzhaltern | Taumeln, Rückzug, Haltverlust ohne Zahlen erkennbar |
| Kampf | Schritt 5 Gegnerschätzung aus sichtbaren Signalen (ab Phase 2) | Nutzenbewertung ersetzt Testskript, keine verdeckten Gegnerwerte |

### Etappe C · 18.01.–21.02.2027 (≈ 12 Abende)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| Ökosystem | **Phase 4** Wind, Geruchstransport, Geruchsspuren (ADR zuerst, Overlay in Godot, Leistung messen) | Spur folgt dem Wind (ADR 0011), Tickbudget eingehalten |
| Ökosystem | **Phase 5** Artspezifisches Verhalten (Waldkauz hört/sieht, Marder riecht; Fliegen braucht ADR) | gleiche Szenarien zeigen je Art eigenes Verhalten |
| Ökosystem | **Phase 6** Flucht und Gefahrenwahrnehmung | Beute flieht vor wahrgenommenem Räuber, nicht vor versteckten |
| Kampf | Schritt 6 Vollintegration mit Phase 6: Räuber-Beute vom ersten Hinweis bis Flucht, Abbruch oder Nahrungsaufnahme | entkommene Beute: keine Ressource, Aufwand bleibt verbucht |
| GUI | Schritt 4 Dorfleiste, Schritt 5 Meldungen, Chronik, Statistik | Warnsymbole, Chronik- und Statistikfenster |

### Etappe D · 22.02.–14.03.2027 (≈ 6 Abende)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| Ökosystem | **Phase 7** Fortpflanzung und Populationsmechanik | Geburten kosten Energie, Bilanz Bestand = Geburten − Tode ± Wanderung geht auf |
| Ökosystem | **Phase 8** Statistik und automatisierte Empfindlichkeitsanalyse (Werte je Lauf überschreiben, ±10 %, 3×3-Matrix, JSON/CSV) | Empfindlichkeit je Parameter über 5 Seeds, Läufe über Nacht |
| GUI | Schritt 6 Hauptmenü, Spielstände, Einstellungen (Speicherformat-ADR vorher; kann ab Etappe B in der Cloud entstehen) | speichern, laden, bitgleich weiterlaufen, auch mitten in einer Begegnung |

### Etappe E · ab Mitte März 2027 (Wochen)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| Ökosystem | **Phase 9** Gemeinsames Balancing aller Mechaniken (Zufallssuche, danach optional Optuna/TPE; Kampf-Schritt 7, weitere Arten, Gelände, Erinnerung, gehört hierher) | Zielarten bleiben ohne Zuwanderung erhalten, Winterminima und Erholung bewertet |
| Ökosystem | **Phase 10** Langzeitvalidierung | 20 Jahre auf neuen Seeds, harter Winter, halber/doppelter Startbestand kehren in ähnliche Bereiche zurück |

### Danach · offen nach hinten

| Idee | Kleinster Versuch | Schätzung |
|---|---|---|
| Lernen durch Zuschauen | eine Tätigkeit (Obst pflücken), zwei Gruppen mit und ohne Beobachten | 2–3 Abende, System eher Wochen |
| Sozialregeln und Spieltheorie | fünf abschaltbare Regeln, je eine weglassen | mehrere Wochen |
| Bodenfruchtbarkeit | Nährstoffvorrat und Biomasse je Feld bilanzieren | 1–3 Abende |
| Trampelpfade | Nutzung je Feld, abklingend, geringere Wegkosten | 1–3 Abende |
| Landschaft und Feuer | Sediment und windabhängiger Brand einzeln | 1–3 Abende je Thema |
| Genetik | eine vererbbare Eigenschaft mit Kosten | 1–3 Abende |
| Kriegskunst | erlernbar, Können und Eskalationsbereitschaft getrennt | nach Sozialregeln |

## Abhängigkeiten

- Phase 0 → alle weiteren Phasen (Teststand und Referenz-Archiv), Kampf Schritte 0–2.
- Phase 1 → Phase 6 (Flucht kostet Energie), Phase 7 (Fortpflanzung kostet Energie), Kampf Schritt 4 (Fang wird Nahrung).
- Phase 2 → Phase 3, Phase 4 (Riechen), Phase 6, Kampf Schritt 5 (Gegner nur aus sichtbaren Signalen schätzen).
- Phase 6 → Kampf Schritt 6 (Jagd mit Wahrnehmung und Flucht).
- ADR 0011 Wind + neue ADR Geruch → Phase 4. Neue ADR Fliegen → Phase 5 (Waldkauz).
- Kampf Schritte 0–2 sind isoliert: anonyme Zahlenprofile, keine Artendaten, Welt oder Uhr. Rehböcke sind erst das Zielbild für Godot. Offen: wie viele Ticks ein Intervall sind.
- Phasen 1–8 → Phase 9 → Phase 10 → Ideen für später.
- GUI Schritt 2 → 3 → 4/5. Speicherformat-ADR → GUI Schritt 6; das Format muss den Begegnungszustand (Kampf Schritt 2) mit sichern.

## Zuordnung zu `plan-jaeger.md`

Der Jäger-Plan (Branch `claude/project-thread-8hapt3`) hat noch die ältere Zählung 0–6. Maßgeblich ist diese Roadmap:

| plan-jaeger.md | Roadmap |
|---|---|
| 0 Teststand | Phase 0 |
| 1 Diagnose | Phase 0 (Referenz-Archiv) und Phase 1 (Jäger-Zähler) |
| 2 Hunger und Sättigung | Phase 1 |
| 3 Wahrnehmung und Gedächtnis | Phasen 2 und 3 |
| 4 Wind und Geruch | Phase 4 |
| 5 Arten unterscheiden | Phase 5 |
| 6 Automatisches Balancing | Phasen 8 und 9 |

## Größte Unsicherheiten

1. Dauer des Balancings (Phase 9): hängt von Rechenzeit und davon ab, wie viele Mechaniken nachgebessert werden müssen.
2. Leistung bei Geruch und Wind (Phase 4): Tiere sind schon rund die Hälfte der Tickzeit.
3. Feiertage und Abende ohne Testzeit verschieben alles gleichmäßig nach hinten.
