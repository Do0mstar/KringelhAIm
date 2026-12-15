namespace Kringelheim.Sim.Lebewesen;

/// <summary>Alle Lebewesen der Welt und ein Feld-Index für schnelle Nachbarschaftssuche.</summary>
public sealed class CreatureState
{
    private readonly List<Creature>?[] _byField;
    private readonly List<int> _touched = new();

    /// <summary>Steht im Index gerade jemand auf dem Feld? Spart in heißen Schleifen den Blick in die Liste.</summary>
    private readonly bool[] _occupied;

    public CreatureState(int fieldCount)
    {
        Carcasses = new Carcasses(fieldCount);
        _byField = new List<Creature>?[fieldCount];
        _occupied = new bool[fieldCount];
    }

    public List<Creature> All { get; } = new();
    /// <summary>Reste gerissener Beute.</summary>
    public Carcasses Carcasses { get; }
    /// <summary>Die zuletzt gestorbenen Lebewesen (neueste zuerst), für den Beobachter.</summary>
    public LinkedList<Creature> RecentDeaths { get; } = new();
    internal int NextId = 1;
    /// <summary>Todesfälle seit Beginn je (Art, Ursache).</summary>
    public Dictionary<(string Species, DeathCause Cause), int> DeathCounts { get; } = new();
    /// <summary>Geburten seit Beginn je Art.</summary>
    public Dictionary<string, int> BirthCounts { get; } = new();
    /// <summary>Zugewanderte Tiere seit Beginn je Art (<see cref="MigrationSystem"/>). Abwandern gibt es bisher nicht.</summary>
    public Dictionary<string, int> ArrivalCounts { get; } = new();

    public IReadOnlyList<Creature> On(int field) => (IReadOnlyList<Creature>?)_byField[field] ?? Array.Empty<Creature>();

    /// <summary>Wie <see cref="On"/>, für heiße Schleifen: die Liste selbst oder null, wenn das Feld nie belegt war.</summary>
    internal List<Creature>? At(int field) => _occupied[field] ? _byField[field] : null;

    public int Count(string speciesId) => All.Count(c => c.Species.Id == speciesId);

    internal void RebuildIndex()
    {
        foreach (int f in _touched) { _byField[f]!.Clear(); _occupied[f] = false; }
        _touched.Clear();
        foreach (var c in All)
        {
            if (!c.Alive) continue;
            var list = _byField[c.Field] ??= new List<Creature>(4);
            if (list.Count == 0) { _touched.Add(c.Field); _occupied[c.Field] = true; }
            list.Add(c);
        }
    }
}
