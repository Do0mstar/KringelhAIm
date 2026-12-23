# KringelhAIm – Spielvision und Entwicklungsfahrplan

**Konzeptstand:** 20. Dezember 2026  
**Status:** Design-Briefing für den Entwicklungs-Worker; keine Behauptung über bereits implementierte Funktionen.  
**Ziel:** Von der Ökosystemsimulation zum generationenübergreifenden Steinzeit-Lebens- und Gesellschaftsspiel.  
**Priorität:** Erst das alltägliche Leben am Lagerfeuer, dann Kooperation und Siedlungen, schließlich Monumente.

> Ein Förmling allein kann überleben. Erst gemeinsam mit anderen kann er etwas erschaffen, das ihn überdauert.

---

## 1. Auftrag und Leitidee

KringelhAIm soll eine lebendige, weitgehend selbstständig simulierte Welt sein. Der Spieler erlebt sie durch **einen einzelnen eigenen Förmling**, nicht als allwissender Verwalter einer Kolonie. Über das eigene Handeln, Beziehungen, Wissen und Kooperation können Menschen – in der Spielwelt Förmlinge – gemeinsam immer komplexere Vorhaben verwirklichen.

Das Setting ist historisch inspirierte Steinzeit mit Entwicklungsmöglichkeiten bis hin zu einer sesshaften, megalithbauenden Gemeinschaft. Es handelt sich nicht um die exakte Rekonstruktion einer bestimmten Kultur oder Epoche. Die Welt darf eigene Arten, Traditionen und Bauformen hervorbringen.

Die technischen Systeme sind ein Mittel, nicht der eigentliche Spielinhalt. Das Spielerlebnis soll einer kleinen Telenovela ähneln: individuelle Figuren, Freundschaften, Streit, Alltag, glückliche Zufälle, Verluste und generationenübergreifende Geschichten. Die Spieler sollen sich an Förmlinge und deren Schicksale erinnern, nicht vor allem an Zahlen oder Produktionsraten.

### Drei ineinandergreifende Ebenen

| Ebene | Aufgabe | Sichtbarkeit für den Spieler |
|---|---|---|
| Welt- und Ökosystemsimulation | Wetter, Jahreszeiten, Vegetation, Tiere, Ressourcen, Gefahren, Veränderungen der Umwelt | Vor allem sichtbare Auswirkungen und erlebte Phänomene; interne Berechnungen bleiben verborgen |
| Core Gameplay | Überleben, Erkunden, Handwerk, Bauen, Nahrung, soziale Interaktionen, Kooperation | Direkte Interaktion über den eigenen Förmling |
| Geschichtenmotor | Persönlichkeit, soziale Bindungen, Erinnerungen, Folgen bedeutender Ereignisse, Lebenschroniken | Beobachtbares Verhalten, Begegnungen, Erzählanlässe und Chronik |

Die drei Ebenen greifen ineinander. Ein Wolfsangriff ist ein Weltereignis. Ein verletzter Freund löst soziale Reaktionen aus. Der Spieler kann darauf mit Hilfe oder einem Bauprojekt reagieren. Es braucht keinen vorgegebenen Questablauf.

### Verbindliche Designentscheidungen

- Der Spieler kontrolliert **genau einen eigenen Förmling**. Andere Förmlinge bleiben eigenständige Agenten.
- Für den eigenen Förmling sind direkte Handlungs- oder Arbeitsaufträge möglich. Andere werden angesprochen, gebeten oder zur Teilnahme motiviert, nicht wie Einheiten kommandiert.
- Der Tod des Spielerförmlings führt zum Wechsel zu einem eigenen lebenden Nachkommen. Gibt es keinen Nachkommen mehr, endet das Spiel.
- Verstorbene Förmlinge sollen eine Lebenschronik erhalten, die ihr tatsächliches Leben zusammenfasst.
- Fortschritt soll aus Wissen, praktischen Fähigkeiten, Ressourcen und sozialer Kooperation entstehen, nicht primär aus einem globalen Forschungsbaum.
- Große Bauwerke sind langfristige Ambitionen, kein Bestandteil des ersten spielbaren Meilensteins.
- Die Welt ist kein reines Produktionsnetz. Tiere, Wetter und natürliche Ressourcen behalten ihr Eigenleben.
- Spaß und nachvollziehbare Entscheidungen gehen vor zusätzlicher Simulationsdetailtiefe.
- **Charmant versagen** (Adrian, 22.12.2026): „Wenn man es schon nicht hinkriegt, dann wenigstens charmant versagen.“ Ein Fehlschlag soll sichtbar, nachvollziehbar und möglichst komisch sein statt nur zu bestrafen. Beim Bauen dürfen Steine wegfliegen und Türme einstürzen; wer ruhig baut, muss trotzdem verlässlich ans Ziel kommen.

---

## 2. Anschluss an das bestehende Projekt

Das vorhandene Ökosystem ist das Fundament und soll nicht für den neuen Spielmodus ersetzt werden. Die lokale README-Arbeitsfassung vom 15.12.2026 beschreibt eine Godot-4.4-/C#-Simulation mit Hexfeldern, Jahreszeiten, Pflanzen, Tieren sowie ersten landwirtschaftlichen und baulichen Tätigkeiten der Förmlinge. Der C#-Simulationskern lässt sich unabhängig von der Godot-Darstellung ausführen.

Vor Umsetzung ist der **aktuelle Repository-Stand** zu prüfen. Dieses Briefing wurde aus dem Designgespräch und vorhandenen Arbeitsdokumenten erstellt, nicht aus einer erneuten Prüfung des aktuellen Main-Branches. Keine geplante Mechanik als bereits vorhanden voraussetzen.

Vorhandene Konzepte berücksichtigen:

- `Kringelheim_Gesamtplan.md` (Arbeitsfassung 0.4 vom 15.12.2026): Ökosystem-Phasen, Gedächtnis, Performance, Kampf und universelles Skillsystem.
- `Kringelheim_Notizen.md`: Lernen durch Beobachtung, emergente Sozialregeln, Ereignisprotokoll.
- `README.md`: bisherige Projektbeschreibung, Runner und Testmöglichkeiten.

Die bekannten Ökosystem-Phasen und Referenzläufe behalten ihre Gültigkeit. Ein kontrolliertes Spielszenario kann parallel vorbereitet werden; es soll keine Instabilität der Wildtierökologie durch versteckte Ausgleichsmechaniken kaschieren.

