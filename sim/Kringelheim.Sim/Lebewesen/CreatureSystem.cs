using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Allgemeine Regeln für alle Lebewesen (ADR 0006/0007): Bedürfnisse wachsen, Wahrnehmung der Umgebung,
/// Wahl der Handlung mit dem höchsten Nutzen, Ausführen (bewegen, fressen, trinken, schlafen, fliehen,
/// jagen, paaren), Altern, Geburt und Tod.
/// </summary>
public sealed partial class CreatureSystem : ISimSystem
{
    private readonly SimRandom _rng;
    private readonly List<Creature> _born = new();

    public CreatureSystem(SimRandom rng, IActionEvaluator? evaluator = null)
    {
        _rng = rng;
        Evaluator = evaluator ?? new UtilityEvaluator();
    }

    public IActionEvaluator Evaluator { get; set; }
    public int DecisionInterval { get; set; } = 10;
    /// <summary>
    /// Nur für Messläufe (P0d): Faktor auf die Startmenge je Art, damit die Tierzahl gestaffelt werden kann, ohne den
    /// Weltaufbau zu ändern. Standard 1 = unveränderte Startmenge.
    /// </summary>
    public float StartPopulationScale { get; set; } = 1f;
    /// <summary>
    /// Snapshot-Wahrnehmung (P1a, Option A, experimentell): Die Tiere, die diesen Tick entscheiden, nehmen zu
    /// Tickbeginn parallel wahr (<see cref="PerceiveSnapshot"/>); Decide und Act bleiben seriell in alter
    /// Reihenfolge. Verhaltensänderung gegenüber dem Seriellen Pfad: Tiere reagieren nicht mehr auf Tod,
    /// Geräusch, Geruch und Fraß aus demselben Tick — ihr Wahrnehmungszeitpunkt ist der Tickbeginn. Förmlinge
    /// und im Tick aufgewachte Tiere (z. B. entkommene Beute) bleiben am seriellen Pfad. Aus = alter Pfad.
    /// </summary>
    public bool SnapshotPerception { get; set; }
    /// <summary>Ab diesem Wasserstand ist ein Feld für Nichtschwimmer unpassierbar.</summary>
    public float WadeDepth { get; set; } = 0.3f;
    /// <summary>Ab diesem Wasserstand gibt es auf einem Feld etwas zu trinken (Süßwasser, nicht das Meer).</summary>
    public float DrinkDepth { get; set; } = 0.01f;
    /// <summary>So viele Schichten kann ein Tier in einem Schritt hinauf oder hinab.</summary>
    public int MaxClimb { get; set; } = 2;

    /// <summary>Nur für den Teststand: aus = niemand findet einen Partner, es gibt keine neuen Trächtigkeiten.</summary>
    public bool BreedingEnabled { get; set; } = true;
    /// <summary>Zähler je Jägerart (Runner-Modi jaeger und teststand); null = aus, dann wird nichts gezählt.</summary>
    public HunterStats? Hunters { get; set; }
    /// <summary>Diagnose (Runner-Modus jagdbefund): sieht jede Entscheidung und jeden Zugriff, ändert nichts.</summary>
    public IHuntWatcher? HuntWatch { get; set; }
    /// <summary>Zähler zum Trinken (Runner-Modus durst); null = aus.</summary>
    public ThirstStats? Thirst { get; set; }

    private static readonly ActionKind[] Actions = Enum.GetValues<ActionKind>();
    /// <summary>Lebenstage je Kalendertag (siehe <see cref="Calendar.LifeScale"/>), für den laufenden Tick.</summary>
    private float _life = 1f;
    private int _width; // Breite des Rasters, für die Blickrichtung beim Gehen
    private ScentField? _scent;
    /// <summary>Duftspur je Schritt am Boden, mal Körpermasse (Phase 4, ADR 0021).</summary>
    public float TrailPerStep { get; set; } = 0.3f;
    /// <summary>Kalendertage, die eine volle Fettreserve trägt: sie ist für magere Jahreszeiten da und wächst mit ihnen.</summary>
    private float ReserveDays(CreatureSpecies s) => s.ReserveDays / _life;

