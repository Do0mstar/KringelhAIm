# Motion-Erkennung und Wake-Fix isoliert (27.12.2026)

Auftrag nach der Thinking-Schleife der vorherigen Sitzung: den funktionierenden Wake-Fix isolieren, die
geschwindigkeitsbasierte Bewegungserkennung für einen Vergleichstest wiederherstellen, beide ursprünglichen
Anforderungen mit gezielten Tests prüfen und das verbleibende Problem separat dokumentieren.

## Was im Arbeitsstand liegt

- **Wake-Fix (behalten):** `Observer.Bauphysik.Binden.cs` (beide Seiten einer Bindung wecken),
  `Observer.Bauphysik.Lehm.cs` (beide Seiten einer Haftstelle wecken), `Observer.Bauphysik.Haus.cs`
  (ganzer Ast wacht auf, wenn ein Glied wach ist).
- **Motion() zurückgestellt:** `Observer.Bauphysik.Biegen.cs` liest wieder die Körpergeschwindigkeit
  (`LinearVelocity`/`AngularVelocity`); `_stepDt` und `Turn()` sind entfernt.
- **Lagebasierter Versuch (erhalten):** Der komplette Stand vorher liegt als Patch in
  `2026-12-27-motion-lagebasiert-wecken.patch` (mit `git apply --check --reverse` gegen den Stand vor der
  Isolation geprüft). Enthalten: `Motion()` aus `Piece.Prev`/`Piece.Curr` samt `_stepDt` und `Turn()`, die
  Debug-Ausgaben in `Observer.Bauphysik.ErkennenAblauf.cs` und der Wake-Fix.
- Die Debug-Ausgaben im `erkennen`-Ablauf (`DEBUG-ERKENNN-frueh`, `DEBUG-ERKENNN bewegt`,
  `DEBUG-ERKENNN schlafend`) bleiben im Code, damit der nächste Versuch ohne neuen Code messen kann.

## Messungen (headless, Godot 4.4 .NET, 27.12.2026)

Vorher: `dotnet build Kringelheim.sln` (0 Warnungen, 0 Fehler), `dotnet test sim` (497 bestanden),
`dotnet test game` (12 bestanden).

**Test A — Anforderung „Dach hält beim Wiedererwachen“** (`--lichtung --bauphysik=erkennen`, 60 s Echtzeit):

    MESSUNG-BAU wieder geöffnet: 22 teile, größte bewegung 0,0 cm, erkannt 3
    DEBUG-ERKENNN schlafend 22/22, unruhig: stein steckt False v 0,08 w 1,47

Alle 22 Teile lagen schlafend vor dem Wiederöffnen, und keines ist verrutscht; die Bindungen und Fassungen hielten.
Mit dem lagebasierten Stand vorher fiel das Dach 89 cm (offene-punkte, Stand 23.12.2026). **Erfüllt.**

**Test B — Anforderung „Bau schläft ein“** (`--lichtung --bauphysik=binden:4`, 180 s Echtzeit):

    MESSUNG-BAU gerüst gebunden nach 30 s: größte bewegung 0,7 cm, first auf 2,22 m, bindungen 6,
    schlafend 0/7, eingeschlafen 2 mal, unruhig: gabel steckt False v 0,28 w 3,70

Das gebundene Gerüst steht (0,7 cm Bewegung, First auf 2,22 m, 6 Bindungen), aber nach 30 s ist kein einziges
der 7 Teile eingeschlafen. **Nicht erfüllt** — das ist das verbleibende Problem.

Rohlogs der beiden Läufe: `test-erkennen.log` und `test-binden.log` neben dem Repo (F:\Games\AI-ddy).

## Verbleibendes Problem

Zwei Seiten desselben Themas, beide offen:

1. **Aktuell (geschwindigkeitsbasiert):** Ein gebundener oder steckender Bau schläft nicht ganz ein. Die gelesene
   Körpergeschwindigkeit zeigt den Schwerkraftanteil eines Schritts, den Bindung und Fassung gleich wieder aufheben
   (Stegbalken bis ~16 cm/s, ohne dass sie sich bewegen; `IsStill`/`AllStill` in `Gerüst`/`Erkennen` bleiben dann
   false). Test B misst: 0/7 nach 30 s.