**An den Worker:** Vor neuen Implementierungen bestehende Datenstrukturen, Tätigkeiten, Bauaufträge, Bedürfnisse, Persistenz und Ereignisse inventarisieren. Vorhandenes wiederverwenden, Doppelimplementierungen vermeiden und zunächst kleine integrierte Testfälle entwickeln. Dieses Dokument legt keine konkreten Klassen- oder Verzeichnisnamen im aktuellen Quellcode fest.

---

## 3. Der Core Gameplay Loop

Im frühen Spiel:

1. Eigene Bedürfnisse erkennen: Hunger, Durst, Ruhe, Schutz.
2. Die unmittelbare Umgebung erkunden und Material bzw. Nahrung finden.
3. Nahrung zubereiten, Feuer unterhalten und einen einfachen Lebensraum schaffen.
4. Andere Förmlinge kennenlernen, mit ihnen essen, arbeiten und sich gegenseitig helfen.
5. Fähigkeiten durch wiederholte Tätigkeiten und Beobachtung entwickeln.
6. Gemeinsam Vorhaben durchführen, die allein schwieriger oder nicht möglich wären.
7. Von den Auswirkungen der eigenen Entscheidungen und den Geschichten der anderen Figuren lernen.

Der Loop soll sich organisch erweitern. Mehr Nahrung erlaubt Teilen und gemeinsame Mahlzeiten; mehr Kooperation ermöglicht bessere Unterkünfte und verlässlichere Versorgung; gewonnene Zeit erlaubt Handwerk, Unterricht und größere Bauprojekte.

### Rolle des Spielers und Autonomie

| Eigener Förmling | Andere Förmlinge |
|---|---|
| Bewegen, erkunden, sammeln, essen, trinken, arbeiten | Handeln entsprechend eigener Bedürfnisse, Erinnerungen und Fähigkeiten |
| Bauprojekt auswählen und beginnen | Entscheiden, ob und wann sie sich beteiligen |
| Nahrung teilen, einladen, Unterstützung erbitten | Einladungen und Bitten annehmen, verschieben oder ablehnen |
| Handlungen beobachten, üben, lernen, unterrichten | Eigenständig lernen und eigene Vorhaben verfolgen |

Eine Ablehnung ist kein Fehler, sondern potenziell interessantes Gameplay. Die anderen Förmlinge können müde sein, eigene Verpflichtungen haben oder dem Spieler nicht vertrauen. Zugleich soll der Spieler verständliche Möglichkeiten haben, diese Situation zu beeinflussen, statt auf Zufall warten zu müssen.

**Offen:** genaue Steuerung (direkte Bewegung, Klickziele, Arbeitsaufträge), Pausen- und Zeitbeschleunigung, Verhalten des eigenen Förmlings ohne neuen Auftrag. Für den ersten Prototyp die vorhandenen Eingabe- und Zeitsysteme nutzen, soweit passend.

---

# Teil A – Zuerst der Alltag

## 4. Vertical Slice 01: Das erste Lagerfeuer

### Ziel des ersten Meilensteins

Eine kurze Spielrunde soll bereits interessant sein, obwohl noch keine Siedlung, kein großer Gebäudebaum und keine Monumente existieren. Der Spieler und die anderen Förmlinge müssen miteinander und mit der Umwelt interagieren können.

**Erstes Erfolgserlebnis:** Der Spieler errichtet eine Feuerstelle, bereitet Nahrung zu und erlebt eine gemeinsame Mahlzeit mit einem anderen Förmling.

### Ausgangslage (Vorschlag für eine kontrollierte Testwelt)

- Gemäßigter Wald mit einer Lichtung und erreichbarer Wasserstelle.
- Eigenständige Pflanzen- und Tierwelt aus der vorhandenen Simulation.
- Zunächst ein Spielerförmling und wenige autonome Förmlinge (z. B. insgesamt 4–8; noch kein festes Balancing).
- Erreichbare Äste, Steine, Brennholz und verfügbare Nahrung.
- Keine vollständige Siedlung, keine umfangreiche Startökonomie.
- Für isolierte Tests optional reproduzierbare Startvorräte; im normalen Spiel müssen Ressourcen beschafft werden.

### 4.1 Mindestumfang der ersten spielbaren Schleife

| Tätigkeit | Funktion |
|---|---|
| Erkunden | Nahrung, Wasser, Holz, Steine und andere Personen finden |
| Sammeln | Ressourcen aufnehmen und tragen |
| Trinken und essen | Bestehende Bedürfnismechanik nutzen |
| Feuerstelle errichten | Ein kleines dauerhaftes Bauobjekt in der Welt schaffen |
| Feuer versorgen | Brennstoff sammeln, nachlegen, Feuer erlöschen lassen |
| Nahrung zubereiten | Rohstoff in eine zubereitete Mahlzeit umwandeln |
| Essen teilen / zum Essen einladen | Erste explizite Handlung mit sozialem Ergebnis |
| Ruhen / schlafen | Energie regenerieren und zwischen Arbeit und Erholung wählen |

Die erste Feuerstelle soll **ein benutzbares Objekt** sein, nicht nur Dekoration oder ein Fortschrittsbalken. Sie kann mehrere Funktionen besitzen: Licht, Wärme, Zubereitung von Nahrung und als Ort, an dem Förmlinge zusammenkommen. Wetter- und Temperatureffekte erst koppeln, wenn die dafür benötigten Weltzustände tatsächlich vorliegen.

### 4.2 Minimaler Ablauf

1. Der Spieler findet und sammelt Material.
2. Er wählt einen gültigen Platz für die Feuerstelle.
3. Er bringt das Material zur Baustelle und errichtet die Feuerstelle.
4. Er beschafft Brennstoff und Nahrung.
5. Er nutzt das Feuer zur Zubereitung.
6. Er bietet einem anderen Förmling eine Mahlzeit an.
7. Der andere Förmling nimmt freiwillig an oder lehnt nachvollziehbar ab.
8. Die Mahlzeit stillt Hunger und erzeugt bei tatsächlicher gemeinsamer Interaktion ein soziales Ereignis.
9. Die Begegnung kann die spätere Bereitschaft zur Zusammenarbeit beeinflussen.

Der Spieler soll die Folgen im Verhalten sehen können, ohne einen internen Beziehungswert optimieren zu müssen.

### 4.3 Abnahmekriterien für Vertical Slice 01