    public void Tick(World world)
    {
        var tickMark = CreatureProbe.Begin();
        var cs = world.Creatures;
        float dt = world.Calendar.DayFraction;
        _life = world.Calendar.LifeScale;
        _width = world.Terrain.Width;
        _scent = world.Scent;
        float tod = world.TimeOfDay;
        var mark = CreatureProbe.Begin();
        cs.RebuildIndex();
        CreatureProbe.End(CreaturePart.RebuildIndex, mark);
        Hunters?.BeginTick(world.Date.Season);
        mark = CreatureProbe.Begin();
        cs.Carcasses.Spoil(dt);
        CreatureProbe.End(CreaturePart.CarcassSpoil, mark);
        Thirst?.BeginTick(world.Date);
        // Trinkstellen nur alle paar Ticks neu bestimmen; Wasser ändert sich langsam
        if (_drinkable.Length != world.Terrain.FieldCount || world.Tick % 10 == 0) UpdateDrinkable(world);
        // Snapshot-Wahrnehmung (P1a): alle Entscheider nehmen zu Tickbeginn parallel wahr; danach bleibt
        // die Tierschleife seriell. Vorwärmen der Karten passiert darin (gemeinsame Caches nicht parallel).
        if (SnapshotPerception) PerceiveSnapshot(world, tod);

        foreach (var c in cs.All)
        {
            if (!c.Alive) continue;
            CreatureProbe.Count(CreatureCounter.TickCreatures);
            mark = CreatureProbe.Begin();
            UpdateBody(world, c, dt);
            CreatureProbe.End(CreaturePart.UpdateBody, mark);
            if (!c.Alive) continue;
            if (c.LedBy != null || c.Pen != null)
            {
                mark = CreatureProbe.Begin();
                bool kept = ActKept(world, c, dt);
                CreatureProbe.End(CreaturePart.ActKept, mark);
                CreatureProbe.Count(CreatureCounter.ActKeptCalls);
                if (kept) continue;
            }

            if (--c.DecisionCooldown <= 0)
            {
                mark = CreatureProbe.Begin();
                Decide(world, c, tod);
                CreatureProbe.End(CreaturePart.Decide, mark);
                c.DecisionCooldown = DecisionInterval + c.Id % 4;
            }
            mark = CreatureProbe.Begin();
            Act(world, c, dt);
            CreatureProbe.End(CreaturePart.Act, mark);
            if (c is Dorf.Foermling looker)
            {
                mark = CreatureProbe.Begin();
                Converse(world, looker);
                CreatureProbe.End(CreaturePart.Converse, mark);
                CreatureProbe.Count(CreatureCounter.ConverseCalls);
                mark = CreatureProbe.Begin();
                Look(world, looker);
                CreatureProbe.End(CreaturePart.Look, mark);
                CreatureProbe.Count(CreatureCounter.LookCalls);
            }
            if (c.Species.Marks)
            {
                mark = CreatureProbe.Begin();
                Mark(world, c, dt);
                CreatureProbe.End(CreaturePart.Mark, mark);
                CreatureProbe.Count(CreatureCounter.MarkCalls);
            }
            mark = CreatureProbe.Begin();
            AdvanceStep(c);
            CreatureProbe.End(CreaturePart.AdvanceStep, mark);
            CreatureProbe.Count(CreatureCounter.AdvanceStepCalls);
            Hunters?.Tick(c);
            Thirst?.Tick(this, world, c);
        }

        // Tote entfernen, Neugeborene aufnehmen
        mark = CreatureProbe.Begin();
        for (int i = cs.All.Count - 1; i >= 0; i--)
        {
            var c = cs.All[i];
            if (c.Alive) continue;
            cs.All.RemoveAt(i);
            cs.RecentDeaths.AddFirst(c);
            Hunters?.Died(c);
            Thirst?.Died(this, world, c);
            var key = (c.Species.Id, c.Cause);
            cs.DeathCounts[key] = cs.DeathCounts.GetValueOrDefault(key) + 1;
            if (cs.RecentDeaths.Count > 50) cs.RecentDeaths.RemoveLast();
            CreatureProbe.Count(CreatureCounter.DeathsRemoved);
        }
        CreatureProbe.End(CreaturePart.DeathCleanup, mark);
        mark = CreatureProbe.Begin();
        foreach (var b in _born) { cs.BirthCounts[b.Species.Id] = cs.BirthCounts.GetValueOrDefault(b.Species.Id) + 1; Hunters?.Born(b); CreatureProbe.Count(CreatureCounter.BirthsAdded); }
        cs.All.AddRange(_born);
        _born.Clear();
        CreatureProbe.End(CreaturePart.BirthAdd, mark);
        CreatureProbe.End(CreaturePart.Tick, tickMark);
    }

