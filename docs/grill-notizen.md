# Kringelheim: Festgelegte Entscheidungen (Grill-Session 04.12.2026)

Laufende Mitschrift; Begriffe siehe ../CONTEXT.md, schwer umkehrbare Entscheidungen siehe adr/.

## Rahmen
- Hobbyprojekt, Adrian arbeitet allein.
- Godot 4.4 .NET, C# (ADR 0002).
- Browser-Prototyp „Kringelheim 3D“ ist Ideensammlung, keine Vorlage.

## Spielidee
- Dorf in lebendigem Ökosystem am Leben halten und bauen.
- Spielfigur ist ein Förmling mit dem Amt des Architekten; plant per Bauplan, Förmlinge bauen, die Spielfigur packt mit an.
- Spielfigur ist verwundbar und kann abgewählt werden; danach ohne Baurecht weiterleben oder vertrieben werden.
- Förmlinge: Name und Formen-Look aus dem Prototyp, ohne Formboni.
- Merkmale (Mut, Fleiß, Geselligkeit, erweitert um z. B. Ehrgeiz, Neugier, Geschick) gewichten die Nutzenbewertung; Vererbung, Altern, Generationen wie im Prototyp.
- Architekt baut frei aus Bauteilen: Wände ziehen, Decken zuweisen, Böden, Deko (Fackeln), dazu Ackerbau.
- Wände auf Feldkanten, Räume werden automatisch erkannt und von Förmlingen bewertet (ADR 0008).
- Mehrstöckig: ein Geschoss pro Schicht, Treppen und Leitern, Keller in Hänge möglich; Kamera blendet obere Geschosse aus.
- Gefahren: Hunger, Kälte, Krankheit, Naturereignisse, Stimmung, Raubtiere, raubende Nachbardörfer (aus Beziehungen). Keine Stachler.

- Abwahl entsteht aus Beziehungen: Wünsche, Hunger, Verluste verändern die Beziehung jedes Förmlings zum Architekten; Unmut steckt an; bei Mehrheit Abstimmung. Ehrgeizige Herausforderer können Anhänger sammeln.
- Kein festes Ende: endlose Sandbox, Richtung durch Wünsche der Förmlinge.

## Welt und Simulation
- Sechseck-Felder mit Höhenschichten (ADR 0001), Terraforming möglich.
- Zufällige, begrenzte Insel aus Seed (ca. 64 × 64 Felder, ~20 Schichten).
- Echtzeit mit Pause und Zeitraffer; ein Jahr ca. 30 bis 40 Minuten bei 1×.
- Fließendes Wasser von Anfang an (ADR 0005), voller Kreislauf mit Regen, Versickern, Verdunsten, Jahreszeiten.
- Breites Ökosystem von Anfang an, Arten als Daten (ADR 0003).
- Pflanzen als Bewuchs pro Feld, Tiere als Individuen (ADR 0004).
- Gemeinsames Lebewesen-Modell für Tiere und Förmlinge (ADR 0006).
- Entscheidungen nach Nutzen, später ML-fähig (ADR 0007).

- Temperatur pro Feld (Jahreszeit, Tageszeit, Höhe, Feuer, Räume halten Wärme).
- Material physisch als Stapel in der Welt, Lager, Förmlinge tragen (ADR 0009).
- Krankheiten entstehen aus Ursachen in der Welt (Verderben, schmutziges Wasser, Unterkühlung) und stecken an, auch zwischen Tieren und Förmlingen.
- Terraforming als Bauplan: Förmlinge graben/schütten schichtweise, Erde als Stapel; dazu natürliche Erosion durch Wasser.

## Optik
- Low-Poly, feste Schrägkamera, 2,5D durch sichtbare Höhenschichten.
- Diorama-Look, aber weniger hell und pastellig, etwas natürlichere Farben und Licht.

## Erster Meilenstein
- Lebendige Welt ohne Dorf; Beobachter-Kamera mit Zeitraffer, Infos per Klick und Populationskurven. Spielfigur kommt mit dem Dorf.