- [ ] Der Spieler kann genau einen Förmling steuern; andere handeln weiterhin autonom.
- [ ] Nahrung, Brennstoff und Baumaterial kommen aus der simulierten Welt oder aus klar definierten Testvorräten.
- [ ] Eine Feuerstelle wird tatsächlich gebaut, kann benutzt werden und verbraucht begrenzte Ressourcen.
- [ ] Fehlendes Material, erloschenes Feuer oder unterbrochene Arbeit führen zu nachvollziehbaren Zuständen.
- [ ] Zubereitung und Verzehr verändern die Ressourcen- und Bedürfnisbilanz korrekt.
- [ ] Mindestens eine Mahlzeit kann mit einem NPC geteilt werden; es gibt keine erzwungene Zustimmung.
- [ ] Eine positive gemeinsame Erfahrung kann gespeichert und später bei einer Entscheidung berücksichtigt werden.
- [ ] Bestehende Ökosystem-Referenztests bleiben nutzbar.
- [ ] Im praktischen Spieltest ist erkennbar, was zu tun ist, warum etwas scheitert und welche Figur an der Begegnung beteiligt war.

Keine Monumente, keine Generationenwechsel, keine vollständige Siedlungswirtschaft und kein komplexer Technologiebaum für diesen ersten Meilenstein erforderlich.

### 4.4 Was unmittelbar danach folgt

**Vertical Slice 02 – Das erste Zuhause:** Windschutz, kleine Hütte, Lagerplatz und einfache Fisch-/Nahrungsverarbeitung. Der Spieler kann seine Lebensbedingungen sichtbar und dauerhaft verbessern.

**Vertical Slice 03 – Das erste gemeinsame Bauwerk:** Eine größere Hütte oder ein anderes kleines Bauwerk, für dessen entscheidenden Arbeitsschritt der Spieler die freiwillige Hilfe eines anderen Förmlings benötigt. Das erste Ziel ist eine echte kooperative Handlung, nicht eine große Einwohnerzahl.

---

## 5. Alltägliches Leben, Zeit und Bedürfnisse

Die Förmlinge sollen keine starren Dauerschleifen aus Arbeiten und Essen bilden. Bedürfnisse, Uhrzeit, Wetter, Ort, Sicherheit und soziale Verpflichtungen konkurrieren miteinander.

Ein plausibler Spieltag könnte so aussehen (Designbeispiel, kein historischer Stundenplan):

| Zeitpunkt | Mögliche Tätigkeiten |
|---|---|
| Morgen | Aufstehen, Feuer versorgen, essen, Werkzeuge und Material prüfen |
| Tag | Sammeln, Fischen, Jagen, Handwerk, Bauen, Erkunden, gegenseitige Hilfe |
| Abend | Kochen, gemeinsame Mahlzeiten, Gespräche, Spiel und Erholung |
| Nacht | Schlafen, Wärme erhalten, auf unmittelbare Gefahren reagieren |

Der Tagesablauf entsteht aus Entscheidungen. Ein Regenschauer, ein verletzter Freund oder fehlende Nahrung kann ihn verändern.

Langfristig können hinzukommen: Vorratshaltung, Tierhaltung, Ackerbau, Kleidung, Reparaturen, Krankenpflege, Kinderbetreuung, Unterricht, Schmuck, Freizeit, Rituale und Feste. Nicht alles muss zunächst simulierte Arbeit sein; zuerst die Tätigkeiten auswählen, die sichtbare Entscheidungen und Geschichten ermöglichen.

---

# Teil B – Handwerk, Bauen und Kooperation

## 6. Progression durch Können und Wissen

Fähigkeiten gehören dem einzelnen Förmling. Es gibt keinen automatischen Skill-Transfer an die gesamte Siedlung oder an Nachkommen.

Das bestehende Skillsystem-Konzept unterscheidet bereits Wissen K, Können P und Routine R. Diese Trennung übernehmen, sofern sie zum aktuellen Code passt:

- **Wissen:** Welche Verfahren kennt die Figur durch Beobachtung, Anleitung oder eigene Entdeckung?
- **Können:** Wie gut beherrscht sie die praktische Ausführung?
- **Routine:** Wie vertraut ist sie aktuell mit der Tätigkeit?
- **Erfahrung:** Welche Tätigkeit oder Ressource war in einer konkreten Situation hilfreich?

Ein Kind, das einer Steinmetzin zusieht, kann das Verfahren kennenlernen, besitzt dadurch aber noch nicht dasselbe praktische Können. Erst selbst ausgeführte Arbeit und Rückmeldung erzeugen praktische Übung. Lernen, Warten und tatsächlich ausgeführte Arbeit sauber unterscheiden.

### Fähigkeitsbereiche (langfristiger Baukasten, keine sofortige Aufgabenliste)

| Bereich | Beispiele |
|---|---|
| Überleben und Versorgung | Sammeln, Pflanzenkunde, Fischen, Jagen, Kochen, Konservieren |
| Rohstoffe und Handwerk | Holzgewinnung, Steingewinnung, Holzbearbeitung, Steinbearbeitung, Töpferei, Flechten, Weben |
| Konstruktion | Hölzerne Tragwerke, Lehmverarbeitung, Mauerbau, Fundamentierung |
| Landwirtschaft | Pflanzenanbau, Tierhaltung |
| Sozial und kulturell | Koordination, Unterricht, Fürsorge, Kommunikation, Kunst und Geschichten |

### Natürliche Progression am Beispiel Steinbearbeitung

1. Ein Förmling kann geeignete Steine sammeln und einfache Werkzeuge erzeugen.
2. Durch Übung werden Bearbeitung, Materialauswahl und Qualität besser.
3. Er kann passend geformte Werkstücke und widerstandsfähigere Verbindungen herstellen.
4. Andere erlernen das Verfahren durch Beobachtung und Anleitung.
5. Die Gemeinschaft kann anspruchsvollere Bauteile herstellen und damit stabile größere Strukturen bauen.

**Keine willkürlichen Level-Sperren:** Wo ein Verfahren bekannt und prinzipiell ausführbar ist, darf ein Anfänger es versuchen. Fehlversuche, hoher Arbeitsaufwand, Materialverluste oder schlechte Qualität begrenzen den praktischen Erfolg. Eine physikalisch unmögliche Handlung ist dagegen nicht durch bloß längeres Arbeiten lösbar.

Das Ziel ist keine perfekte Eins-zu-eins-Materialsimulation, sondern eine verständliche kausale Verbindung zwischen Wissen, Können und Bauqualität.

---

## 7. Modulares Bausystem

Gebäude sollten aus funktionalen Komponenten beziehungsweise Baugruppen zusammengesetzt werden. Das erlaubt Erweiterungen und Varianten, ohne für jedes Bauwerk eine neue unabhängige Mechanik zu schreiben.

