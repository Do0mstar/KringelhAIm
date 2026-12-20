namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Geruchsfeld (Phase 4, ADR 0021): je Feld und Kanal eine Konzentration in der Luft und eine Duftspur am Boden.
/// Kanäle: eine je Tierart, dazu „Mensch“ (alle Förmlinge) und „Aas“ (Kadaver). Gespeichert verschränkt
/// (<c>feld * Kanäle + kanal</c>), weil Transport und Riechen je Feld alle Kanäle zusammen lesen.
/// Einheit: 1 = was ein Tier mit Körpermasse 1 (<see cref="CreatureSpecies.PreyNutrition"/>) in einer Spielstunde abgibt.
/// Die Simulation rechnet das Feld in <see cref="ScentSystem"/>; Tiere lesen es nur auf dem eigenen und den
/// Nachbarfeldern (Grundregel 1, ADR 0020).
/// </summary>
public sealed class ScentField
{
    /// <summary>Leeres Feld ohne Kanäle, solange keine Arten angemeldet sind (Tests, eigene Aufbauten).</summary>
    public ScentField() : this(0, Array.Empty<CreatureSpecies>()) { }

    public ScentField(int fieldCount, IReadOnlyList<CreatureSpecies> species)
    {
        FieldCount = fieldCount;
        var ids = new List<string>();
        foreach (var s in species)
            if (s.Id != VillagerId && !_channel.ContainsKey(s.Id)) { _channel[s.Id] = ids.Count; ids.Add(s.Id); }
        Human = ids.Count; ids.Add(HumanId);
        Carrion = ids.Count; ids.Add(CarrionId);
        _channel[HumanId] = Human;
        _channel[CarrionId] = Carrion;
        Ids = ids;
        Channels = ids.Count;
        Air = new float[fieldCount * Channels];
        Ground = new float[fieldCount * Channels];
        // Reviermarken (ADR 0022): ein Kanal je markierender Art, nur am Boden
        var marks = new List<string>();
        foreach (var s in species)
            if (s.Marks && !_mark.ContainsKey(s.Id)) { _mark[s.Id] = marks.Count; marks.Add(s.Id); }
        MarkIds = marks;
        MarkChannels = marks.Count;
        Marks = new float[fieldCount * MarkChannels];

        // Wer jagt wen: daraus die Kanäle, die eine Art als Beute oder als Gefahr riecht (gleiche Regel wie das Sehen)
        foreach (var s in species)
        {
            if (_prey.ContainsKey(s.Id)) continue;
            var prey = new List<int>();
            if (s.Diet.Prey is { } eats)
                foreach (var id in eats) if (_channel.TryGetValue(id, out int k) && !prey.Contains(k)) prey.Add(k);
            _prey[s.Id] = prey.ToArray();
        }
        foreach (var s in species)
        {
            if (_threat.ContainsKey(s.Id)) continue;
            var threat = new List<int>();
            foreach (var o in species)
                if (o.Diet.Prey is { } eats && Array.IndexOf(eats, s.Id) >= 0)
                {
                    int k = ChannelOf(o);
                    if (k >= 0 && !threat.Contains(k)) threat.Add(k);
                }
            _threat[s.Id] = threat.ToArray();
        }
    }

    public const string HumanId = "mensch", CarrionId = "aas";
    /// <summary>Id der Förmlinge (ADR 0006): Sie riechen alle gleich, als „Mensch“.</summary>
    public const string VillagerId = "foermling";

    private readonly Dictionary<string, int> _channel = new();
    private readonly Dictionary<string, int[]> _prey = new(), _threat = new();
    private readonly Dictionary<string, int> _mark = new();

    /// <summary>Reviermarken am Boden, je Feld und markierender Art: <c>Marks[feld * MarkChannels + k]</c>.</summary>
    public float[] Marks { get; }
    public int MarkChannels { get; }
    /// <summary>Arten mit Reviermarken, in Kanal-Reihenfolge.</summary>
    public IReadOnlyList<string> MarkIds { get; }