    /// <summary>Erzeugt ein Lebewesen; Lebensdauer individuell um ±20 % gestreut.</summary>
    public Creature Spawn(World world, CreatureSpecies s, int field, float ageDays)
    {
        var c = new Creature(world.Creatures.NextId++, s, field, _rng.NextDouble() < 0.5, ageDays)
        {
            LifeSpan = s.MaxAge * (0.8f + 0.4f * (float)_rng.NextDouble()),
            Hunger = 0.2f, Thirst = 0.2f, Reserve = 0.5f, Tiredness = (float)_rng.NextDouble() * 0.5f,
            DecisionCooldown = _rng.Range(0, DecisionInterval),
        };
        c.Senses = Senses.Draw(s, _rng, SenseSpread);
        c.Capacity = c.Capacity.Draw(_rng, SenseSpread);
        c.Facing = AngleDiff((float)_rng.NextDouble() * 2f * MathF.PI, 0f);
        return c;
    }

    /// <summary>
    /// Höchstens so viele Schritte über Land liegt das Startfeld eines Tiers von einem Ufer mit offenem Wasser. Beim Start
    /// führen nur die Teiche Wasser; nasser Boden zählt nicht, er trocknet im ersten Sommer aus (Entscheidung Adrian 15.12.2026).
    /// </summary>
    public int StartWaterSteps { get; set; } = 8;

    /// <summary>
    /// Startbestand gemäß "start" der Arten (Anzahl je 2000 Landfelder), auf zufälligen passenden Feldern in der Nähe von
    /// offenem Wasser (<see cref="StartWaterSteps"/>). Jedes Tier kennt das nächste Ufer als Trinkstelle. Gibt es für eine
    /// Art kein solches Feld, startet sie auf allen Feldern ihres Lebensraums.
    /// </summary>
    public void Populate(World world, IEnumerable<CreatureSpecies> species)
    {
        var t = world.Terrain;
        float area = Enumerable.Range(0, t.FieldCount).Count(i => t.Layers[i] > 0) / 2000f;
        var (steps, shore) = ShoreMap(world, StartWaterSteps);
        foreach (var s in species)
        {
            var fields = Enumerable.Range(0, t.FieldCount).Where(i => t.Layers[i] > 0 && s.LivesAt(t.Elevation(i)) && !world.Building.IsBlocked(t, i)).ToList();
            if (fields.Count == 0) continue;
            var nearWater = fields.Where(i => steps[i] >= 0).ToList();
            if (nearWater.Count > 0) fields = nearWater;
            for (int k = 0, count = (int)MathF.Round(s.Start * area * StartPopulationScale); k < count; k++)
            {
                int f = fields[_rng.Range(0, fields.Count)];
                var c = Spawn(world, s, f, s.Maturity + (float)_rng.NextDouble() * s.MaxAge * 0.4f);
                if (shore[f] >= 0) { c.Places.Add(new Place(PlaceKind.Water, shore[f], world.Tick, 1f, 1f)); c.KnownWater = shore[f]; }
                world.Creatures.All.Add(c);
            }
        }
    }

    /// <summary>
    /// Breitensuche über Land von allen Ufern aus: Felder, die ein Tier ohne Schwimmen betreten kann und an denen es offenes
    /// Wasser trinkt (auf dem Feld oder daneben). Je Feld die Schritte bis zum nächsten Ufer und dieses Ufer, -1 = weiter als
    /// <paramref name="maxSteps"/>.
    /// </summary>
    internal (int[] Steps, int[] Shore) ShoreMap(World world, int maxSteps)
    {
        var t = world.Terrain;
        var water = world.Ecology.WaterDepth;
        var steps = new int[t.FieldCount];
        var shore = new int[t.FieldCount];
        Array.Fill(steps, -1);
        Array.Fill(shore, -1);
        var queue = new Queue<int>();
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer || water[i] > WadeDepth) continue;
            bool open = HasFreshWater(world, i);
            for (int d = 0; d < 6 && !open; d++)
            {
                int j = t.NeighborIndices[i * 6 + d];
                open = j >= 0 && t.Layers[j] > TerrainGrid.WaterLayer && HasFreshWater(world, j);
            }
            if (!open) continue;
            steps[i] = 0; shore[i] = i;
            queue.Enqueue(i);
        }
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            if (steps[i] >= maxSteps) continue;
            for (int d = 0; d < 6; d++)
            {
                int j = t.NeighborIndices[i * 6 + d];
                if (j < 0 || steps[j] >= 0 || t.Layers[j] <= TerrainGrid.WaterLayer || water[j] > WadeDepth) continue;
                steps[j] = steps[i] + 1; shore[j] = shore[i];
                queue.Enqueue(j);
            }
        }
        return (steps, shore);
    }
}