### Erste und spätere Komponenten

| Komponente | Beispielhafte Funktion |
|---|---|
| Feuerstelle | Wärme, Licht, Nahrungszubereitung |
| Dach / Windschutz | Schutz vor Wetter, ggf. Wärmeverlust reduzieren |
| Tragwerk | Lasten tragen |
| Wände / Abgrenzung | Schutz, räumliche Trennung |
| Schlafplatz | Ruhe und geschütztes Schlafen |
| Lagerfläche | Ressourcen bereitstellen und aufbewahren |
| Arbeitsfläche | Handwerk oder Nahrungsverarbeitung ermöglichen |
| Fundament / Unterbau | Untergrund und Lastübertragung |
| Zugang / Verbindung | Erreichbarkeit, Laufwege, Verbindung mehrerer Teile |

Im ersten Slice reichen wenige Bauobjekte mit einfachen Zuständen und Funktionen. Ein vollständig freies konstruktives Bausystem, strukturelle Graphen und beliebige Kombinationen sind spätere Erweiterungen, keine Voraussetzung für das Lagerfeuer.

### Beispiel: Entwicklung der Feuerstelle

```text
Feuerstelle
├── Kochplatz / Kochgestell → gemeinsame Mahlzeiten
├── Räuchergestell         → haltbarere Nahrung
├── Lehmofen               → spätere Koch- und Brennverfahren
└── Gemeinschaftsfeuer     → Treffpunkt und größere Mahlzeiten
```

Diese Zweige sind funktionale Erweiterungen, keine zwingend lineare Tech-Tree-Reihenfolge. Ein Trockengestell könnte auch unabhängig von einer Feuerstelle entstehen. Bereits gebaute Feuerstellen müssen nicht verschwinden, nur weil fortgeschrittenere Nahrungsverarbeitung verfügbar ist.

### Grober Gebäudebaum

| Bereich | Einfach: Individuum | Fortgeschritten: kleine Gruppe | Gemeinschaftlich: Siedlung |
|---|---|---|---|
| Unterkunft | Windschutz | Hütte | Lang- oder Gemeinschaftshaus |
| Nahrung | Feuerstelle | Kochplatz, Trocknungs-/Räuchergestell | Gemeinschaftsküche |
| Lagerung | Ablageplatz | Vorratsgrube | Vorratshaus |
| Handwerk | Bearbeitungsplatz | Werkplatz | Spezialisierte Werkstatt |
| Wasser | Schöpfstelle | Brunnen, soweit örtlich möglich | Zisterne / Wasserbau |
| Landwirtschaft | Wildpflanzen sammeln, kleines Beet | Feld, Tiergehege | Bewässerung und gemeinschaftliche Felder |
| Fischfang | Angel-/Fangplatz | Reuse | Fischwehr |
| Schutz | Dornenbarriere | Zaun | Palisade |
| Transport | Korb, Tragehilfe | Schlitten | Wege, Brücken |
| Kultur | Grab/Gedenkort | Gedenkstein, Dolmen | Monumentalanlage |

Die Zweige sind als Beispiele gedacht. Rohstoffvorkommen, Versuchsmöglichkeiten und vorhandenes Wissen sollen bestimmen, welche davon sinnvoll werden.

### Bauzustand und Arbeitsfortschritt

Für die erste Umsetzung genügen konzeptionell:

- Bauvorhaben mit Zieltyp, Position, benötigtem Material und Fortschritt.
- Materialbeschaffung und Materialbereitstellung getrennt von aktiver Bauarbeit.
- Bauphasen mit erfüllbaren Voraussetzungen.
- Nutzbares Bauobjekt nach Abschluss der notwendigen Schritte.
- Unterbrechen und Fortsetzen, ohne Material doppelt zu verbrauchen oder Fortschritt doppelt zu zählen.

Später kann jedes Bauteil Eigenschaften wie Qualität, Tragfähigkeit, Verbindungsqualität, Wetteranfälligkeit und Verschleiß erhalten. Eine einfache Stabilitätsbewertung beim Abschluss oder bei Änderungen genügt als erster Ansatz. Echtzeit-Rigid-Body-Physik für jedes Bauteil ist nicht erforderlich.

Beispiel: Ein grob bearbeitetes Steinteil kann für eine niedrige Mauer genügen, aber wegen seiner Auflagefläche nicht zuverlässig als Teil eines monumentalen Steintors funktionieren. Schlechte Konstruktionen können beschädigt werden, versagen oder einstürzen. Kritische Änderungen sollen sich für den Spieler durch erkennbare Probleme ankündigen.

---

## 8. Skalierung von Bauarbeit

Nicht jedes große Gebäude benötigt dauerhaft eine bestimmte Mindestzahl an Arbeitern. Ein Bauprojekt wird in Teilaufgaben zerlegt:

- Material finden und herstellen.
- Material transportieren und lagern.
- Untergrund vorbereiten.
- Teile anfertigen.
- Teile positionieren und verbinden.
- Fertiges Bauwerk warten oder reparieren.

Es gibt zwei getrennte Arten von Anforderungen:

1. **Gesamtarbeit:** Ein einzelner Förmling kann grundsätzlich lange daran arbeiten, wenn der Schritt ohne Hilfe machbar ist.
2. **Gleichzeitige Voraussetzungen:** Manche Tätigkeiten erfordern gemeinsam verfügbare Kraft, Werkzeuge, Platz, Fähigkeiten oder Koordination.

So kann ein Förmling wochenlang Holz sammeln, aber einen zu schweren Balken nicht allein einsetzen, solange ihm geeignete Hebe-/Transporthilfen und Helfer fehlen. Die Mindestanzahl ist keine künstliche Freischaltbedingung für das ganze Gebäude; sie ergibt sich aus der konkreten Teilhandlung.

Mehr Arbeiter sollen nicht unbegrenzt linearen Fortschritt erzeugen. Parallele Arbeit hilft, begrenzte Arbeitsflächen, fehlender Nachschub, Wege und Koordination können den Nutzen begrenzen. Eine einfache Begrenzung der Arbeitsplätze und unabhängige Teilaufgaben reichen zunächst aus; eine komplexe Skalierungsformel erst bei Bedarf balancieren.

| Entwicklungsstufe | Beispielhafter Arbeitsumfang |
|---|---|
| Einzelarbeit | Feuerstelle, Ablage, Windschutz |
| Kleine Kooperation | Hütte, Gestell |
| Mehrere Helfer | Gemeinschaftshaus, Zaun, Brücke |
| Organisiertes Projekt | Steintor, Plattform, Palisade |
| Langfristige Gemeinschaftsleistung | Monument, große Terrassen- oder Grabanlage |

