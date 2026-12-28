# Spielstände

Entschieden am 28.12.2026 (Adrian: „dann kannst du am speichern arbeiten“).

- **Eine Datei je Speichern** unter `user://spielstaende`: lesbarer Kopf, ganzer Zustand der Simulation, dazu ein Teil des Spiels
  (frei Gebautes mit Netzen und Körpern, Kamera). Überschrieben wird nie. Erst daneben schreiben, dann umbenennen.
- **Bitgleich weiter:** Nach dem Laden läuft die Simulation genauso weiter wie ohne Speichern (`SaveGameTests`).
- **Verträgt Programmänderungen:** Die Datei beschreibt die Form jedes Typs. Entfallene Felder werden übergangen, neue behalten
  ihren Anfangswert, Aufzählungen und Kataloge gehen nach Namen. Was sich nicht zuordnen lässt, wird mit Meldung abgelehnt.
  Ändert sich die Bedeutung eines Felds, `SaveGame.Version` erhöhen. Die Startwelt (`WorldSnapshot.Load`) bleibt streng.
- **Bauten speichern ihre Form**, nicht wie sie entstanden: Änderungen am Baukasten verändern keine alten Bauten. Neue Felder
  von `Piece`, `Clay`, `Thatch` und `Lashing` auch in `Observer.Spielstand.cs` eintragen.
- Ein offener Baumodus wird zum Speichern kurz fertig gemacht und danach wieder geöffnet.

Nicht dabei: automatisches Speichern, eigene Namen, Schnellspeichern per Taste.
