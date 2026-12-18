namespace Kringelheim.Sim.Lebewesen;

/// <summary>Art eines gemerkten Ortes (Ortsgedächtnis, Phase 3, ADR 0019).</summary>
public enum PlaceKind { Water, Food, Hunt, Danger }

/// <summary>
/// Ein gemerkter Ort: wo (<see cref="Field"/>), wann zuletzt gesehen (<see cref="Seen"/>, Tick) und was es dort gab
/// (<see cref="Yield"/>; Wasser 1, Futter in Vorliebe × Dichte, Jagd in Fängen bzw. halben für Beute in Sicht, Gefahr 1).
/// <see cref="Peak"/> ist der beste Ertrag, den das Tier dort gesehen hat: Ein leer vorgefundener Futterort wird mit der Zeit
/// wieder so attraktiv (Nachwachsen).
/// </summary>
public readonly record struct Place(PlaceKind Kind, int Field, long Seen, float Yield, float Peak);

/// <summary>
/// So viele Orte je Art des Ortes merkt sich ein Lebewesen. Erlaubt sind 0 bis <see cref="MaxPerKind"/> je Art des Ortes
/// (geprüft beim Laden der Artdaten). Die Wahrnehmung hat keine eigene Obergrenze: Ihre Puffer wachsen mit dem Gedächtnis.
/// </summary>
public sealed record MemoryCapacity(int Water = 4, int Food = 4, int Hunt = 0, int Danger = 2)
{
    /// <summary>
    /// Obergrenze je Art des Ortes in den Artdaten. Kein technisches Limit: Jede Entscheidung läuft mehrmals über alle
    /// gemerkten Orte, mehr Plätze kosten also Zeit je Tier (heute höchstens 8, Förmlinge).
    /// </summary>
    public const int MaxPerKind = 32;

    /// <summary>Wirft mit klarer Meldung, wenn ein Wert außerhalb 0 bis <see cref="MaxPerKind"/> liegt.</summary>
    public void Validate(string species)
    {
        foreach (var (name, value) in new[] { ("water", Water), ("food", Food), ("hunt", Hunt), ("danger", Danger) })
            if (value < 0 || value > MaxPerKind)
                throw new InvalidDataException(
                    $"{species}: memory.{name} = {value} liegt außerhalb von 0 bis {MaxPerKind} (so viele Orte je Art des Ortes)");
    }

    public int Of(PlaceKind kind) => kind switch
    {
        PlaceKind.Water => Water, PlaceKind.Food => Food, PlaceKind.Hunt => Hunt, _ => Danger,
    };

    /// <summary>
    /// Eigene Plätze eines Lebewesens: Artwert × Streuung (±<paramref name="spread"/>), zufällig gerundet, damit auch kleine
    /// Zahlen streuen (4 ± 10 % ergibt meist 4, manchmal 3 oder 5). Vererbung kommt in Phase 7.
    /// </summary>
    public MemoryCapacity Draw(Core.SimRandom rng, float spread)
    {
        int V(int n)
        {
            if (n <= 0) return 0;
            float x = n * (1f + spread * (2f * (float)rng.NextDouble() - 1f));
            int whole = (int)x;
            return Math.Max(1, whole + (rng.NextDouble() < x - whole ? 1 : 0));
        }
        return new(V(Water), V(Food), V(Hunt), V(Danger));
    }
}

/// <summary>
/// Kurzzeitgedächtnis: Momentaufnahme des zuletzt wahrgenommenen Tiers (Beute oder Räuber): wo es war, woher es kam und
/// wann. Ist es aus der Wahrnehmung verschwunden, rechnet das Tier für <see cref="CreatureSystem.ShortMemoryHours"/> mit
/// seiner letzten Position und Richtung. Kein Verweis auf das Tier selbst: Was ihm danach geschieht, erfährt der
/// Beobachter nicht (Grundregel 1, ADR 0020). <c>default</c> heißt: nichts gemerkt.
/// </summary>
public readonly record struct Sighting(int Field, int From, long Tick)
{
    /// <summary>Etwas gemerkt (nicht <c>default</c>).</summary>
    public bool Valid { get; init; } = true;
    /// <summary>Nur gerochen (Phase 4): vermutete Quelle, nicht gesehen. Dorthin geht ein Jäger, statt zu rennen.</summary>
    public bool Smelled { get; init; }
}