Arbeiterzahlen und Arbeitszeiten sind später durch Spieltests festzulegen. Keine historischen Bevölkerungs- oder Arbeitskräftezahlen direkt ins Spiel übernehmen.

---

# Teil C – Individuen, soziale Bindungen und Geschichten

## 9. Sozialmechanik

Beziehungen sind eine Voraussetzung für freiwillige Zusammenarbeit, nicht bloß ein abstrakter Bonus.

Für eine erste Version reichen wenige nachvollziehbare Größen:

- Bekanntheit / gemeinsam verbrachte Zeit.
- Vertrauen oder positive/negative Erfahrung mit einem bestimmten Gegenüber.
- Erinnerungen an einzelne bedeutende gemeinsame Ereignisse.

Später können Zuneigung, Respekt vor Fähigkeiten, Rivalität, Familienbindung, Angst, Verpflichtungen und Gruppenbeziehungen dazukommen. Nicht sofort eine vollständige Matrix aller Eigenschaften und aller Paare anlegen.

Beziehungen dürfen asymmetrisch sein. Ein Förmling kann einen anderen respektieren, ohne ihn zu mögen. Fortschritt durch gemeinsame Erfahrung entsteht nur, wenn beide tatsächlich interagieren; reine Nähe an einer gemeinsamen Wasserstelle zählt nicht automatisch als Freundschaft.

### Interaktionen und Konsequenzen

| Handlung | Mögliche direkte Funktion im Spiel |
|---|---|
| Nahrung teilen | Versorgung und positive Begegnung |
| Gemeinsam kochen / essen | Gemeinsames Erlebnis |
| Hilfe erbitten | Freiwillige Arbeit an einem Projekt |
| Gemeinsam arbeiten | Gelegenheit zu Vertrauen, Lernen und Konflikten |
| Helfen oder retten | Bedeutsames Ereignis mit langfristiger Wirkung |
| Versprechen brechen / verweigern | Mögliche Enttäuschung, sofern die Figur dies tatsächlich wahrnimmt und bewertet |
| Lehren und üben | Wissensaustausch, gemeinsame Zeit |
| Feiern und gedenken | Gemeinschaftliche Begegnung und kulturelle Entwicklung |

Die NPCs bewerten eine Bitte anhand eigener Bedürfnisse, verfügbarer Zeit, erkannter Gefahr, erwarteten Nutzens, Fähigkeiten und bereits gemachter Erfahrungen. Beziehungen können diese Bewertung beeinflussen, aber einen akuten Hunger oder eine unmittelbare Gefahr nicht einfach außer Kraft setzen.

### Gemeinsames Essen als zentrale frühe Mechanik

- Allein essen: eigenes Bedürfnis stillen.
- Teilen: jemandem tatsächlich Nahrung anbieten.
- Gemeinsam essen: Zeit, Ort und tatsächliche Teilnahme erzeugen einen sozialen Anlass.
- Gemeinsam kochen: Versorgung, praktische Übung und Kooperation.
- Spätere größere Mahlzeiten und Feste: Treffpunkt, Austausch von Neuigkeiten, Kontakte zwischen Gruppen, mögliche Initiierung größerer Vorhaben.

Keine garantierten positiven Punkte für jede Interaktion. Der Empfänger bewertet das Ereignis. Eine Einladung muss sinnvoll bleiben und darf nicht beliebig wiederholt werden, um Beziehungen trivial zu maximieren.

---

## 10. Geschichtenmotor und Ereignispersistenz

Der Geschichtenmotor soll zunächst keine Geschichten erfinden. Er fasst wirkliche Simulationsereignisse zusammen und lässt deren Folgen im Verhalten sichtbar werden.

### Ereignistypen (schrittweise einführen)

- Teilnahme an gemeinsamer Mahlzeit, Teilen von Ressourcen.
- Gemeinsame Tätigkeit, Hilfe oder Ablehnung.
- Beginn und Abschluss eines Bauprojektes, individueller Beitrag.
- Entdeckung, Übung, Wissensvermittlung.
- Begegnung mit Gefahr, Verletzung, Rettung oder Tod.
- Bedeutende Veränderung einer Beziehung.
- Partnerschaft, Geburt, Elternschaft.
- Generationswechsel und Gedenken.

Ein prototypischer Ereigniseintrag kann u. a. stabile Ereignis-ID, Weltzeit, Typ, beteiligte Förmling-IDs, Objekt-/Projekt-ID, Ort und nachprüfbares Ergebnis enthalten. Das entspricht einem Schnittstellenentwurf; an vorhandene Ereignis- und Speicherdaten anpassen.

**Wichtig:**

- Objektive Simulationsereignisse und subjektives Gedächtnis strikt trennen. Wer eine Handlung weder beobachtet noch davon erfahren hat, darf nicht automatisch darüber Bescheid wissen.
- Dauerhafte Lebensereignisse auswählen; triviale Tick-Beobachtungen nicht endlos archivieren.
- Beteiligte, Ereigniszeit und tatsächlich geleistete Beiträge behalten.
- Ein Ereignis nur einmal verarbeiten. Speichern und Laden dürfen es nicht erneut als neues Ereignis auslösen.
- Chroniken dürfen nur rekonstruieren, was die Simulation tatsächlich erfasst hat. Vermutungen nicht als Fakten ausgeben.
- Für die erste Version genügen strukturierte Ereignisse, Auswahlregeln und Textvorlagen. Kein LLM in der Simulationsschleife erforderlich.

### Beispiel einer emergenten Geschichte

Zwei Förmlinge arbeiten wiederholt zusammen. Einer gerät in Gefahr und wird verletzt. Der andere hilft ihm. Diese tatsächlich simulierten Ereignisse können Vertrauen und eine persönliche Erinnerung erzeugen. Später wird der gefährliche Ort gemieden oder der Spieler erhält Unterstützung beim Bau eines Schutzzauns.

Das ist ein Zielbild, kein geskripteter Verlauf und kein Pflichtresultat jedes solchen Ereignisses.

### Anzeige im Spiel und Entwickleransicht

Im Spiel: erkennbare Tätigkeiten, kurze Rückmeldungen, Lebenschronik, Erinnerungen, Beziehungen soweit bekannt. Kein ständiger Datenstrom aus der Hintergrundsimulation.

