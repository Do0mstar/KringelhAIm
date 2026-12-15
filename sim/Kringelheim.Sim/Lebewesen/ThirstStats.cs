using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>Was ein durstiges Tier gerade über Wasser weiß.</summary>
public enum WaterKnowledge
{
    /// <summary>Eine Trinkstelle liegt in Sichtweite.</summary>
    InSight,
    /// <summary>Es erinnert sich an eine Trinkstelle, die noch nass ist.</summary>
    KnownWet,
    /// <summary>Es erinnert sich an eine Trinkstelle, die ausgetrocknet ist.</summary>
    KnownDry,
    /// <summary>Es kennt keine.</summary>
    None,
}

/// <summary>Ein Durst-Tod mit der Lage des Wassers in diesem Moment.</summary>
/// <param name="Steps">Schritte auf begehbaren Feldern bis zur nächsten Trinkstelle, -1 = keine in Reichweite der Suche.</param>
/// <param name="EverDrank">Hat das Tier seit Beginn der Zählung oder seit seiner Geburt je getrunken?</param>
public readonly record struct ThirstDeath(string Species, Season Season, int Year, int Steps, WaterKnowledge Knowledge, ActionKind Action, bool EverDrank, bool Starving);

/// <summary>Summen einer Art in einer Jahreszeit. Durstig heißt Durst ab <see cref="ThirstStats.Thirsty"/>.</summary>
public sealed class ThirstTally
{
    public long Ticks { get; internal set; }
    public double ThirstSum { get; internal set; }
    public long ThirstyTicks { get; internal set; }
    public long[] ThirstyByKnowledge { get; } = new long[Enum.GetValues<WaterKnowledge>().Length];
    public long[] ThirstyByAction { get; } = new long[Enum.GetValues<ActionKind>().Length];
    /// <summary>Davon wirklich an einer Trinkstelle.</summary>
    public long DrinkingTicks { get; internal set; }

    public void Add(ThirstTally o)
    {
        Ticks += o.Ticks; ThirstSum += o.ThirstSum; ThirstyTicks += o.ThirstyTicks; DrinkingTicks += o.DrinkingTicks;
        for (int i = 0; i < ThirstyByKnowledge.Length; i++) ThirstyByKnowledge[i] += o.ThirstyByKnowledge[i];
        for (int i = 0; i < ThirstyByAction.Length; i++) ThirstyByAction[i] += o.ThirstyByAction[i];
    }
}

/// <summary>
/// Zählt mit, woran Trinken scheitert: Wissen (kein Wasser bekannt), Entscheidung (anderes geht vor) oder Weg.
/// Liest bloß mit und zieht keinen Zufall. Eingehängt über <see cref="CreatureSystem.Thirst"/>.
/// </summary>
public sealed class ThirstStats
{
    public const float Thirsty = 0.5f;
    /// <summary>So weit wird beim Tod nach der nächsten Trinkstelle gesucht.</summary>
    public const int MaxSteps = 80;

    private readonly Dictionary<(string Species, Season Season), ThirstTally> _tallies = new();
    private readonly HashSet<int> _seesWater = new(), _drank = new();
    private Season _season;
    private int _year;

    public IReadOnlyDictionary<(string Species, Season Season), ThirstTally> Tallies => _tallies;
    public List<ThirstDeath> Deaths { get; } = new();

    internal void BeginTick(CalendarDate date) { _season = date.Season; _year = date.Year + 1; }

    internal void Decided(Creature c, bool seesWater)
    {
        if (seesWater) _seesWater.Add(c.Id); else _seesWater.Remove(c.Id);
    }

    private WaterKnowledge KnowledgeOf(CreatureSystem system, World world, Creature c) =>
        _seesWater.Contains(c.Id) ? WaterKnowledge.InSight : c.KnownWater < 0 ? WaterKnowledge.None
        : system.CanDrinkAt(world, c.KnownWater) ? WaterKnowledge.KnownWet : WaterKnowledge.KnownDry;

    internal void Tick(CreatureSystem system, World world, Creature c)
    {
        var key = (c.Species.Id, _season);
        if (!_tallies.TryGetValue(key, out var t)) _tallies[key] = t = new ThirstTally();
        t.Ticks++;
        t.ThirstSum += c.Thirst;
        bool drinking = c.Action == ActionKind.Drink && system.CanDrinkAt(world, c.Field);
        if (drinking) _drank.Add(c.Id);
        if (c.Thirst < Thirsty) return;
        t.ThirstyTicks++;
        t.ThirstyByKnowledge[(int)KnowledgeOf(system, world, c)]++;
        t.ThirstyByAction[(int)c.Action]++;
        if (drinking) t.DrinkingTicks++;
    }

    internal void Died(CreatureSystem system, World world, Creature c)
    {
        if (c.Cause == DeathCause.Thirst)
            Deaths.Add(new ThirstDeath(c.Species.Id, _season, _year, system.StepsToWater(world, c, MaxSteps), KnowledgeOf(system, world, c), c.Action, _drank.Contains(c.Id), c.Hunger >= 1f));
        _seesWater.Remove(c.Id);
        _drank.Remove(c.Id);
    }
}
