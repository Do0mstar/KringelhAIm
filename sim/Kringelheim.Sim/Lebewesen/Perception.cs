namespace Kringelheim.Sim.Lebewesen;

/// <summary>Was ein Lebewesen beim Entscheiden in seiner Umgebung wahrnimmt.</summary>
public record struct Perception
{
    public int FoodField;        // bestes Feld mit Pflanzennahrung, -1 keins
    public float FoodScore;      // Vorliebe × Dichte, abgeschwächt mit dem Abstand
    public int WaterField;       // nächstes Feld, auf/neben dem Süßwasser ist, -1 keins
    public int WaterDistance;
    public Creature? Threat;     // nächster Fressfeind
    public int ThreatDistance;
    public Creature? Prey;       // nächste Beute
    public int PreyDistance;
    public Creature? Mate;       // nächster passender Partner
    public int MateDistance;
    public int Crowding;         // Artgenossen in Sichtweite
    public float FoodSupply;     // Nahrung in Sichtweite in Hunger-Einheiten (Pflanzen + Beutetiere)
    public float Temperature;    // auf dem eigenen Feld
    public float Wakefulness;    // 0..1 nach Aktivitätszeit
}