In der Entwickleransicht (z. B. F3): Entscheidungsgründe, Zustände, relevante Bewertungen, Ereignisquellen, Profiler- und Testdaten. Die Anzeige selbst darf keine Entscheidungen oder den Weltzustand verändern.

---

## 11. Generationen und Lebensgeschichten

Der Tod des Spielerförmlings beendet nicht automatisch das Spiel. Der Spieler übernimmt einen lebenden Nachkommen. Existiert kein lebender Nachkomme, endet das Spiel.

Das erfordert stabile Individuen-IDs, Familienbezüge und persistente Lebensereignisse. Mehrdeutige Fälle (mehrere mögliche Erben, minderjährige Nachkommen, Auswahl zwischen Generationen) sind noch zu entscheiden. Bis zur Genealogie-Implementierung keine zusätzlichen Erbregeln festlegen.

### Nachruf und Lebenschronik

Jeder verstorbene Förmling kann eine Zusammenfassung seines Lebens erhalten:

- Name, Lebenszeit und gegebenenfalls bekannte Todesursache.
- Eltern, Partnerschaften und Kinder.
- Bedeutende Beziehungen, Freundschaften und Konflikte.
- Erworbene Fähigkeiten und vermitteltes Wissen.
- Maßgebliche Bauprojekte und tatsächliche Beiträge.
- Wichtige Erlebnisse oder Begegnungen.
- Überlebende Nachkommen.

Beispielhafte Darstellung:

> Bork errichtete mit einem Freund seine erste Hütte, lernte das Fischen und beteiligte sich später am Bau des Gemeinschaftshauses. Er hatte drei Kinder. Während eines Winters half er zwei verletzten Bewohnern. Sein Sohn setzte seine Geschichte fort.

Dies ist ein frei erfundenes Darstellungsbeispiel, keine vom Spiel erzeugte Simulation.

### Das Vermächtnis

| Art | Was bleibt nach dem Tod? |
|---|---|
| Materiell | Gebäude, hergestellte Gegenstände und Bauprojekte |
| Sozial | Erinnerungen anderer, bestehende Bindungen und Auswirkungen früheren Handelns |
| Biologisch | Familienlinie und Nachkommen |
| Kulturell | Vermitteltes Wissen, Fähigkeiten der Lernenden, gemeinsame Traditionen |

Wissen und Skills werden nicht automatisch durch Abstammung kopiert. Sie müssen tatsächlich weitergegeben oder wiedererlernt werden. Dadurch ist die Ausbildung der nächsten Generation spielerisch bedeutsam. Gräber und Gedenkorte können später reale Lebenschroniken mit der Welt verknüpfen.

---

# Teil D – Langfristiger Horizont: Biome, Kultur und Monumente

## 12. Regionale Architektur

Verschiedene Regionen sollen nicht als starre historische Fraktionen mit separaten Technologiebaum-Listen umgesetzt werden. Unterschiede entstehen aus Klima, Gelände, Geologie, Vegetation und verfügbaren Ressourcen sowie dem erlernten Wissen der Förmlinge.

| Landschaft | Beispielhafte verfügbare Materialien | Mögliche Architektur (Designideen) |
|---|---|---|
| Gemäßigter Wald | Holz, Lehm, Rinde, Feldsteine | Windschutz, Langhäuser, Zäune, Dolmen und Steinkreise |
| Wüste / Flussoase | Lehm, Schilf, je nach Geologie Kalk- oder Sandstein | Lehmhäuser, flache Dächer, Wasserbau, massive Monumente |
| Tropischer Regenwald | Holz, Pflanzenfasern, örtliches Gestein | Erhöhte Hütten, geflochtene Wände, Plattformen, terrassierte Tempel |
| Vulkanisches Hochland | Vulkanisches Gestein, örtliche Pflanzen und Holz | Hangterrassen, Stützmauern, Bergheiligtümer |
| Flussaue / Grasland | Erde, Ton, Schilf, örtliches Holz | Erdhügel, erhöhte Plattformen, Versammlungsplätze |
| Kaltes Küstenland | Steinplatten, Torf, Gras, örtliches Holz | Niedrige geschützte Häuser, steinerne Kammern und Grabanlagen |

Das sind keine exklusiven Materiallisten. Geologie und Klima separat behandeln: Gesteinsarten sind nicht allein durch das Biom bestimmt. Import und Wissensaustausch können andere Bauformen ermöglichen.

**Gemeinsame Funktion, andere Konstruktion:** Eine Unterkunft kann aus Holz, Lehm, Stein oder geeigneten Kombinationen entstehen. Die Funktionslogik (Wetter-, Ruhe- und Schutzwirkung) wird wiederverwendet; Material, Stabilität, Bauaufwand, Haltbarkeit und Darstellung ändern sich.

### Materialeigenschaften als gemeinsame Daten

Zum Beispiel Gewicht, verfügbare Menge, Bearbeitbarkeit, geeignete Verbindungsarten, Festigkeit, Brennbarkeit, Feuchte- und Witterungsanfälligkeit. Diese Eigenschaften schrittweise einführen, wenn die Spielmechanik sie wirklich nutzt. Keine aufwendige Stoffsimulation nur für hypothetische spätere Bauformen.

**Test für Emergenz:** Erst den gemäßigten Wald spielbar machen. Danach dieselben Regeln in einer anders ausgestatteten Test-Flussaue verwenden. Entwickeln sich unterschiedliche, funktional sinnvolle Unterkünfte oder Bauprojekte, ohne dass zwei vollständige Gebäude-/Kultur-KIs angelegt werden?

---

## 13. Monumente als langfristige Gemeinschaftsleistung

Monumente sind ein Ergebnis der Entwicklung von Wissen, Handwerk, Überschüssen und sozialer Organisation. Sie sollen keine Voraussetzung für das frühe Überleben sein und nicht zwangsläufig einen Produktionsbonus vergeben.

Mögliche Formen: Steinkreise, Dolmen, Gedenksteine, Steintore, Grabhügel, Erdhügel, terrassierte Plattformen, Stufenpyramiden, monumentale Holzstrukturen, Steinalleen und befestigte Anlagen.

Die Spieler können langfristig gemeinsame kulturelle Ziele verfolgen. Es ist möglich, dass ein begonnener Bau erst durch eine spätere Generation abgeschlossen wird. Der Spieler kann persönlich mitgewirkt haben, ohne jede Tätigkeit selbst auszuführen.

### Gemeinsame Bauoperationen für Monumente

