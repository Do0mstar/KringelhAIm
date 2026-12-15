# Roadmap Kringelheim (Stand 15.12.2026)

Gesamtplan aus vier Strängen: **Ökosystem** (Phasen 0–10 nach [plan-jaeger.md](plan-jaeger.md) und Gesamtplan 0.3),
**Benutzeroberfläche** (ADR 0017, sechs Schritte), **Kampf und Begegnungen** (Gesamtplan 0.3, Kapitel 4) und
**Förmlinge lernen** (Skillsystem und Kampfsport, Gesamtplan 0.3, Kapitel 5 und 6). Alle Zeitangaben sind
**Schätzungen** aus dem bisherigen Tempo, keine Zusagen.

## Grundsätze

- **Erst Mechanik, dann gemeinsames Balancing.** Während der Phasen 0,5–8 nur plausible vorläufige Werte.
  Jede Phase hat einen **Funktionstest** (tut die Mechanik, was sie soll?), das Balancing (bleibt das Ökosystem
  langfristig stabil?) kommt gebündelt in Phase 9.
- **Von Anfang an messen.** Nach jeder größeren Änderung derselbe Referenzlauf (5 Jahre, Seeds 1–3, ohne Zuwanderung),
  automatisch archiviert unter `docs/messungen/referenz/`, ohne nachzujustieren.
- **Eine Phase, eine Änderung.** Neue große Themen (Geruch, Fliegen, Speicherformat) zuerst als ADR.
- **Ein gemeinsamer Ablauf je Entscheidung:** wahrnehmen, erinnern, entscheiden, ausführen, genau einmal verbuchen,
  darstellen. Kein Tier und kein Förmling bekommt verdecktes Wissen.
- **Lernen bleibt abschaltbar.** Solange Skillsystem und Kampfsport im Versuch sind, läuft der ökologische
  Referenzlauf ohne Trainingseffekte und bleibt bitgleich.
- **Ablauf je Schritt:** auf Adrians PC bauen, in Godot testen (Screenshots), nach Adrians OK PR und Merge.

## Zeitmaß

Ein **Abend** = ein, zwei größere Funktionen samt Test bei Adrian. Annahme: **2–3 Abende pro Woche**. Engpass ist
Adrians Testzeit, nicht das Programmieren: Die Cloud kann vorarbeiten, gemergt wird trotzdem nur nach Test.

| Strang | Abende (Schätzung) |
|---|---|
| Ökosystem Phasen 0,5–8 (Phase 0 ist fertig) | 14–22 |
| GUI Schritte 2–6 (Schritt 1 wartet auf Test) | 8–12 |
| Kampf Schritte 0–6 | 6–9 |
| **Summe bis zum Balancing** | **28–43**, also etwa 11–15 Wochen |
| Förmlinge lernen (Skill-Versuch Bauen, Kampfsport) | 6–9, während der Rechennächte von Phase 9 |
| Ökosystem Phasen 9–10 | Wochen, vor allem Rechenzeit und Ausprobieren |

Phase 9 beginnt damit etwa **Mitte bis Ende März 2027**, ein ausbalanciertes Ökosystem gibt es eher **April bis
Mai 2027**. Die Förmlinge-Versuche liegen bewusst in Phase 9: Dann rechnet der Rechner nachts, und die Abende sind frei
für Mechanik, die den Referenzlauf nicht berührt.

## Etappen

### Erledigt

