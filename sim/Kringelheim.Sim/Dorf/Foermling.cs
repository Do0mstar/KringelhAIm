using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Dorf;

/// <summary>Die Form eines Förmlings; rein optisch, ohne Boni.</summary>
public enum FormShape { Circle, Triangle, Square }

/// <summary>
/// Ein Förmling (ADR 0006): ein Lebewesen mit Namen, Form und Merkmalen, das zusätzlich Stapel trägt
/// und für das Dorf arbeitet. Die Spielfigur ist ein Förmling mit <see cref="IsPlayer"/>.
/// Merkmale laufen von 0 bis 1 und gewichten die Nutzenbewertung.
/// </summary>
public sealed class Foermling : Creature
{
    public Foermling(int id, CreatureSpecies species, int field, bool female, float ageDays, string name, FormShape shape)
        : base(id, species, field, female, ageDays)
    {
        Name = name;
        Shape = shape;
    }

    /// <summary>
    /// Körpergröße in Metern (Adrian, 23.12.2026: kleiner, damit sie mit schiefen Bauten und Lücken zurechtkommen; vorher
    /// 1,26). Einzige Stellgröße: Liegefläche eines Betts und Darstellung richten sich danach.
    /// </summary>
    public static float BodyHeight { get; set; } = 0.8f;
    /// <summary>Gewicht (kg), mit dem er eine Brücke belastet.</summary>
    public static float BodyWeight { get; set; } = 25f;

    public string Name { get; }
    public FormShape Shape { get; }
    public bool IsPlayer { get; internal set; }

    // Merkmale
    /// <summary>Mut: flieht später vor Raubtieren.</summary>
    public float Courage { get; internal set; }
    /// <summary>Fleiß: sammelt und trägt lieber, statt umherzuziehen.</summary>
    public float Diligence { get; internal set; }
    /// <summary>Geselligkeit: zieht beim Umherziehen zu anderen Förmlingen.</summary>
    public float Sociability { get; internal set; }

    /// <summary>Drei bis vier Vorlieben, geliebt oder gehasst; sie färben, was er mit anderen erlebt (ADR 0029).</summary>
    public IReadOnlyList<Liking> Likings { get; internal set; } = Array.Empty<Liking>();
    /// <summary>Seine Beziehungen, je Nummer des anderen. Bleiben, auch wenn der andere stirbt.</summary>
    public IReadOnlyDictionary<int, Bond> Bonds => BondsById;
    internal readonly Dictionary<int, Bond> BondsById = new();
    /// <summary>Was er über die Gefühle anderer vermutet, aus dem, was er gesehen hat: von wem, zu wem. Kann falsch sein.</summary>
    public IReadOnlyDictionary<(int From, int To), Bond> Guesses => GuessesByPair;
    internal readonly Dictionary<(int From, int To), Bond> GuessesByPair = new();
    /// <summary>Wann er zuletzt aus Vorräten gegessen hat (Tick) und was (Vorliebe <c>fisch</c>, <c>beeren</c> oder null).</summary>
    internal long MealTick = long.MinValue / 2;
    internal string? MealFood;

    /// <summary>Was der Förmling gerade trägt, oder null.</summary>
    public Good? Carried { get; internal set; }
    public float CarriedAmount { get; internal set; }

    /// <summary>Nur Spielfigur: Feld, zu dem der Spieler sie geschickt hat, sonst -1.</summary>
    public int MoveOrder { get; internal set; } = -1;

    /// <summary>Feld der Arbeit (Acker oder Bauteil), an der der Förmling gerade ist, sonst -1.</summary>
    public int WorkPlot { get; internal set; } = -1;
    /// <summary>Fortschritt der laufenden Arbeit in Tagen.</summary>
    public float WorkProgress { get; internal set; }
    /// <summary>Bauplan (Id), an dem der Förmling baut, sonst -1 (dann ist es ein Acker).</summary>
    public int WorkPlan { get; internal set; } = -1;
    /// <summary>Wo der Förmling gerade Material holt (Stapel oder Fundort), sonst -1.</summary>
    public int WorkSource { get; internal set; } = -1;

    /// <summary>Sammelziel (Id), für das der Förmling gerade sammelt, sonst -1.</summary>
    public int WorkGoal { get; internal set; } = -1;

