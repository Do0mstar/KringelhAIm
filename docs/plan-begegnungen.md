# Plan Begegnungen: Einladen, gemeinsam essen, Vertrauen

> **Abgelöst am 23.12.2026** durch den [Plan Beziehungen](plan-beziehungen.md). Gemeinsam essen steht dort in Schritt 3,
> Einladen in Schritt 6. Statt Vertrauen gibt es dort Zuneigung aus einzelnen Erlebnissen.

Schließt an [Meilenstein 1](plan-m1-lagerfeuer.md) an, Stand 22.12.2026. Adrian hat die Interaktionen zwischen Förmlingen
am 21.12.2026 als nächsten Schritt vorgeschlagen. Grundlage: [Spielvision](spielvision.md) Kap. 4.1 bis 4.3, 9 und 10.
Alle Regeln unten sind Vorschläge, bis Adrian sie im Spiel getestet hat.

**Ziel:** Du brätst Fisch, lädst Bero ans Feuer ein, er kommt oder sagt mit Grund ab. Ihr esst zusammen, und das wirkt
nach: Beim nächsten Mal kommt er eher, und er hilft dir lieber beim Bauen.

## Bestand

| Baustein | Vorhanden | Fehlt |
|---|---|---|
| Ort | Feuer als Treffpunkt, Förmlinge kommen abends von selbst (`ActionKind.Warm`, `KnownFire`) | Sitzplätze: Sie sitzen nicht sichtbar im Kreis |
| Essen | Gegartes liegt am Feuer, wird zuerst gegessen (`rezepte.json`) | Essen anbieten; erkennen, dass zwei gemeinsam essen |
| Bereitschaft | Nutzenbewertung, Geselligkeit, Freude als Bau-Boost (`JoyWorkBoost`) | Einladung als Handlung, Zusage oder Absage mit Grund |
| Gedächtnis | Orte und Sichtungen (ADR 0019) | Erinnerung an Personen und gemeinsame Erlebnisse |
| Anzeige | Infofenster mit Handlung und Grund, Gedankenblasen, Chronik als Text | Was einer vom anderen hält, in Worten |

## Regeln

- **Einladen:** Die Spielfigur steht höchstens 3 Felder entfernt, das Feuer brennt, und Gegartes liegt am Feuer oder im
  Lager. Der andere muss die Einladung hören können: Wer schläft oder zu weit weg ist, bekommt sie nicht mit.
- **Zusage oder Absage ohne Würfeln:** Der Eingeladene vergleicht den Nutzen der Einladung mit dem, was er gerade tun
  will. In die Einladung zählen Hunger, Geselligkeit, Entfernung zum Feuer und Vertrauen. Gewinnt etwas anderes, sagt er
  ab, und genau das ist der Grund: „ist zu müde“, „muss erst trinken“, „baut gerade“, „kennt dich kaum“.
- **Not geht vor:** Flucht, großer Durst und Erschöpfung schlägt keine noch so gute Beziehung.
- **Zusage gilt:** Er geht zum Feuer und wartet dort bis zu einer Stunde. Kommt der Gastgeber nicht, ist er enttäuscht.
- **Gemeinsam gegessen** haben zwei nur, wenn beide am selben brennenden Feuer innerhalb einer halben Stunde essen. Reine
  Nähe zählt nicht. Das gilt auch ohne Einladung, also ebenso zwischen zwei Förmlingen, die du nicht spielst.
- **Beziehung** je Förmling und Gegenüber: *Bekanntheit* (wie gut kennt er ihn) und *Vertrauen* (gute und schlechte
  Erfahrungen). Jede Seite hat eigene Werte. Angelegt wird sie erst bei der ersten echten Begegnung.
- **Kein Ausnutzen:** Mit demselben Gegenüber zählt je Tag nur die erste gemeinsame Mahlzeit. Wiederholtes Einladen nach
  einer Absage bringt am selben Tag nichts.
- **Wirkung:** Vertrauen macht die nächste Zusage und die Hilfe bei deinen Bauvorhaben wahrscheinlicher. Es wirkt
  zusätzlich zur Freude vom Feuer; beides zusammen ist gedeckelt.
- **Nur Erlebtes zählt** (ADR 0020): Wer nicht dabei war, weiß nichts davon. Hörensagen kommt später.

## Schritte

Jeder Schritt mit Tests, `lauf`-Vergleich, Bildrate und Screenshots. Merge nach Adrians Test im Spiel.

1. **Beziehung und Ereignis:** Beziehung je Paar und ein Begegnungs-Ereignis mit Id, Zeit, Ort, Beteiligten und Ergebnis.
   Vorher ADR (nächste freie Nummer) und Begriffe in `CONTEXT.md`. *Fertig, wenn* ein Ereignis genau einmal wirkt,
   beide Seiten eigene Werte haben und ein Unbeteiligter nichts davon weiß.
2. **Gemeinsam essen am Feuer:** Erkennen der gemeinsamen Mahlzeit, Sitzplätze im Kreis ums Feuer, Chronikeintrag.
   Die Lichtung bekommt dafür mehr Förmlinge (Vorschlag: vier statt zwei). *Fertig, wenn* zwei Förmlinge ohne
   Zutun gemeinsam essen und die Beziehung sich nur dann ändert, wenn beide wirklich gegessen haben.
3. **Einladen:** Knopf im Infofenster eines Förmlings, Zusage oder Absage mit Grund als Gedankenblase und im
   Infofenster, Weg zum Feuer, Warten, Enttäuschung. *Fertig, wenn* Tests je einen Fall für Zusage und jeden
   Absagegrund zeigen und keine Not übergangen wird.
4. **Folgen spüren:** Vertrauen wirkt auf die nächste Einladung und aufs Bauen. Das Infofenster sagt es in Worten („kennt
   Ada gut und vertraut ihr“). *Fertig, wenn* derselbe Förmling in gleicher Lage vor der gemeinsamen Mahlzeit absagt und
   danach zusagt.
5. **Spieltest** nach Kap. 4.3 der Spielvision: Ist erkennbar, was zu tun ist, warum etwas scheitert und wer dabei war?

## Bewusst später

Hörensagen, Streit und Versöhnung, Familie, Lernen durch Zuschauen, Feste. Das Nachlegen von Holz durch andere Förmlinge
gehört noch zu Meilenstein 1 und steht in `offene-punkte.md`.