    /// <summary>Markenkanal einer Art, -1 = markiert nicht.</summary>
    public int MarkChannelOf(CreatureSpecies s) => _mark.TryGetValue(s.Id, out int k) ? k : -1;

    public float MarkAt(int field, int k) => k < 0 ? 0f : Marks[field * MarkChannels + k];

    public void EmitMark(int field, int k, float amount)
    {
        if (k >= 0 && amount > 0f) Marks[field * MarkChannels + k] += amount;
    }

    public int FieldCount { get; }
    public int Channels { get; }
    /// <summary>Kanal-Ids: Tierarten, dann <see cref="HumanId"/> und <see cref="CarrionId"/>.</summary>
    public IReadOnlyList<string> Ids { get; }
    public int Human { get; }
    public int Carrion { get; }
    /// <summary>Nur der Aas-Kanal, als Liste für <see cref="Sum"/>.</summary>
    public int[] CarrionChannels => _carrion ??= new[] { Carrion };
    private int[]? _carrion;

    /// <summary>Konzentration in der Luft, verschränkt: <c>Air[feld * Channels + kanal]</c>.</summary>
    public float[] Air { get; private set; }
    /// <summary>Duftspur am Boden, verschränkt wie <see cref="Air"/>. Gibt langsam an die Luft ab.</summary>
    public float[] Ground { get; }

    /// <summary>Kanal einer Art (Förmlinge: Mensch), -1 = keiner.</summary>
    public int ChannelOf(CreatureSpecies s) =>
        _channel.TryGetValue(s.Id == VillagerId ? HumanId : s.Id, out int k) ? k : -1;

    /// <summary>Kanal nach Id (auch <see cref="HumanId"/>, <see cref="CarrionId"/>), -1 = keiner.</summary>
    public int ChannelOf(string id) => _channel.TryGetValue(id, out int k) ? k : -1;

    /// <summary>Kanäle der Beutearten dieser Art.</summary>
    public int[] PreyChannels(CreatureSpecies s) => _prey.TryGetValue(s.Id, out var k) ? k : Array.Empty<int>();

    /// <summary>Kanäle der Arten, die diese Art jagen (Förmlinge als Mensch).</summary>
    public int[] ThreatChannels(CreatureSpecies s) => _threat.TryGetValue(s.Id, out var k) ? k : Array.Empty<int>();

    /// <summary>Konzentration eines Kanals in der Luft auf einem Feld.</summary>
    public float At(int field, int channel) => channel < 0 || Channels == 0 ? 0f : Air[field * Channels + channel];

    /// <summary>Summe mehrerer Kanäle in der Luft auf einem Feld.</summary>
    public float Sum(int field, int[] channels)
    {
        if (channels.Length == 0 || Channels == 0) return 0f;
        int b = field * Channels;
        float sum = 0f;
        foreach (int k in channels) sum += Air[b + k];
        return sum;
    }

    /// <summary>Geruch in die Luft geben (Körpergeruch, Aas).</summary>
    public void EmitAir(int field, int channel, float amount)
    {
        if (channel >= 0 && amount > 0f) Air[field * Channels + channel] += amount;
    }

    /// <summary>Duftspur auf den Boden legen (Schritte).</summary>
    public void EmitGround(int field, int channel, float amount)
    {
        if (channel >= 0 && amount > 0f) Ground[field * Channels + channel] += amount;
    }

    /// <summary>Alles auf null (Tests).</summary>
    public void Clear()
    {
        Array.Clear(Air);
        Array.Clear(Ground);
        Array.Clear(Marks);
    }

    /// <summary>Tauscht die Luft gegen einen fertig gerechneten Puffer (nur <see cref="ScentSystem"/>).</summary>
    internal float[] SwapAir(float[] next)
    {
        var old = Air;
        Air = next;
        return old;
    }
}