    /// <summary>Boot, an dem der Förmling gerade baut (Id), sonst -1.</summary>
    public int WorkBoat { get; internal set; } = -1;

    /// <summary>Das Boot, in dem der Förmling sitzt, sonst null (ADR 0015).</summary>
    public Boat? Boat { get; internal set; }
    /// <summary>Liegeplatz des Boots, mit dem der Förmling fischen will, sonst -1.</summary>
    public int FishDock { get; internal set; } = -1;

    /// <summary>Gedächtnis: Feld der zuletzt brennend gesehenen Feuerstelle, sonst -1 (M1 Schritt 6). Darf veraltet sein.</summary>
    public int KnownFire { get; internal set; } = -1;

    /// <summary>Gedächtnis: Trinkstellen, die der Förmling selbst trocken gesehen hat, mit dem Tick. Davon lässt er sich nichts erzählen.</summary>
    internal Dictionary<int, long> DryWater { get; } = new();
    /// <summary>Tick, zu dem er zuletzt am Lager nach Wasser gefragt hat, sonst -1.</summary>
    internal long AskedAtHome { get; set; } = -1;
    /// <summary>Freude 0..1: wächst am brennenden Feuer und beim Benutzen von Plätzen (ADR 0026), klingt über Tage ab. Wer Freude hat, packt lieber an, arbeitet schneller und ermüdet langsamer.</summary>
    public float Joy { get; internal set; }
    /// <summary>Geht er ans Feuer, weil ihm kalt ist (sonst: weil Abend ist)?</summary>
    public bool WarmBecauseCold { get; internal set; }

    /// <summary>Sitzplatz am Feuer (<see cref="FireSeats"/>), sonst -1; <see cref="SeatFire"/> ist die Nummer des Feuers (<see cref="Bauen.Fire.SpotId"/>).</summary>
    public int Seat { get; internal set; } = -1;
    public int SeatFire { get; internal set; }
    /// <summary>Wohin er gerade schaut.</summary>
    public Gaze Gaze { get; internal set; }
    internal long GazeUntil;
    /// <summary>Was seine Bildblase zeigt, sonst null.</summary>
    public Picture? Picture { get; internal set; }
    internal long PictureUntil;
    /// <summary>Das Gespräch, das er gerade führt, sonst null (Plan Beziehungen, Schritt 3).</summary>
    public Talk? Talk { get; internal set; }
    /// <summary>Wer sich dazugesetzt hat, während er träumte, sonst -1.</summary>
    internal int MissedArrival = -1;

    /// <summary>Gedächtnis: Plätze, die er gesehen hat (ADR 0026), wie er sie zuletzt sah. Darf veraltet sein.</summary>
    public IReadOnlyList<KnownSpot> KnownSpots => Spots;
    internal readonly List<KnownSpot> Spots = new();
    /// <summary>Platz (Id), den er gerade benutzen will oder benutzt: Bett, Feuerstelle oder Trockengestell, sonst -1.</summary>
    public int UseSpot { get; internal set; } = -1;
    /// <summary>Liegt oder steht er gerade an <see cref="UseSpot"/>?</summary>
    public bool AtSpot { get; internal set; }
    /// <summary>Auf welcher Seite eines Doppelbetts er liegt (0 oder 1).</summary>
    public int BedSide { get; internal set; }
    /// <summary>Gedächtnis: sein eigenes Bett (Platz-Id), sonst -1 (ADR 0028). Darf veraltet sein.</summary>
    public int OwnBed { get; internal set; } = -1;
    /// <summary>Wann er zuletzt gut geschlafen aufgestanden ist (Tick).</summary>
    internal long GoodSleepTick = long.MinValue / 2;
    /// <summary>Gute Nächte im eigenen Bett; je Nacht ein Schmuckstück.</summary>
    public int GoodNights { get; internal set; }
    /// <summary>Zuletzt neu entdeckter Platz und bis wann er darüber staunt (Tick), für die Gedankenblase.</summary>
    public Bauen.SpotKind? NoticedSpot { get; internal set; }
    public long NoticedUntil { get; internal set; } = -1;

