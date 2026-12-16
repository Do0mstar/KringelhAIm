namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Reste gerissener Beute je Feld, in Hunger-Einheiten (Phase 1, docs/plan-jaeger.md). Der Jäger frisst daran über
/// mehrere Mahlzeiten, andere Fleischfresser können mitfressen. Fleisch verdirbt: jeden Tag geht ein fester Anteil
/// verloren, kleine Reste verschwinden.
/// </summary>
public sealed class Carcasses
{
    private readonly List<int> _fields = new();
    private readonly bool[] _listed; // Feld steht in _fields (auch wenn sein Kadaver schon ganz aufgefressen ist)

    public Carcasses(int fieldCount)
    {
        Food = new float[fieldCount];
        _listed = new bool[fieldCount];
    }

    /// <summary>Essbares je Feld in Hunger-Einheiten, 0 = kein Kadaver.</summary>
    public float[] Food { get; }

    /// <summary>Felder mit Kadaver, älteste zuerst.</summary>
    public IReadOnlyList<int> Fields => _fields;

    /// <summary>Anteil, der je Kalendertag verdirbt.</summary>
    public float SpoilPerDay { get; set; } = 0.25f;

    /// <summary>Darunter ist nichts Essbares mehr übrig.</summary>
    public const float Scraps = 0.02f;

    public void Add(int field, float food)
    {
        if (food <= 0f) return;
        if (!_listed[field]) { _fields.Add(field); _listed[field] = true; }
        Food[field] += food;
    }

    /// <summary>Nimmt höchstens <paramref name="amount"/> vom Kadaver auf dem Feld; gibt das Genommene zurück.</summary>
    public float Take(int field, float amount)
    {
        float taken = Math.Min(Food[field], amount);
        Food[field] -= taken;
        return taken;
    }

    internal void Spoil(float dt)
    {
        float keep = 1f - SpoilPerDay * dt;
        for (int k = _fields.Count - 1; k >= 0; k--)
        {
            int f = _fields[k];
            Food[f] *= keep;
            if (Food[f] >= Scraps) continue;
            Food[f] = 0f;
            _fields.RemoveAt(k);
            _listed[f] = false;
        }
    }
}
