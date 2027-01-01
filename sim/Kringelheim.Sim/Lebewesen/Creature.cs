namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Handlungen, zwischen denen ein Lebewesen nach Nutzen wählt (ADR 0007).
/// Sammeln, Tragen, Gehen (auf Befehl), Warten und Arbeiten (an Bauplänen) gibt es nur für Förmlinge.
/// </summary>
public enum ActionKind { Wander, Eat, Drink, Sleep, Flee, Hunt, Mate, Gather, Haul, Walk, Idle, Work, Fish, Alert, Warm, Kindle, Dry, Catch, Tend, Adorn, Potter }

/// <summary>Was ein Förmling beim Töpfern gerade tut.</summary>
public enum PotteryStep { None, Dig, Form, Fire, Fill }

public enum DeathCause { None, Hunger, Thirst, Age, Cold, Eaten }

/// <summary>
/// Ein Lebewesen (ADR 0006): Bedürfnisse, Position, aktuelle Handlung. Tiere nutzen es direkt,
/// Förmlinge erweitern es später um Bauen, Beziehungen und Ämter.
/// Bedürfnisse laufen von 0 (gestillt) bis 1 (dringend).
/// </summary>
public class Creature
{
    public Creature(int id, CreatureSpecies species, int field, bool female, float ageDays)
    {
        Id = id;
        Species = species;
        Field = PreviousField = field;
        Female = female;
        Age = ageDays;
        Senses = Senses.Of(species);
        Capacity = species.Memory ?? new MemoryCapacity();
    }

    public int Id { get; }
    public CreatureSpecies Species { get; }
    public bool Female { get; }

    /// <summary>Alter in Tagen.</summary>
    public float Age { get; internal set; }
    public bool IsAdult => Age >= Species.Maturity;

    // Bedürfnisse
    public float Hunger { get; internal set; }
    public float Thirst { get; internal set; }
    public float Tiredness { get; internal set; }
    /// <summary>Gesundheit 1..0; leidet unter Hunger, Durst und Kälte, bei 0 stirbt das Lebewesen.</summary>
    public float Health { get; internal set; } = 1f;
    /// <summary>Fettreserve 0..1; 1 deckt <see cref="CreatureSpecies.ReserveDays"/> Tage ohne Nahrung.</summary>
    public float Reserve { get; internal set; }

    // Position: Feld, von dem es kommt, und Fortschritt 0..1 dorthin (für weiche Darstellung)
    public int Field { get; internal set; }
    public int PreviousField { get; internal set; }
    public float MoveProgress { get; internal set; } = 1f;
    internal int StepCooldown;
    internal int LastStepTicks;

    /// <summary>Fortschritt des laufenden Schritts, fein zwischen zwei Ticks (alpha = Anteil bis zum nächsten Tick), für flüssige Darstellung.</summary>
    public float MoveProgressAt(double alpha) =>
        MoveProgress >= 1f || LastStepTicks <= 0 ? 1f : Math.Min(1f, MoveProgress + (float)alpha / LastStepTicks);

    /// <summary>Gehege, in dem das Tier lebt, sonst null (ADR 0026).</summary>
    public Bauen.Spot? Pen { get; internal set; }
    /// <summary>Förmling, der das Tier gerade führt, sonst null.</summary>
    public Dorf.Foermling? LedBy { get; internal set; }

    // Entscheidung
    public ActionKind Action { get; internal set; } = ActionKind.Wander;
    public int TargetField { get; internal set; } = -1;

