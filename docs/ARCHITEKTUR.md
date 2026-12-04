# Architektur

## Grundregel: Simulation und Präsentation sind getrennt

- `sim/Kringelheim.Sim` kennt Godot nicht. Das erzwingt der Compiler, weil das Projekt
  kein Godot-Paket referenziert. So bleibt der Kern testbar, headless lauffähig und schnell.
- `game/` liest den Zustand nur. Spielereingaben gehen später als Befehle an den Kern
  (z. B. `Simulation.Enqueue(command)`), nie als direkte Zustandsänderung.
- `SimulationHost` ist die einzige Brücke: besitzt die `Simulation`, treibt sie mit
  festem Zeitschritt an und sendet das Signal `Ticked`.

## Emergenz-Prinzipien

1. **Viele kleine Systeme** (`ISimSystem`), jedes mit einfachen, lokalen Regeln.
   Interessantes Verhalten entsteht aus deren Wechselwirkung.
2. **Deterministisch**: nur `SimRandom` (Seed) benutzen, nie `System.Random`, Uhrzeit
   oder Godot-Zufall. Jedes System bekommt per `Random.Fork(salt)` einen eigenen Strom.
3. **Fester Tick** (Standard 10/s), unabhängig von der Framerate. Die Darstellung
   interpoliert mit `Simulation.Alpha`.
4. **Prüfsumme** (`World.Checksum`) für Determinismus-Tests und später Replays.

## Wohin was kommt

| Neues …                          | Ort                                   |
|----------------------------------|---------------------------------------|
| Regel / Verhalten / Wirtschaft   | `sim/Kringelheim.Sim/<Bereich>/…System.cs` |
| Datentyp des Weltzustands        | `sim/Kringelheim.Sim/<Bereich>/`      |
| Darstellung eines Zustands       | `game/src/<Ding>View.cs`              |
| Modelle, Texturen, Sounds        | `game/assets/`                        |
| Test für eine Regel              | `sim/Kringelheim.Sim.Tests/`          |

## Offene Entscheidungen

Genre, Kern-Loop, Spielerrolle und Art der 2,5D-Optik werden im Plan-Thread geklärt.
Das Gerüst legt sich bewusst auf nichts davon fest (Kamera und Gelände sind austauschbar).