- Erde aufschütten und verdichten.
- Steine setzen, stapeln, bearbeiten und verbinden.
- Holztragwerke und Plattformen errichten.
- Terrassen und Stufen anlegen.
- Öffnungen oder Kammern bauen.
- Oberflächen und Gedenkzeichen gestalten.

Keine maßstabsgetreue Rekonstruktion riesiger historischer Pyramiden mit 50.000 bis 100.000 aktiv simulierten Arbeitskräften. Maßstab, auszuführende Arbeit und Bauzeiten spielgerecht wählen. Große Errungenschaften sollen auch aus überschaubaren Gemeinschaften und über längere Zeiträume entstehen können.

Ob und wie freie monumentale Konstruktionen angeboten werden, ist bewusst offen. Erst wenn modularer Kleinbau, freiwillige Kooperation und Langzeitprojekte funktionieren, diese Mechanik weiter planen.

---

## 14. Archäologische Inspiration (keine verbindliche historische Simulation)

Megalithische und pyramidenartige Monumente stammen aus unterschiedlichen Epochen und Kulturkreisen. Nicht alle folgenden Vorbilder gehören zur Jungsteinzeit. Die Gemeinsamkeit ist die monumentale Gestaltung mit lokal nutzbaren Materialien und kooperativ organisierter Bauarbeit; es wird keine gemeinsame Herkunft behauptet.

| Vorbild | Belegte Konstruktion / Relevanz |
|---|---|
| Skara Brae, Orkney | Steinerne Häuser, Feuerstellen, Möbel und mögliche Werkstatt; Alltag als Inspirationsquelle |
| Durrington Walls bei Stonehenge | Hinweise auf gemeinschaftliche saisonale Festmahle; Verknüpfung von Ernährung und sozialer Organisation |
| Stonehenge | Sorgfältig geformte Steinbauteile und Verbindungen; Inspiration für material- und skillabhängigen Bau |
| Hazleton North, England | Rekonstruierter Stammbaum einer Familie über fünf Generationen; Inspiration für Genealogie und Gedenkorte |
| Dänische Steinzeit-Fischwehre | Geflochtene stationäre Holzkonstruktionen für den Fischfang; Kooperation und Materialverarbeitung |
| Gizeh, Ägypten | Grabpyramiden aus Kalkstein, auch Granitbauteile |
| Teotihuacán, Mexiko | Stufenpyramiden; die Mondpyramide wurde wiederholt erweitert und aus Stein, Lehmziegeln und Erdmaterial erbaut |
| Gunung Padang, Indonesien | Terrassierte megalithische Konstruktionen aus Andesit; inspirationstauglich ohne spekulative Altersbehauptungen |
| Qin-/Han-Kaisergräber, China | Monumentale Grabhügel aus verdichteter Erde |
| Cahokia, Illinois, USA | Terrassierte Erdbauten und Plattformen |
| Poverty Point, Louisiana, USA | Monumentale Erdbauanlagen einer Jäger-, Fischer- und Sammlergesellschaft |
| Caral, Peru | Monumentale Stein- und Erdplattformen in einer trockenen Flusstalregion |
| Meroë, Sudan | Königsgräber mit Pyramidenform; kulturelle Wechselwirkungen mit Ägypten |

**Quellen und weiterführende Literatur** (im vorausgehenden Designgespräch recherchiert):

