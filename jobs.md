# Jobs für Worker

Kleine, klar abgegrenzte Aufgaben für eine externe KI („Worker“). Jede Aufgabe ist für sich verständlich.
Größere Themen stehen in [docs/offene-punkte.md](docs/offene-punkte.md) und werden hier nicht abgelegt.

## Anleitung für den Worker

1. **Lies zuerst** [CLAUDE.md](CLAUDE.md) (Regeln) und [CONTEXT.md](CONTEXT.md) (Fachbegriffe). Sprache in Doku
   und Kommentaren: Deutsch. Code-Bezeichner: Englisch.
2. **Ein Job = ein Branch = ein PR.** Branch-Name: `job/<nummer>-<kurzname>`, z. B. `job/001-simrandom-tests`.
   Immer von aktuellem `main` abzweigen. Nichts anderes im selben PR ändern.
3. **Status setzen:** Im selben PR die Zeile `Status:` des Jobs auf `in Arbeit (PR #…)` stellen.
   Nach dem Merge setzt Adrian ihn auf `erledigt`.
4. **Pflichtregeln aus CLAUDE.md:**
   - `sim/` darf niemals Godot referenzieren.
   - Zufall nur über `SimRandom` (aus der Welt bzw. per `SimRandom.Fork(salt)` für einen eigenen Teilstrom),
     niemals `System.Random`, `Guid.NewGuid()`, Uhrzeit oder Godot-RNG. Gleicher Seed muss gleiche Welt ergeben.
   - Neue Regeln als `ISimSystem` mit Test in `sim/Kringelheim.Sim.Tests`.
   - Das Git-Repo ist SHA-256; `Directory.Build.props` nicht ändern.
5. **Prüfen vor dem PR** (beides muss grün sein, Ausgabe in den PR-Text kopieren):
   ```
   dotnet build Kringelheim.sln
   dotnet test sim/Kringelheim.Sim.Tests
   ```
   Eine CI gibt es noch nicht (siehe Job 006). Bis dahin zählt dieser lokale Lauf.
6. **Kein Merge durch den Worker.** Adrian prüft und mergt selbst.
7. **Nicht anfassen:** Godot-Teil (`game/`), Balancing-Werte in `sim/Kringelheim.Sim/Daten/*.json` und
   bestehende Tests, außer der Job sagt es ausdrücklich. Unklar? Im PR nachfragen statt raten.

---

## 001 – Tests für `SimRandom`

- **Status:** offen
- **Ziel:** `SimRandom` (der einzige Zufallsgenerator des Simulationskerns) hat noch keine eigenen Tests.
- **Dateien:** neu `sim/Kringelheim.Sim.Tests/SimRandomTests.cs`; lesen: `sim/Kringelheim.Sim/Core/SimRandom.cs`.
- **Zu testen:**
  - Gleicher Seed liefert dieselbe Folge (`NextULong`, z. B. 1000 Werte).
  - Verschiedene Seeds liefern verschiedene Folgen.
  - `NextDouble` liegt immer in [0, 1).
  - `Range(a, b)` liegt immer in [a, b), trifft bei kleinem Bereich (z. B. 0–5) alle Werte; `Range(3, 3)` wirft
    `ArgumentOutOfRangeException`.
  - `Fork(salt)` ist deterministisch (gleicher Ausgangszustand + gleiches Salt = gleiche Folge) und zwei
    verschiedene Salts liefern verschiedene Folgen.
- **Abnahme:** Neue Tests grün, Build und alle übrigen Tests grün, `SimRandom.cs` unverändert.

## 002 – Tests für `Calendar`

- **Status:** offen
- **Ziel:** Das Zeitmaß der Welt absichern (Kalendertage vs. Lebenstage, siehe CLAUDE.md „Zeit“).
- **Dateien:** neu `sim/Kringelheim.Sim.Tests/CalendarTests.cs`; lesen: `sim/Kringelheim.Sim/Core/Calendar.cs`.
- **Zu testen (Standard-Kalender `new Calendar()`):**
  - 500 Ticks je Tag, 15 Tage je Jahreszeit, 60 Tage je Jahr, `TicksPerYear` = 30 000.
  - `LifeScale` = 10/15, `LifeFraction` = `DayFraction · LifeScale`.
  - `DateAt`: Tick 0 = Jahr 0, Frühling, Tag 0, `IsNewDay` wahr; letzter Tick von Tag 14 noch Frühling,
    erster Tick von Tag 15 Sommer; Tag 60 = Jahr 1, Frühling.
  - `TimeOfDay`: 0 um Mitternacht, 0,5 bei Tick 250.
  - Ein Kalender mit anderen Werten (z. B. `new Calendar(100, 10)`) rechnet entsprechend.
- **Abnahme:** Neue Tests grün, Build und alle übrigen Tests grün, `Calendar.cs` unverändert.

## 003 – Tests für `Statistics` (Ausdünnen der Kurven)