2. **Lagebasiert (Patch):** Mit `Motion()` aus `Prev`/`Curr` schläft alles ein, aber beim Wiederöffnen fällt das
   Dach 89 cm und im Ablauf `wasser` rutscht der Belag ab. Der Wake-Fix hindert das nicht: er weckt nur, wo
   Bindung, Lehm und Boden aktiv werden (`if (A.Sleeping && B.Sleeping) continue` bleibt an allen Stellen).
   Warum der Dachsturz trotz Wake-Fix kommt, ist **nicht untersucht** — nach zwei erfolglosen Versuchen in der
   vorherigen Sitzung wurde hier keine neue Ursache gesucht (keine neuen Messdaten dafür).

## Nächste Schritte (nicht Teil dieses Auftrags)

Jeweils eine Hypothese, mit dem vorhandenen Debug-Ablauf messbar:

1. Beim lagebasierten Stand alle Stellen prüfen, die schlafende Körper überspringen (`Sleeping && Sleeping`),
   auch ausserhalb von Bindung und Lehm — der Sturz spricht für eine Stelle, die der Wake-Fix nicht erreicht.
2. Die lagebasierte `Motion()` selbst messen, bevor sie wieder eingebaut wird: `DEBUG-ERKENNN-frueh` liefert
   `motion v`/`w` je Teil; `_stepDt` (Physikschrittdelta) gegen die echten Jolt-Teilschritte stellen.

## Diagnose-Hotfix (27.12.2026, nach den Messungen oben)

`SettleAll()` schrieb in `_restless` nur die Geschwindigkeit des Hauptkörpers (`bad.Body`), während die Ruheprüfung
`IsStill()` über `Motion()` alle Teilkörper eines biegsamen Astes ansieht (größte lineare und Winkelgeschwindigkeit).
Ein Ast mit ruhigem Hauptkörper und unruhigem Glied konnte so „0,00“ melden, obwohl `IsStill` ihn wegen z. B. 14,3 cm/s
als unruhig einstuft. Die Werte oben sind noch mit der alten Ausgabe gemessen; die Ruheprüfung selbst blieb unverändert.

Jetzt nutzt die Diagnose dieselbe Messung wie die Entscheidung: `StillLimits()` liefert die Grenzen für `IsStill()`
und `RestlessReport()` (steckend: doppelte Lineargrenze `StillSpeed·2`, sonst `StillSpeed`; Winkelgrenze `StillSpin`).
Gemeldet wird das unruhigste Teil (größter Überschuss über die Grenze), mit Bauteil-Id, Index des unruhigsten
Teilkörpers (0 = Hauptkörper, n = Anzahl), maximaler linearer und Winkelgeschwindigkeit, jeweiliger Grenze und Dauer
seit Überschreiten (`Piece.RestlessSince`). Neuer Wortlaut:

    unruhig: stein steckt False Id 13 teilkörper 0/1 v 0,06 (Grenze 0,10) w 1,10 (Grenze 0,70) über Grenze seit 0,1 s

Nachgemessen headless im Worktree `Kringelheim-diagnose` (Branch `claude/bauphysik-diagnose`), Build 0/0, Tests 497 + 12:

- `--bauphysik=erkennen`: obige Zeile, dazu weiterhin `MESSUNG-BAU wieder geöffnet: 22 teile, größte bewegung 0,0 cm,
  erkannt 3` und `schlafend 22/22`.
- `--bauphysik=binden:4`: `unruhig: gabel steckt False Id 7 teilkörper 2/3 v 0,17 (Grenze 0,10) w 0,68 (Grenze 0,70)
  über Grenze seit 36,2 s`; Gerüst `größte bewegung 1,0 cm, first auf 2,26 m, bindungen 6, schlafend 0/7` — hier zeigt
  sich, dass die Lineargrenze im Teilkörper 2 von 3 überschritten wird, nicht im Hauptkörper.