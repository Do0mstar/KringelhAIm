# Gestörte Messläufe (P0c)

Referenz je Karte+Limit = Median der unteren Hälfte der Tickzeiten (gestörte Läufe verzerren den vollen Median). Messläufe mit Messdauer >= 60 s und Tickzeit >= 1.25 x Referenz werden markiert (kurze Läufe sind rauschanfällig). Begleitung: gleiche Karte, innerhalb 20 min eines markierten Laufs, >= 1.15 x Referenz. Diagnoseläufe: Diag/Mess-Verhältnis > 1.3 x typisches Verhältnis über alle Karten.

LM Studio (llama-server, PID 23756) belegte während des Serienlaufs Kerne; Beweis: CPU-Zeit delta und langsamere Läufe auch bei Limit 1 (ohne Threadparallelismus).

Markiert: 11 von 150 Läufen. Alle 11 wurden am 28.12.2026 bei ruhiger Maschine nachgemessen
(Tickzeiten 35,4–50,4 ms statt 51,6–83,3 ms gestört; Population 23016 und Prüfsumme
`0xC8D5A3B28B7DC99B` je Limit über alle Wiederholungen identisch, Determinismus bestätigt).
Die gestörten Originale liegen in `gestoert/` (nur Weltzustands-Vergleich), `runs/` enthält
durchgehend 150 saubere Läufe; die Auswertung liest nur `runs/` und braucht keine Ausnahme.

| Lauf | Karte | Limit | Wiederholung | Tick-ms | Referenz | Faktor | Zeit (UTC) | Bemerkung |
|---|---|---|---|---|---|---|---|---|
| 512x512-k1-r2 | 512x512 | 1 | 2 | 83.3485 | 53.4035 | 1.56 | 19:28:34 |  |
| 512x512-k1-r5 | 512x512 | 1 | 5 | 80.4498 | 53.4035 | 1.51 | 19:54:05 |  |
| 512x512-k2-r2 | 512x512 | 2 | 2 | 54.1379 | 44.4656 | 1.22 | 19:16:37 | Begleitung (gleiche Störungszeit) |
| 512x512-k2-r5 | 512x512 | 2 | 5 | 65.5072 | 44.4656 | 1.47 | 19:56:50 |  |
| 512x512-k4-r2 | 512x512 | 4 | 2 | 71.9220 | 40.7816 | 1.76 | 19:19:39 |  |
| 512x512-k4-r3 | 512x512 | 4 | 3 | 51.6312 | 40.7816 | 1.27 | 19:30:52 |  |
| 512x512-k4-r5 | 512x512 | 4 | 5 | 60.8720 | 40.7816 | 1.49 | 19:59:24 |  |
| 512x512-k8-r2 | 512x512 | 8 | 2 | 69.1305 | 38.8916 | 1.78 | 19:22:35 |  |
| 512x512-k8-r5 | 512x512 | 8 | 5 | 58.5859 | 38.8916 | 1.51 | 20:01:54 |  |
| 512x512-k16-r2 | 512x512 | 16 | 2 | 58.5144 | 40.7372 | 1.44 | 19:25:06 |  |
| 512x512-k16-r5 | 512x512 | 16 | 5 | 70.3142 | 40.7372 | 1.73 | 19:50:39 |  |

## Nachmessung bei ruhiger Maschine (28.12.2026)

| Lauf | Tick-ms gestört | Tick-ms nachgemessen | Prüfsumme Ende | Population Ende |
|---|---:|---:|---|---:|
| 512x512-k1-r2 | 83.3485 | 50.3716 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k1-r5 | 80.4498 | 49.9104 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k2-r2 | 54.1379 | 42.0301 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k2-r5 | 65.5072 | 42.7230 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k4-r2 | 71.9220 | 37.6771 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k4-r3 | 51.6312 | 36.4180 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k4-r5 | 60.8720 | 37.7418 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k8-r2 | 69.1305 | 35.7671 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k8-r5 | 58.5859 | 35.8359 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k16-r2 | 58.5144 | 35.4056 | `0xC8D5A3B28B7DC99B` | 23016 |
| 512x512-k16-r5 | 70.3142 | 36.2561 | `0xC8D5A3B28B7DC99B` | 23016 |