- **Status:** offen
- **Ziel:** `Statistics` verwirft bei vollem Speicher jeden zweiten Messpunkt und verdoppelt den Abstand. Das ist
  ungetestet.
- **Dateien:** neu `sim/Kringelheim.Sim.Tests/StatisticsTests.cs`; lesen: `sim/Kringelheim.Sim/Core/Statistics.cs`,
  `sim/Kringelheim.Sim/Core/World.cs` (wie man eine kleine `World` baut, steht in den bestehenden Tests,
  z. B. `GroundwaterTests.cs`).
- **Zu testen:**
  - Es wird nur bei `Tick % SampleTicks == 0` gemessen, mit einem Wert je `Track`-Reihe.
  - Bei kleiner Kapazität (z. B. 8) bleibt `Samples.Count` immer unter der Kapazität, `SampleTicks` verdoppelt
    sich beim Ausdünnen, der erste Messpunkt (Tick 0) bleibt erhalten, die Ticks bleiben aufsteigend.
- **Abnahme:** Neue Tests grün, Build und alle übrigen Tests grün, `Statistics.cs` unverändert.

## 004 – Leistung mit Fischen nachmessen

- **Status:** offen
- **Ziel:** In `docs/offene-punkte.md` (Abschnitt „Fische und Boote“) steht: „`lauf` dauerte mit Fischen 136–151 s
  statt 107–116 s je Seed (mit `leistung` nachmessen)“. Das soll gemessen werden. Keine Code-Änderung.
- **Vorgehen:**
  ```
  dotnet run -c Release --project tools/Kringelheim.Runner -- leistung --tage 4 --ausgabe docs/messungen/2026-12-XX-leistung-fische.md
  ```
  (Datum im Dateinamen = Messtag.) Zusätzlich Rechner angeben (CPU, Kerne), da die Zahlen davon abhängen.
- **Dateien:** neu `docs/messungen/<datum>-leistung-fische.md`; ändern: `docs/offene-punkte.md` (den Satz durch
  das Ergebnis ersetzen: Zeit je Tick, Anteil von `FishSystem`, Vergleich mit dem Budget in `docs/leistung.md`).
- **Abnahme:** Messdatei mit Rohtabelle und zwei, drei Sätzen Deutung; offener Punkt aktualisiert; kein Code geändert.

## 005 – Durst im ersten Sommer untersuchen

- **Status:** offen
- **Ziel:** Laut `docs/offene-punkte.md` (Abschnitt „Ökosystem“) ist Durst im ersten Sommer die häufigste
  Todesursache (Feldhase, Reh, Stockente). Klären, ob Trinkstellen im Sommer austrocknen oder zu weit weg liegen.
  Nur untersuchen und berichten, **nichts am Verhalten oder an den Daten ändern.**
- **Vorgehen:**
  ```
  dotnet run -c Release --project tools/Kringelheim.Runner -- wasser --jahre 2 --seeds 1-3
  dotnet run -c Release --project tools/Kringelheim.Runner -- lauf --jahre 2 --seeds 1-3 --zuwanderung an --log <ordner>
  ```
  Im Ereignis-Log die Durst-Tode im Sommer von Jahr 1 auswerten (wann, welche Art, wie weit war das nächste Wasser,
  falls das Log das hergibt). Fehlt eine Angabe im Log, das im Bericht vermerken statt Code zu ändern.
- **Dateien:** neu `docs/messungen/<datum>-durst-sommer.md`; ändern: `docs/offene-punkte.md` (Ergebnis kurz
  beim Punkt „Durst im ersten Sommer“ ergänzen, mit Link auf die Messung).
- **Abnahme:** Bericht mit Zahlen je Seed und einer begründeten Vermutung (austrocknen / zu weit / anderes);
  kein Code geändert.

## 006 – CI für Build und Tests

- **Status:** offen
- **Ziel:** Bei jedem PR laufen Build und Tests automatisch auf GitHub Actions.
- **Dateien:** neu `.github/workflows/build.yml`.
- **Inhalt:** Auslöser `pull_request` und `push` auf `main`; `ubuntu-latest`; .NET-SDK passend zu den `.csproj`
  (Zielframework dort nachsehen); Schritte `dotnet build Kringelheim.sln` und `dotnet test sim/Kringelheim.Sim.Tests`.
  Achtung: Das Repo ist **SHA-256**; prüfen, ob `actions/checkout` damit klarkommt (sonst `git clone` von Hand).
  Der Godot-Teil (`game/`) braucht ggf. das Godot-SDK; baut er auf GitHub nicht, nur `sim/` und `tools/` bauen
  und das im PR begründen. Lange Tests (`LongRunTests`) nur ausschließen, wenn der Lauf über 15 Minuten dauert,
  und das im PR begründen.
- **Abnahme:** Workflow läuft im PR selbst grün durch (Link auf den Lauf im PR-Text). Danach in dieser Datei
  Punkt 5 der Anleitung anpassen („CI muss grün sein“).
