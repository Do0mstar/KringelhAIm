namespace Kringelheim.Sim.Dorf;

/// <summary>Eine Menge eines Guts an einem Ort (ADR 0009). Mengen sind Kommazahlen, damit Essen und Ernten stetig laufen.</summary>
public sealed class Stack
{
    internal Stack(Good good, int field) { Good = good; Field = field; }
    public Good Good { get; }
    public int Field { get; }
    public float Amount { get; internal set; }
}

/// <summary>Alle Stapel der Welt, nach Feld; je Feld höchstens ein Stapel je Gut.</summary>
public sealed class StackState
{
    private readonly Dictionary<int, List<Stack>> _byField = new();

    /// <summary>Steigt bei jeder Änderung, damit die Darstellung weiß, wann sie neu zeichnen muss.</summary>
    public int Version { get; private set; }

    public IEnumerable<Stack> All => _byField.Values.SelectMany(l => l);

    public IReadOnlyList<Stack> On(int field) =>
        _byField.TryGetValue(field, out var l) ? l : Array.Empty<Stack>();

    public bool Any(int field) => _byField.ContainsKey(field);

    public void Put(int field, Good good, float amount)
    {
        if (amount <= 0f) return;
        if (!_byField.TryGetValue(field, out var list)) _byField[field] = list = new List<Stack>(2);
        var s = list.Find(x => x.Good == good);
        if (s == null) list.Add(s = new Stack(good, field));
        s.Amount += amount;
        Version++;
    }

    /// <summary>Nimmt bis zu <paramref name="max"/> Einheiten vom Stapel; gibt zurück, wie viel es war.</summary>
    public float Take(int field, Good good, float max)
    {
        if (!_byField.TryGetValue(field, out var list)) return 0f;
        var s = list.Find(x => x.Good == good);
        if (s == null) return 0f;
        float n = Math.Min(max, s.Amount);
        s.Amount -= n;
        if (s.Amount <= 0.001f)
        {
            list.Remove(s);
            if (list.Count == 0) _byField.Remove(field);
        }
        Version++;
        return n;
    }

    /// <summary>Menge eines Guts (oder aller passenden Güter) auf den angegebenen Feldern.</summary>
    public float Total(IEnumerable<int> fields, Func<Good, bool> which)
    {
        float sum = 0;
        foreach (int f in fields)
            if (_byField.TryGetValue(f, out var list))
                foreach (var s in list) if (which(s.Good)) sum += s.Amount;
        return sum;
    }
}
