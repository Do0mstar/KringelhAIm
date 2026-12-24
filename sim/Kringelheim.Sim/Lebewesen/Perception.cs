namespace Kringelheim.Sim.Lebewesen;

/// <summary>Was ein Lebewesen beim Entscheiden in seiner Umgebung wahrnimmt.</summary>
public record struct Perception
{
    public int FoodField;        // bestes Feld mit Pflanzennahrung, -1 keins
    public int CarcassField;     // nächster Kadaver (nur Fleischfresser), -1 keiner
    public float FoodScore;      // Vorliebe × Dichte, abgeschwächt mit dem Abstand
    public float FoodYield;      // Vorliebe × Dichte auf FoodField (ohne Abstand)
    public int? PreyMemoryField;  // Beute eben aus der Wahrnehmung verschwunden: wohin sie vermutlich lief
    public int? ThreatMemoryField; // Räuber eben aus der Wahrnehmung verschwunden: wo er zuletzt war
    public int ThreatMemoryDistance;
    // Riechen (Phase 4, ADR 0021): nur auf dem eigenen Feld und den Nachbarn, über der eigenen Riechschwelle.
    // Feld = vermutete Quelle (Richtung des Gefälles oder gegen den Wind, Abstand aus der Stärke), -1 = nichts gerochen.
    public int PreyScentField;
    public float PreyScent;
    public int ThreatScentField;
    public float ThreatScent;
    public int CarrionScentField;
    public float CarrionScent;
    public int ForeignMarkField; // fremde Reviermarke der eigenen Art an der Nase (ADR 0022)
    public float ForeignMark;
    public bool[]? SeenPlaces;   // [k]: der gemerkte Ort Places[k] liegt jetzt in Sicht (bisher nur Trinkstellen); Puffer des
                                 // CreatureSystem, so lang wie das Gedächtnis, gilt bis zur nächsten Wahrnehmung
    public int WaterField;       // nächstes Feld, auf/neben dem Süßwasser ist, -1 keins
    public int WaterDistance;
    public Creature? Threat;     // nächster Fressfeind
    public int ThreatDistance;
    public bool ThreatApproaching; // gesehener Räuber ist nah oder kommt näher (ADR 0024, Punkt 3); erst ab der
                                   // zweiten Sicht verglichen, erste Sicht gilt als näher kommend
    public Creature? Prey;       // nächste Beute
    public int PreyDistance;
    public Creature? Mate;       // nächster passender Partner
    public int MateDistance;
    public int Crowding;         // Artgenossen in Sichtweite
    public float FoodSupply;     // Nahrung in Sichtweite in Hunger-Einheiten (Pflanzen + Beutetiere)
    public float Temperature;    // auf dem eigenen Feld
    public float Wakefulness;    // 0..1 nach Aktivitätszeit

    // nur Förmlinge
    public bool IsVillager;
    public int StorageField;     // nächstes Lager, -1 keins
    public float StorageFoodPerHead; // Essbares im Lager je Förmling (Einheiten)
    public int StackFoodField;   // nächster Stapel mit Essbarem, -1 keiner
    public int LooseStackField;  // nächster Stapel außerhalb eines Lagers, -1 keiner
    public bool CarriesFood;
    public int WorkField;        // Bauplan, an dem es etwas zu tun gibt, -1 keiner
    public int WorkUrgency;      // seine Dringlichkeit
    public int WorkPlan;         // Bauplan-Id, -1 = Acker
    public int WorkBoat;         // Boot-Id, an dem gebaut wird, -1 keins
    public int WorkGoal;         // Sammelziel-Id, für das gesammelt wird, -1 keins
    public int WorkForm;         // Bauraum-Id (Formen, M1 Schritt 3), an dem gebaut wird, -1 keiner
    public int BoatDock;         // Liegeplatz eines freien Boots, -1 keins (ADR 0015)
    public int BoatFishField;    // bestes Fischfeld, das man von dort mit dem Boot erreicht, -1 keins
    public float BoatFishScore;  // dessen Fisch, abgeschwächt mit dem Abstand
    public int FireField;        // nächstes gesehenes brennendes Feuer (Licht reicht weiter als die Sicht), -1 keins (M1 Schritt 6)
    public int FireDistance;
    public int BedSpot;          // bestes gemerktes freies Bett, das sich gerade lohnt, -1 keins (ADR 0026)
    public int KindleSpot;       // gemerkte Feuerstelle, die Feuer oder Holz braucht und für die Holz da ist, -1 keine
    public bool KindleFeeds;     // dort brennt es noch, aber nicht mehr lange
    /// <summary>Wie gern er an der Feuerstelle bzw. am Trockengestell ist (-1..1), aus Erfahrung.</summary>
    public float KindleFun, DryFun;
    public Creature? Livestock;  // nächstes gesehenes Tier, das sich fangen lässt
    public int CatchPen;         // gemerktes Gehege mit Platz, -1 keins
    public int TendSpot;         // gemerktes Gehege, dessen Tiere versorgt werden wollen, -1 keins
    public float TendNeed;       // 0..1: wie leer der Trog dort sein müsste
    public int AdornSpot;        // eigenes Bett, an dem noch ein Schmuckstück fehlt, -1 keins
    public int AngleSpot;        // gemerkter Angelsteg, an dem Fisch zu erwarten ist, -1 keiner
    public int AngleField;
    public float AngleFun;
    public int DrySpot;          // gemerktes Trockengestell mit Platz, für das roher Fisch da ist, -1 keins
    public PotteryStep PotteryStep; // Töpfern: was jetzt dran ist und geht, sonst None
    public int PotterySpot;      // dafür: Lehmplatz, Töpfertisch oder Feuerstelle, -1 keiner (Füllen)
    public int PotteryField;     // dafür: wo die Gefäße stehen, die er holt, -1 keins
    public int PotteryWater;     // Füllen: Süßwasser, das er kennt
    public int VesselWaterField; // nächstes Lager mit Wasser in Schalen, -1 keins
    public int VesselWaterDistance;
    public float Evening;        // 0..1: wie sehr es Abend ist (ab 17 Uhr, voll 18–22 Uhr, bis Mitternacht)
}