    // Snapshot-Wahrnehmung (P1a, Option A): zu Tickbeginn parallel vorausbereitet, in Decide consumed.
    // Nur für Tiere; Förmlinge wahrnehmen weiterhin live im Entscheidungsmoment.
    /// <summary>Vorausberechnete Wahrnehmung; gilt nur, wenn <see cref="HasSnapshot"/> gesetzt ist.</summary>
    internal Perception Snapshot;
    /// <summary>Ob <see cref="Snapshot"/> für diesen Tick gültig ist (wird in <c>Decide</c> verbraucht).</summary>
    internal bool HasSnapshot;
    /// <summary>Puffer für <c>SeenPlaces</c>, je Lebewesen wiederverwendet (keine Allokation im ruhenden Zustand).</summary>
    internal bool[]? SeenBuffer;
    /// <summary>Trinkstelle, zu der es geht, wenn gerade keine in Sicht ist: die nächste gemerkte, -1 = keine bekannt.</summary>
    public int KnownWater { get; internal set; } = -1;
    /// <summary>
    /// Ortsgedächtnis (Phase 3, ADR 0019): gemerkte Orte aller Arten, je Art des Ortes der zuletzt gemerkte am Ende, höchstens
    /// <see cref="Capacity"/> je Art.
    /// </summary>
    internal readonly List<Place> Places = new();
    public IReadOnlyList<Place> Memory => Places;
    /// <summary>Eigene Zahl der Plätze je Art des Ortes (Artwert mit Streuung).</summary>
    public MemoryCapacity Capacity { get; internal set; } = new();
    /// <summary>Gemerkte Trinkstellen, die zuletzt gesehene am Ende.</summary>
    internal IReadOnlyList<int> WaterPlaces => Places.Where(p => p.Kind == PlaceKind.Water).Select(p => p.Field).ToList();
    /// <summary>Kurzzeitgedächtnis: zuletzt wahrgenommene Beute und zuletzt wahrgenommener Räuber.</summary>
    internal Sighting LastPrey, LastThreat;
    /// <summary>Jagt gerade einer eben aus der Wahrnehmung verschwundenen Beute nach (rennt); bei einem gemerkten Jagdort nicht.</summary>
    internal bool Chasing;
    /// <summary>Flucht (ADR 0024): wie viele Schritte noch weg vom eben verlorenen Räuber, bevor die Flucht endet; -1 = in Wahrnehmung.</summary>
    internal int FleeExtraStepsLeft = -1;
    internal bool FleeDuckLogged, FleeCornerLogged;
    /// <summary>Wachsamkeit (ADR 0024, Punkt 3): Tick, bis zu dem das Wachsam gilt; danach endet sie von selbst.</summary>
    internal long AlertUntilTick;
    /// <summary>
    /// Je Art des Ortes das Feld, das bei diesem Besuch schon leer vorgefunden und abgewertet wurde (-1 = keins). Erst wenn
    /// das Tier den Ort verlassen hat, zählt der nächste leere Fund wieder.
    /// </summary>
    internal readonly int[] CheckedPlace = { -1, -1, -1, -1 };
    /// <summary>Richtung (0..5) der Futtersuche, -1 = keine. Ein suchendes Tier hält seine Richtung, statt im Kreis zu tappen.</summary>
    public int Heading { get; internal set; } = -1;
    public Creature? TargetCreature { get; internal set; }
    /// <summary>
    /// Auf Nahrungssuche (Hysterese, Phase 1): beginnt ab <see cref="CreatureSystem.ForageStart"/> Hunger und endet erst bei
    /// <see cref="CreatureSystem.ForageStop"/>. Dazwischen bleibt es dabei, statt zwischen Fressen und anderem zu pendeln.
    /// </summary>
    public bool Foraging { get; internal set; }
    /// <summary>Der laufende Schritt ist gerannt (Jagd, Flucht).</summary>
    internal bool Ran;
    internal int DecisionCooldown;
    /// <summary>Tage bis zur nächsten Reviermarke (ADR 0022).</summary>
    internal float MarkCooldown;

    /// <summary>Eigene Sinneswerte (Phase 2): Artwert mit individueller Streuung, später vererbt.</summary>
    public Senses Senses { get; internal set; }
    /// <summary>Blickrichtung im Bogenmaß (0 = Osten, positiv nach Süden wie <see cref="Welt.HexCoord.Center"/>).</summary>
    public float Facing { get; internal set; }

    // Fortpflanzung
    public float PregnantDays { get; internal set; } = -1f;
    public bool IsPregnant => PregnantDays >= 0;
    internal float FatherlessCooldown;

    /// <summary>Tage bis zum nächsten Jagdversuch (nach einem Fehlschlag).</summary>
    public float HuntCooldown { get; internal set; }

    public bool Alive => Cause == DeathCause.None;
    public DeathCause Cause { get; internal set; }
    public long DiedAtTick { get; internal set; } = -1;

    /// <summary>Wie viel Lebenszeit diese Kreatur bekommt (individuell gestreut).</summary>
    internal float LifeSpan;
}