    /// <summary>Was ihm zuletzt Spaß (oder Verdruss) gemacht hat und bis wann man es ihm ansieht (Tick).</summary>
    public FunKind LastFun { get; internal set; }
    public long FunUntil { get; internal set; } = -1;

    /// <summary>Töpfern: Können 0..1; wächst mit jeder Schale, die er formt.</summary>
    public float PotterySkill { get; internal set; }
    /// <summary>So viele Gefäße hat er geformt.</summary>
    public int PotsMade { get; internal set; }
    /// <summary>Töpfern: der Schritt, den er gerade tut, und wohin er dafür geht (Gefäße holen, Wasser).</summary>
    public Lebewesen.PotteryStep PotteryStep { get; internal set; }
    internal int PotteryField = -1, PotteryWater = -1;
    internal float PotteryProgress;
    /// <summary>Bis wann er nach dem Steckenbleiben im Lehm verdreckt ist (Tick).</summary>
    public long MuddyUntil { get; internal set; } = -1;

    /// <summary>Das Tier, das er gerade zum Gehege führt, sonst null.</summary>
    public Creature? Leading { get; internal set; }
    /// <summary>Gedächtnis: wo er zuletzt ein Tier sah, das sich halten lässt, sonst -1. Darf veraltet sein.</summary>
    internal int LivestockField = -1;
    internal long LivestockTick;
    /// <summary>Feld, an dem er gerade nach Tieren sucht, sonst -1.</summary>
    internal int SearchField = -1;

    // Wegsuche: geplanter Weg (ohne das aktuelle Feld) und sein Ziel
    internal readonly List<int> Path = new();
    internal int PathGoal = -1;
    internal int PathIndex;
}

/// <summary>Was einem Förmling Spaß macht (ADR 0026).</summary>
public enum FunKind { None, Found, Fire, Bed, BadBed, Rack, Taste, Caught, Penned, Tended, Angled, OwnBed, Cozy, LostBed, Potted, Stuck }

/// <summary>Womit ein Förmling sein Bett persönlich macht (ADR 0028).</summary>
public enum Decor { Pillow, Flowers, Pennant, Pebbles }

/// <summary>Ein gemerkter Platz (ADR 0026): so, wie der Förmling ihn zuletzt gesehen hat.</summary>
public sealed class KnownSpot
{
    public required int SpotId { get; init; }
    public required Bauen.SpotKind Kind { get; init; }
    public int Field { get; internal set; }
    /// <summary>Überdacht zu diesem Anteil.</summary>
    public float Cover { get; internal set; }
    /// <summary>Taugte er so, wie er war (kein Laub am Feuer …)?</summary>
    public bool Usable { get; internal set; }
    /// <summary>Feuerstelle: Stöcke im Ring.</summary>
    public int Sticks { get; internal set; }
    /// <summary>Feuerstelle: Brennstoff im Feuer.</summary>
    public float Fuel { get; internal set; }
    /// <summary>Gehege: so viele Tiere waren darin.</summary>
    public int Animals { get; internal set; }
    internal float Trough;
    internal long SeenTick;
    /// <summary>Gehege: Vorrat im Trog (Tage), wie er ihn jetzt vermutet: zuletzt gesehen, minus die Zeit seither.</summary>
    public float TroughAt(Core.World w) => MathF.Max(0f, Trough - (w.Tick - SeenTick) / (float)w.Calendar.TicksPerDay);

    /// <summary>Trockengestell: freie Plätze für Fisch; Gehege: freie Fläche (m²); Angelsteg: Fisch in Reichweite der Angel.</summary>
    public float Free { get; internal set; }
    /// <summary>Wie gern er dort ist (-1..1), gelernt aus dem, was er dort erlebt hat; 0, solange er es nicht ausprobiert hat.</summary>
    public float Fun { get; internal set; }
    /// <summary>Bett: lag ein anderer darin?</summary>
    public bool Taken { get; internal set; }
    /// <summary>Bett: gehört es einem anderen? Er weiß es, wenn er dort Schmuck oder den Besitzer gesehen hat.</summary>
    public bool Foreign { get; internal set; }
    /// <summary>Bett: so viele Schmuckstücke lagen daran.</summary>
    public int Decor { get; internal set; }
}