## Plan (von Adrian bestätigt am 04.12.2026)
1. Lebendige Welt: Sechseck-Insel aus Seed mit Schichten, Wasserkreislauf, Temperatur, Erosion, Bewuchs und Tiere auf dem gemeinsamen Lebewesen-Modell; Beobachter-Kamera, Zeitraffer, Infos per Klick, Populationskurven.
2. Das Heimatdorf: Förmlinge und Spielfigur als Architekt, Bauen aus Bauteilen mit Räumen und Geschossen, Stapel und Lager, Acker, Terraforming per Bauplan.
3. Gesellschaft: Merkmale und Vererbung, Beziehungen, Wünsche, Abwahl und Herausforderer, Krankheiten.
4. Nachbardörfer: weitere Dörfer mit Handel, Freundschaft und Raub, Vertreibung der Spielfigur.

## Meilenstein 2: Heimatdorf (Grill-Session ab 04.12.2026, 23:55)
- Spielfigur per Klick steuern: Ziel anklicken, sie läuft selbst hin; Kamera bleibt frei.
- Baupläne nur im bekannten Gebiet (wo die Spielfigur schon war); Unerkundetes liegt im Nebel.
- Bauen ganz einzeln: Wände Kante für Kante ziehen, Böden und Decken Zelle für Zelle malen; kein automatisches Raum-Werkzeug.
- Bauplatz entsteht von selbst: die erste Wand legt Lage und Drehung fest, der Bauplatz wächst beim Weiterbauen mit, Einebnen wird bei Bedarf als Bauplan ergänzt.
- Bauplätze berühren sich nie: mindestens eine Bauzelle Abstand (Nachtrag in ADR 0010).
- Arbeit wird nur über Dringlichkeit von Bauplänen gelenkt; keine Berufe, keine direkten Befehle. Förmlinge entscheiden nach Nutzen, Beziehung zum Architekten beeinflusst den Einsatz.
- Spielbeginn als Ankunft: Spielfigur plus 4 bis 6 Förmlinge mit ein paar Stapeln, keine Bauwerke; die Welt ist vorher einige Jahre gelaufen.
- Saatgut kommt aus der Natur: jede wilde Pflanzenart ist anbaubar, Ertrag hängt von Feuchtigkeit und Temperatur ab; Kultivierung über Generationen denkbar.
- Förmlinge beanspruchen selbst ein Zuhause (Bett, später Raum oder Haus); ohne Platz schlafen sie schlecht und äußern Wünsche; Familien und Freunde wollen zusammen wohnen.
- Bauteile gibt es aus mehreren Materialien (Holz, Lehm, Stein …) mit eigener Wärme, Haltbarkeit, Brandgefahr, Optik und Arbeitsaufwand; Materialien als Daten.
- Kurze Verarbeitungsketten (ein Schritt, z. B. Stamm zu Brettern, Lehm zu Ziegeln, Beeren zu Marmelade) in Werkstätten = Raum mit passendem Möbel; Ausbau später, wenn es Spaß macht.
- Jede Öffnung ist eine Tür (Bauteil auf einer Kante): Förmlinge öffnen und verriegeln, Tiere nicht; offene Türen lassen Wärme entweichen. Wände und geschlossene Türen sind für Tiere Hindernisse.
- Einblick ins Dorf: Infofenster per Klick (Bedürfnisse, Merkmale, Beziehungen, Zuhause, aktuelle Handlung samt Grund), Gedankenblasen über den Köpfen, Chronik.

### Reihenfolge Meilenstein 2 (von Adrian bestätigt am 05.12.2026)
1. Förmlinge kommen an: Ankunft, Förmlinge auf dem Lebewesen-Modell, Stapel und Lager, Tragen; Spielfigur per Klick, bekanntes Gebiet mit Nebel; Infofenster, Gedankenblasen, Chronik.
2. Bauen: Baupläne mit Dringlichkeit, Wände, Türen, Böden und Decken einzeln, wachsender Bauplatz mit Abstand, Einebnen, Räume, Geschosse, Materialien.
3. Wohnen und Arbeiten: Zuhause und Betten, Möbel, Werkstätten mit kurzen Ketten, Wärme in Räumen.
4. Äcker und Terraforming: Saatgut sammeln, Äcker anlegen, Graben und Aufschütten.