- **Phase 0** Teststand, Jäger-Zähler und Referenz-Archiv (PR #20, 15.12.2026), Diagnose in
  [messungen/2026-12-15-jaeger-diagnose.md](messungen/2026-12-15-jaeger-diagnose.md).

### Etappe A · 15.12.2026–02.01.2027 (≈ 6 Abende)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| GUI | Schritt 1 testen und mergen (Branch `claude/gui-schritt-1`) | Adrians Test-OK |
| Ökosystem | **Phase 0,5 Sommerdurst** (vorgezogen): Versuche D1–D5 im Teststand (Trinken fest vorgegeben, freie Wahl, Barriere, Ente, Sommerbelastung). Vorher Branch `job/011-durst-verhalten` sichten | für jeden Fehlschlag ist die unterbrochene Teilhandlung erkennbar (kritischer Tick, Sicht, Ziel, Weg, Ankunft, Aufnahme, Abbruchgrund) |
| Ökosystem | **Phase 1** Hunger, Sättigung, Reserve, Restnahrung, Aktivitätskosten. Fangressource mit ID und Restmenge, zwei Hunger-Schwellen | aufgenommene und verbliebene Nahrung ergeben die Bilanz; ein erzwungener Testfang reicht zur Prüfung |
| Kampf | Schritte 0–2: Uhr prüfen, reine C#-Kontaktfunktion mit zwei anonymen Zahlenprofilen, Begegnungsphasen im Teststand | Abnahmetests „Phase 0“ grün (Rechenprobe 33/0 und 64 Ausdauer, Rückzug, Symmetrie, Gleichstand, Erschöpfung, keine Doppelereignisse); globale Tickrate unverändert |

### Etappe B · 02.01.–24.01.2027 (≈ 7 Abende)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| Ökosystem | **Phase 2** Beobachtungen und gerichtete Suche getrennt; sichtbare Ticks unabhängig vom Entscheidungstakt zählen | kein Zugriff auf verdeckte Informationen |
| Ökosystem | **Phase 3** Gedächtnis: fünf Plätze (Wasser, Nahrung, Schutz, Gefahr, Sichtung) und ein aktiver Plan, Alter beim Lesen, negative Befunde. Zuerst die Versuche „letzte Sichtung“ und „trockener Bach“ (D6) | Sommerbeispiel inkl. Wiederentdeckung; verdeckte Bewegung ändert die Sichtung nicht; kein Pendeln zwischen zwei Zielen |
| Kampf | Schritt 4 Fang und Abbruch durch die Nahrungslogik (nach Phase 1); Schritt 3 optional Godot-Szene mit zwei Rehböcken | vorgegebener Fang erzeugt genau eine Ressource, Energie einmal verbucht |
| Kampf | Schritt 5 Gegnerschätzung aus sichtbaren Signalen (ab Phase 2, verlorene Sichtungen ab Phase 3) | Nutzenbewertung ersetzt Testskript, keine verdeckten Gegnerwerte |
| GUI | Schritt 2 Werkzeugleiste mit `ToolState`, Schritt 3 Infofenster | alle Werkzeuge per Maus; Bedürfnisse und Wissen eines Tiers als Worte |

### Etappe C · 24.01.–27.02.2027 (≈ 12 Abende)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| Ökosystem | **Phase 4** Wind, Geruch, Spuren (ADR zuerst). Erst ruhende Quelle auf ebenem Gitter, Verdunstung durch Wind separat | Verschiebung mit dem Wind, Mengenbilanz stimmt, kein Positionswissen durch Geruch allein, Tickbudget eingehalten |
| Ökosystem | **Phase 5** Aktivitätsprofile und erlernte Nahrungsvorlieben (Erwartungswert je Nahrungskategorie) | Unterschiede bei gleichen Angeboten messbar |
| Ökosystem | **Phase 6** Flucht, Ausdauer und Kontakt | eine Begegnung endet genau einmal, auch bei Unterbrechung |
| Kampf | Schritt 6 Vollintegration mit Phase 6: Räuber-Beute vom ersten Hinweis bis Flucht, Abbruch oder Nahrungsaufnahme | entkommene Beute: keine Ressource, Aufwand bleibt verbucht |
| GUI | Schritt 4 Dorfleiste, Schritt 5 Meldungen, Chronik, Statistik | Warnsymbole, Chronik- und Statistikfenster |

### Etappe D · 27.02.–19.03.2027 (≈ 6 Abende)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| Ökosystem | **Phase 7** Fortpflanzung und Populationsmechanik | Bestandsänderungen vollständig erklärt (Bestand = Geburten − Tode ± Wanderung) |
| Ökosystem | **Phase 8** C#-Runner mit Überschreibungen und Empfindlichkeitsmatrix (±10 %, 3×3), JSON/CSV. Laufzahl s × (1 + 2k), vorher Probelauf | Konfiguration und Ergebnisse reproduzierbar |
| GUI | Schritt 6 Hauptmenü, Spielstände, Einstellungen (Speicherformat-ADR vorher, kann ab Etappe B in der Cloud entstehen) | speichern, laden, bitgleich weiterlaufen, auch mit Begegnung, Erinnerungen und Sperrfristen |

### Etappe E · ab Mitte/Ende März 2027 (Wochen)

| Strang | Aufgabe | Fertig, wenn … |
|---|---|---|
| Ökosystem | **Phase 9** gemeinsames Balancing. Ziele je Art vorher festlegen; nur Empfindlichkeitsmatrix, **Optuna bleibt zurückgestellt**. Kampf Schritt 7 (weitere Arten, Gelände, Erinnerung) gehört hierher | Aussterberate, erster Ausfall und Winterminimum je Zielart vor Mittelwerten bewertet |
| Ökosystem | **Phase 10** Langzeitvalidierung | 20 Jahre auf neuen Seeds, harter Winter, halber/doppelter Startbestand kehren in ähnliche Bereiche zurück |
| Förmlinge | **Skill-Versuch Bauen**: Wissen, Können, Routine; nur „Holzbauteil errichten“ und „Übungsrunde“; `Effizienz = 0,8 + 0,4 P + 0,1 R`, ohne Skillsystem exakt 1 | Abnahme Kapitel 5 grün, u. a. vier Viertel = eine Einheit, Warten erzeugt keine Übung, Referenzlauf mit Lernen aus unverändert |
| Förmlinge | **Kampfsport**: Drängen, Nachgeben (`GiveWay`), Sammeln im freiwilligen Übungsmodus; baut auf Kampf Schritt 1–2 und Skill-Versuch auf | alle neun Paarungen getestet, beide Varianten in Godot nebeneinander, keine Aktion verdrängt alle anderen |

### Danach · offen nach hinten

| Idee | Kleinster Versuch | Schätzung |
|---|---|---|
| Lernen durch Zuschauen | eine Tätigkeit (Obst pflücken), zwei Gruppen mit und ohne Beobachten; nutzt das Skillsystem | 2–3 Abende |
| Kampfsport-Training | vier Gruppen: keine Übung, Zuschauen, feste und wechselnde Partner | 2–3 Abende |
| Gedächtnis-Abkürzungen | gemeinsame Wegfelder, verteilte Entscheidungen, Herdenwissen; nur bei gemessenem Engpass | je 1–2 Abende |
| Stoffkreislauf | ein abstrakter Nährstoff, geschlossene Testwelt, Pilze und Wirbellose als Biomasse je Feld | 2–4 Abende |
| Sozialregeln und Spieltheorie | fünf abschaltbare Regeln, je eine weglassen | mehrere Wochen |
| Bodenfruchtbarkeit, Trampelpfade, Feuer, Genetik | je ein kleiner Einzelversuch | je 1–3 Abende |
| Kriegskunst | erlernbar, Können und Eskalationsbereitschaft getrennt | nach den Sozialregeln |

## Abhängigkeiten

- Phase 0 → alles Weitere; Phase 0,5 → Phase 1 (erst Durst verstehen, dann Hunger).
- Phase 1 → Phase 6, Phase 7, Kampf Schritt 4 (Fang wird Nahrung).
- Phase 2 → Phase 3, Phase 4, Phase 6, Kampf Schritt 5. Phase 3 → Versuch D6 (trockener Bach).
- ADR 0011 Wind + neue ADR Geruch → Phase 4.
- Phase 6 → Kampf Schritt 6 (Jagd mit Wahrnehmung und Flucht).
- Phasen 0,5–8 → Phase 9 → Phase 10 → Ideen für später.
- Kampf Schritte 1–2 + Skill-Versuch → Kampfsport. Skill-Versuch → Lernen durch Zuschauen.
- GUI Schritt 2 → 3 → 4/5. Speicherformat-ADR → GUI Schritt 6; das Format sichert Begegnungen, Erinnerungen,
  Sperrfristen und angefangene Übungszeit.

## Offene Punkte zur Roadmap

- **Fliegen und Sinne je Art:** In Adrians erster Phasenliste war Phase 5 „Artspezifische Verhaltensweisen“
  (Waldkauz fliegt und hört, Marder riecht und klettert). Der Gesamtplan 0.3 belegt Phase 5 mit Aktivitätsprofilen und
  erlernten Vorlieben. Das Bewegungsmodell „fliegend“ braucht noch einen Platz und eine ADR.
- **Gedächtnis-Abkürzungen** (Wegfelder, Herde, Dichten) nur nach Messung eines Engpasses.

## Größte Unsicherheiten

1. Dauer des Balancings (Phase 9): hängt von Rechenzeit und davon ab, wie viele Mechaniken nachgebessert werden müssen.
2. Leistung bei Gedächtnis, Geruch und Wind (Phasen 3 und 4): Tiere sind schon rund die Hälfte der Tickzeit.
3. Feiertage und Abende ohne Testzeit verschieben alles gleichmäßig nach hinten.