- Historic Environment Scotland: [Skara Brae – History and Stories](https://www.historicenvironment.scot/visit/all/skara-brae/history-and-stories/).
- Craig et al. (2015): [Feeding Stonehenge: cuisine and consumption at the Late Neolithic site of Durrington Walls](https://doi.org/10.15184/aqy.2015.110). Antiquity.
- Madgwick et al. (2019): [Multi-isotope analysis reveals that feasts in the Stonehenge environs and across Wessex drew people and animals from throughout Britain](https://doi.org/10.1126/sciadv.aau6078). Science Advances.
- English Heritage: [Building Stonehenge](https://www.english-heritage.org.uk/visit/places/stonehenge/history-and-stories/building-stonehenge/).
- Fowler et al. (2022): [A high-resolution picture of kinship practices in an Early Neolithic tomb](https://doi.org/10.1038/s41586-021-04241-4). Nature.
- Koivisto et al. (2025): [Fishing with Stationary Wooden Structures in Stone Age Denmark](https://www.cambridge.org/core/journals/proceedings-of-the-prehistoric-society/article/fishing-with-stationary-wooden-structures-in-stone-age-denmark-new-evidence-from-syltholm-fjord-southern-lolland/5A369D414D231A844450162B300CD53D). Proceedings of the Prehistoric Society.
- Ägyptisches Ministerium für Tourismus und Altertümer: [The Great Pyramid](https://egymonuments.gov.eg/monuments/the-great-pyramid/).
- UNESCO: [Teotihuacán](https://whc.unesco.org/en/list/414/); Arizona State University: [Pyramid of the Moon Project](https://shesc.asu.edu/content/pyramid-moon-project-1988-2004).
- Archaeology Magazine (2024): [Java’s Megalithic Mountain](https://archaeology.org/issues/july-august-2024/features/javas-megalithic-mountain/). Die außergewöhnlichen Altersbehauptungen einer Gunung-Padang-Studie von 2023 sind keine belastbare Grundlage; siehe [Rückzug der Studie 2024](https://doi.org/10.1002/arp.1932).
- Magli (2019): [The Sacred Landscape of the “Pyramids” of the Han Emperors](https://doi.org/10.3390/su11030789).
- UNESCO: [Cahokia](https://whc.unesco.org/en/list/198/), [Poverty Point](https://whc.unesco.org/en/list/1435/), [Caral-Supe](https://whc.unesco.org/en/list/1269/), [Meroë](https://whc.unesco.org/en/list/1336/).

Die Spiellogik ist ein eigenständiger Entwurf, keine aus diesen Quellen abgeleitete historische Gewissheit über einzelne Alltagshandlungen oder soziale Regeln.

---

# Teil E – Entwicklungsfahrplan und technische Leitplanken

## 15. Umsetzung in kleinen spielbaren Schritten

Jeder Meilenstein muss einen eigenen überprüfbaren Nutzen besitzen. Große Systeme nicht im Vorgriff auf ein hypothetisches Endgame vollständig implementieren.

| Meilenstein | Umfang | Erfolgskriterium |
|---|---|---|
| M0 – Bestandsaufnahme | Aktuellen Stand prüfen; Referenztests sichern; Spieler- und NPC-Handlungen, Bauen, Bedürfnisse und Ereignisse inventarisieren | Bestehende Mechaniken und Lücken sind dokumentiert, passender kleiner Teststand steht bereit |
| M1 – Das erste Lagerfeuer | Einen Förmling spielen, sammeln, essen/trinken, Feuer bauen/versorgen, Nahrung zubereiten, einfache gemeinsame Mahlzeit | Eine sinnvolle, kleine Alltagsschleife ist erlebbar |
| M2 – Das erste Zuhause | Windschutz, Hütte, Lager, Räuchern/Trocknen; einfache Baukomponenten | Bauen und Erweiterung verbessern nachvollziehbar das tägliche Leben |
| M3 – Die erste Kooperation | Beziehungen wirken auf freiwillige Hilfe, einfacher gemeinsamer Bauarbeitsschritt, erstes Lernen | Spieler kann mit einem anderen etwas verwirklichen, das er allein nicht bewältigt hätte |
| M4 – Die lebendige Gemeinschaft | Mehr Tätigkeiten, gemeinsame Versorgung, Beziehungen, aufbauende Ereignisse | Wiederholte Erfahrungen verändern das Verhalten; Geschichten werden erkennbar |
| M5 – Generationen | Familienbezüge, Geburt, Tod, Erbwechsel und Lebenschroniken | Eine Abstammungslinie ist tatsächlich spielbar, einschließlich Game Over ohne Nachkommen |
| M6 – Regionale Entwicklung | Materialvarianten, Baukomponenten, erstes zweites Biom | Gleiche Grundregeln ermöglichen unterschiedliche regionale Architektur |
| M7 – Monumente | Bauphasen, koordinierte größere Vorhaben, Gedenken, längerfristige Kulturentwicklung | Eine überschaubare Gemeinschaft kann ein bedeutendes Werk errichten, ggf. über Generationen |

M1–M3 bilden den ersten erweiterten Vertical Slice. M4–M7 sind ein Horizont und keine Zusage, sie ohne weitere Design- und Leistungstests umzusetzen.

### Unmittelbarer Auftrag an den Worker

1. Aktuellen Code untersuchen und vorhandene Systeme den Anforderungen aus M0/M1 zuordnen.
2. Den kleinstmöglichen reproduzierbaren Teststand für einen Spielerförmling, einen autonomen Gegenüber, erreichbare Nahrung und eine Feuerstelle bestimmen.
3. Vorhandene Mechaniken und fehlende Bausteine benennen; anschließend einen konkreten, kleinen Umsetzungsplan mit Abnahmetests für die erste Alltagsschleife vorschlagen.
4. Bei einem Implementierungsauftrag zuerst M1 abarbeiten; ausschließlich dafür notwendige Schnittstellen und Daten ergänzen.
5. Keine Arbeit an Monumenten, umfangreichen Biomen, einem vollständigen Skillsystem oder komplexen Familienmechaniken beginnen, bevor der frühe Loop getestet und die nächste Stufe freigegeben ist.

### Technische Leitplanken

- Simulationslogik und Darstellung sauber trennen; zentralen Welttakt und vorhandene deterministische Tests beibehalten, soweit im aktuellen Projekt so vorgesehen.
- Entscheidungen berücksichtigen wahrnehmbare Informationen und Gedächtnis, nicht allwissende Weltabfragen.
- Unterschiedliche Aktualisierungsintervalle nutzen, wenn dadurch Verhalten und Reproduzierbarkeit nicht beschädigt werden. Beziehungen und Chroniken vor allem ereignisbezogen aktualisieren.
- Kontakte und Beziehungen vorzugsweise nur für tatsächliche Begegnungen bzw. relevante Personen speichern; keine vollständige all-pairs-Neuberechnung pro Tick.
- Baufortschritt über konkrete aktive Arbeit, Ressourcenbilanz und Zustandsübergänge führen.
- Save/Load, stabile IDs und einmalige Ereignisverarbeitung bei neuen persistenten Zuständen berücksichtigen.
- Bestehenden Runner und bekannte Seeds für Regression, reproduzierbare Tests und Vergleichsläufe nutzen.
- Performance messen, bevor Architektur aus hypothetischen Engpässen heraus komplex gemacht wird. Keine Garantie bestimmter FPS oder maximaler Bevölkerungszahl ohne Messung.
- LLMs, aufwendige Materialmechanik und visuelle Effekte sind nicht erforderlich, um den ersten Gameplay-Loop zu validieren.

## 16. Offene Designfragen für spätere Entscheidungen

| Frage | Zeitpunkt |
|---|---|
| Genaue Eingabeform und Autonomie des Spielerförmlings bei Leerlauf | M0/M1 |
| Besitz, Teilen und Zugriff auf Ressourcen; reicht zunächst persönliche und gemeinsame Ablage? | M1/M2 |
| Wie werden Hilfe, Ablehnung und soziale Absichten verständlich angezeigt? | M1/M3 |
| Wie unterscheiden sich Persönlichkeit und Beziehungen quantitativ, ohne leicht ausnutzbar zu werden? | M3/M4 |
| Wer wählt den Erben, wenn mehrere Nachkommen leben? Was ist mit Kindern? | M5 |
| Zeitmaßstab, Alterung und Dauer einer Generation in Echtzeit | Vor M5, anhand kurzer Spieltests |
| Wie viel Freiheit erhalten Spieler im modularen Bauen? | Nach M2/M3 |
| Wie entstehen Gruppen, Traditionen, Ansehen und gemeinschaftliche Bauziele? | M4–M7 |
| Welche maximale Siedlungsgröße bleibt persönlich und technisch performant? | Nach Profiling und Tests |
| Freies Bauen oder vordefinierte Monumenttypen und -komponenten? | M7 |

## 17. Maßstab für den Erfolg

Der erste Meilenstein ist nicht erfolgreich, weil viele Systeme vorhanden sind. Er ist erfolgreich, wenn eine kleine Alltagssituation bereits eine erzählenswerte Erfahrung liefert: Der Spieler findet Nahrung, baut ein Feuer, trifft jemanden, teilt eine Mahlzeit und erlebt eine nachvollziehbare Reaktion.

Der erste gemeinschaftliche Meilenstein ist erreicht, wenn diese Beziehung tatsächlich einen Unterschied macht und dadurch ein gemeinsames Bauwerk zustande kommen kann.

Wenn das funktioniert, können wir das Prinzip bis zu komplexen Siedlungen und Monumenten skalieren. Wenn es noch keinen Spaß macht, müssen wir den frühen Alltag und die Beziehungen verbessern – nicht die Zahl der Gebäude erhöhen.
