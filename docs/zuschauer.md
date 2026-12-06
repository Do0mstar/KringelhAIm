# Zuschauer-Zugang (Testversion)

Jemand schaut am Handy zu und fliegt als Drohne über die laufende Welt. Nur ansehen, kein Eingreifen.

## Benutzen

1. Spiel starten, im Spiel **F9** drücken (oder mit `-- --zuschauer` starten). Oben rechts stehen Adresse und PIN,
   z. B. `http://192.168.178.20:8765   PIN 482913`. Die PIN ist bei jedem Einschalten neu.
2. Windows fragt beim ersten Mal, ob Godot Netzwerkzugriff bekommt: für **Private Netzwerke** erlauben.
3. Im selben WLAN: am Handy die Adresse öffnen, PIN eingeben, losfliegen.
4. **F9** schaltet den Zugang wieder aus und wirft alle Zuschauer raus.

F8 geht dafür nicht: Damit beendet der Godot-Editor das laufende Spiel.

Steuerung: linker Kreis fliegen, auf dem Bild wischen zum Umsehen, ▲/▼ Höhe, „Dorf“ springt zum Dorf,
„Folgen“ fliegt einem Förmling nach. Am PC: WASD, Q/E, Maus ziehen.

## Von außerhalb (über deine IP)

1. Im Router eine Portfreigabe (Fritzbox: *Internet → Freigaben → Portfreigaben*) anlegen:
   TCP-Port **8765** an deinen Spiel-PC (am besten dem PC dort eine feste IP geben).
2. Windows-Firewall: Die Freigabe aus Schritt 2 oben gilt nur fürs Heimnetz. Für Zugriffe aus dem Internet eine
   eingehende Regel für TCP 8765 anlegen (*Windows Defender Firewall → Erweiterte Einstellungen → Eingehende Regeln
   → Neue Regel → Port → TCP 8765*), oder bei der Abfrage zusätzlich „Öffentliche Netzwerke“ erlauben.
3. Deine öffentliche IP herausfinden (z. B. im Router oder auf einer „Wie ist meine IP“-Seite) und dem Zuschauer
   `http://<öffentliche-IP>:8765` plus PIN schicken.
4. Hinweise: Viele Anschlüsse (DS-Lite, manche Kabel- und Mobilfunkanschlüsse) haben keine eigene IPv4-Adresse;
   dann klappt die Freigabe nicht ohne Weiteres. Die öffentliche IP wechselt meist täglich.

## Risiken

- Solange der Zugang an ist, ist ein Port deines PCs aus dem Internet erreichbar. Der Server im Spiel ist klein und
  liefert nur vier Dinge aus (Seite, Anmelden, Gelände, Zustand), aber er ist ungeprüfter Eigenbau. Nur
  einschalten, wenn jemand zuschaut, danach F9 aus. Die Router-Freigabe kann dauerhaft bleiben: Ist der Zugang
  aus, hört dort niemand.
- Kein HTTPS: PIN und Weltdaten gehen unverschlüsselt durchs Netz. Wer mitlesen kann (z. B. offenes WLAN),
  sieht die PIN. Die Welt ist nicht geheim, die PIN gilt nur bis zum nächsten F9.
- Gegen Durchprobieren der PIN: 5 Fehlversuche sperren eine Adresse 10 Minuten, ab 20 Fehlversuchen je Minute
  ist das Anmelden für alle eine Minute gesperrt. Höchstens 16 Zuschauer gleichzeitig.
- Wer die Adresse kennt, sieht deine öffentliche IP. Für den Dauerbetrieb besser später ein kleiner
  Vermittlungsserver, dann bleibt der PC zu.

## Technik

`game/src/Viewer`: `ViewerServer` (Godot-Knoten, F9, PIN, Anzeige), `ViewerHttp` (kleiner HTTP-Server auf
`TcpListener`, ohne Adminrechte), `ViewerSnapshot` (Welt → JSON, alle 0,25 s Zustand, alle 5 s Gelände).
Die Seite `game/viewer/index.html` ist WebGL ohne Bibliotheken und steckt als Ressource in der Assembly.
