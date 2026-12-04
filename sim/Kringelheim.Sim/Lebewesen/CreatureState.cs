namespace Kringelheim.Sim.Lebewesen;

/// <summary>Alle Lebewesen der Welt und ein Feld-Index für schnelle Nachbarschaftssuche.</summary>
public sealed class CreatureState
{
    private readonly List<Creature>?[] _byField;
    private readonly List<int> _touched = new();

    public CreatureState(int fieldCount) => _byField = new List<Creature>?[fieldCount];

    public List<Creature> All { get; } = new();
    /// <summary>Die zuletzt gestorbenen Lebewesen (neueste zuerst), für den Beobachter.</summary>
    public LinkedList<Creature> RecentDeaths { get; } = new();
    internal int NextId = 1;
    /// <summary>Todesfälle seit Beginn je (Art, Ursache).</summary>
    public Dictionary<(string Species, DeathCause Cause), int> DeathCounts { get; } = new();
    /// <summary>Geburten seit Beginn je Art.</summary>
    public Dictionary<string, int> BirthCounts { get; } = new();

    public IReadOnlyList<Creature> On(int field) => (IReadOnlyList<Creature>?)_byField[field] ?? Array.Empty<Creature>();

    public int Count(string speciesId) => All.Count(c => c.Species.Id == speciesId);

    internal void RebuildIndex()
    {
        foreach (int f in _touched) _byField[f]!.Clear();
        _touched.Clear();
        foreach (var c in All)
        {
            if (!c.Alive) continue;
            var list = _byField[c.Field] ??= new List<Creature>(4);
            if (list.Count == 0) _touched.Add(c.Field);
            list.Add(c);
        }
    }
}
