namespace Kringelheim.Sim.Dorf;

/// <summary>Die sechs Empfindungen des Beziehungssterns (ADR 0029), im Uhrzeigersinn von oben.</summary>
public enum Feeling { Romance, Affection, Trust, Attachment, Care, Respect }

/// <summary>Was einem Förmling von einer Begegnung blieb. <see cref="Weight"/>: 1 = volle Wirkung, weniger bei Wiederholung oder weil es ihm nicht so wichtig war.</summary>
public readonly record struct Experience(int Encounter, EncounterKind Kind, EncounterRole Role, Skill Skill, long Tick, float Weight);

/// <summary>Groll mit seinem Anlass.</summary>
public readonly record struct Grudge(float Strength, long Tick, EncounterKind Cause);

/// <summary>
/// Beziehung eines Förmlings zu einem anderen (ADR 0029), eine Richtung. Jede Empfindung ist ein Startwert plus die Summe
/// der Erlebnisse, die mit ihrer Halbwertszeit verblassen; gerechnet wird erst beim Nachsehen, deshalb kostet eine ruhende
/// Beziehung nichts. Dieselbe Klasse hält auch, was jemand über die Gefühle eines anderen vermutet (<see cref="Guess"/>).
/// </summary>
public sealed class Bond
{
    public const int Feelings = 6;
    /// <summary>So viele Erlebnisse merkt er sich je Person; das schwächste vergisst er zuerst.</summary>
    public const int MaxExperiences = 12;
    /// <summary>Unter diesem Anteil seiner vollen Wirkung ist ein Erlebnis vergessen.</summary>
    public const float ForgetBelow = 0.03f;

    private readonly float[] _delta = new float[Feelings];
    private readonly bool[] _known = new bool[Feelings];
    private readonly Dictionary<Skill, float> _skills = new();
    private readonly List<Experience> _experiences = new();
    private readonly float _chemistry;
    private long _tick;

    internal Bond(int other, string name, float chemistry, long tick, bool guess = false)
    {
        (Other, Name, _chemistry, _tick, Since, Guess) = (other, name, chemistry, tick, tick, guess);
    }

    /// <summary>Nummer des anderen. Der Name bleibt, auch wenn es ihn nicht mehr gibt.</summary>
    public int Other { get; }
    public string Name { get; }
    /// <summary>Seit der ersten bedeutsamen Begegnung (Tick).</summary>
    public long Since { get; }
    /// <summary>Nur eine Vermutung aus Beobachtetem? Dann sind Empfindungen ohne Anhaltspunkt unbekannt.</summary>
    public bool Guess { get; }
    /// <summary>Wie gut er den anderen einschätzen kann (0..1), unabhängig davon, ob er ihn mag.</summary>
    public float Familiarity { get; private set; }
    public IReadOnlyList<Experience> Experiences => _experiences;

    /// <summary>Hat er für diese Empfindung einen Anhaltspunkt? Eigene Gefühle kennt jeder.</summary>
    public bool Knows(Feeling f) => !Guess || _known[(int)f];

    /// <summary>Stärke 0..100. Bei einer Vermutung ohne Anhaltspunkt erst <see cref="Knows"/> fragen: Unbekannt ist nicht null.</summary>
    public float Of(Feeling f, long tick, Core.Calendar calendar)
    {
        float delta = f == Feeling.Respect ? RespectDelta() : _delta[(int)f];
        return Math.Clamp(StartOf(f) + delta * Fade(HalfLife(f), tick - _tick, calendar), 0f, 100f);
    }

    /// <summary>Respekt für eine Fertigkeit; ohne Erfahrung damit der Startwert.</summary>
    public float RespectFor(Skill skill, long tick, Core.Calendar calendar) =>
        Math.Clamp(StartOf(Feeling.Respect) + _skills.GetValueOrDefault(skill) * Fade(HalfLife(Feeling.Respect), tick - _tick, calendar), 0f, 100f);

    private Grudge? _grudge;

    /// <summary>Groll mit Anlass, oder null, wenn er verraucht ist.</summary>
    public Grudge? GrudgeAt(long tick, Core.Calendar calendar)
    {
        if (_grudge is not { } g) return null;
        float now = g.Strength * Fade(EncounterCatalog.Default.GrudgeHalfLifeDays, tick - g.Tick, calendar);
        return now < 3f ? null : g with { Strength = now };
    }

    /// <summary>
    /// Wie viel eines Erlebnisses noch da ist (0..1), nach der Empfindung, auf die es am stärksten wirkt. Verbundenheit hält
    /// zwar fast ewig, der einzelne Tag dahinter verschwimmt trotzdem.
    /// </summary>
    public static float Freshness(in Experience e, long tick, Core.Calendar calendar)
    {
        var effect = EncounterCatalog.Default.Of(e.Kind).For(e.Role);
        var main = Feeling.Affection;
        if (effect != null)
            foreach (var f in Enum.GetValues<Feeling>())
                if (MathF.Abs(effect.Of(f)) > MathF.Abs(effect.Of(main))) main = f;
        return e.Weight * Fade(MathF.Min(HalfLife(main), 20f), tick - e.Tick, calendar);
    }

    /// <summary>Das Erlebnis, das gerade am meisten nachwirkt, sonst null.</summary>
    public Experience? Strongest(long tick, Core.Calendar calendar) => _experiences.Count == 0 ? null : _experiences
        .OrderByDescending(e => Freshness(e, tick, calendar) * Impact(e)).ThenByDescending(e => e.Encounter).First();

    /// <summary>Verbucht eine Begegnung. Dieselbe wirkt nie zweimal.</summary>
    /// <param name="personal">Wie wichtig sie ihm ist (Vorlieben, Persönlichkeit), 1 = normal.</param>
    /// <returns>Gewicht nach Wiederholung und Wichtigkeit, 0 = nichts Neues.</returns>
    internal float Add(in Encounter e, EncounterRole role, float personal, Core.Calendar calendar)
    {
        int id = e.Id;
        var kind = e.Kind;
        if (_experiences.Exists(x => x.Encounter == id)) return 0f;
        var catalog = EncounterCatalog.Default;
        if (catalog.Of(kind).For(role) is not { } effect) return 0f;
        Settle(e.Tick, calendar);
        // Wiederholung zählt weniger: je mehr vom Gleichen noch nachwirkt, desto weniger kommt dazu
        float still = 0f;
        foreach (var x in _experiences) if (x.Kind == kind && x.Role == role) still += Freshness(x, e.Tick, calendar);
        float weight = MathF.Pow(catalog.Repeat, still) * personal;
        foreach (var f in Enum.GetValues<Feeling>())
        {
            float d = effect.Of(f) * weight;
            if (d == 0f) continue;
            _known[(int)f] = true;
            if (f == Feeling.Respect) _skills[e.Skill] = Bounded(f, _skills.GetValueOrDefault(e.Skill) + d);
            else _delta[(int)f] = Bounded(f, _delta[(int)f] + d);
        }
        var grudge = GrudgeAt(e.Tick, calendar);
        if (effect.Grudge > 0f) _grudge = new Grudge(MathF.Min(100f, (grudge?.Strength ?? 0f) + effect.Grudge * weight), e.Tick, kind);
        else if (effect.Calms > 0f && grudge is { } g) _grudge = g with { Strength = g.Strength * (1f - effect.Calms), Tick = e.Tick };
        Familiarity += (1f - Familiarity) * 0.05f;
        _experiences.Add(new Experience(e.Id, kind, role, e.Skill, e.Tick, weight));
        long now = e.Tick;
        _experiences.RemoveAll(x => Freshness(x, now, calendar) < ForgetBelow);
        if (_experiences.Count > MaxExperiences)
            _experiences.Remove(_experiences.OrderBy(x => Freshness(x, now, calendar) * Impact(x)).ThenBy(x => x.Encounter).First());
        return weight;
    }

    /// <summary>Nur für Teststände und Tests: setzt den Stern auf ein Vergleichsprofil.</summary>
    internal void Set(long tick, params float[] star)
    {
        _tick = tick;
        _skills.Clear();
        for (int i = 0; i < Feelings; i++)
        {
            float d = star[i] - StartOf((Feeling)i);
            if ((Feeling)i == Feeling.Respect) _skills[Skill.None] = d; else _delta[i] = d;
            _known[i] = true;
        }
    }

    /// <summary>Die Fertigkeit, die am weitesten vom Startwert weg ist, steht für den Respekt im Ganzen.</summary>
    private float RespectDelta()
    {
        float best = 0f;
        foreach (var skill in Enum.GetValues<Skill>())
            if (_skills.TryGetValue(skill, out float d) && MathF.Abs(d) > MathF.Abs(best)) best = d;
        return best;
    }

    private void Settle(long tick, Core.Calendar calendar)
    {
        for (int i = 0; i < Feelings; i++) _delta[i] *= Fade(HalfLife((Feeling)i), tick - _tick, calendar);
        float respect = Fade(HalfLife(Feeling.Respect), tick - _tick, calendar);
        foreach (var skill in _skills.Keys.ToList()) _skills[skill] *= respect;
        _tick = tick;
    }

    private float StartOf(Feeling f) => EncounterCatalog.Default.Start.Of(f) + (f == Feeling.Affection ? _chemistry : 0f);

    private float Bounded(Feeling f, float delta) => Math.Clamp(delta, -StartOf(f), 100f - StartOf(f));

    private static float HalfLife(Feeling f) => EncounterCatalog.Default.HalfLifeDays.Of(f);

    private static float Fade(float halfLifeDays, long ticks, Core.Calendar calendar) =>
        ticks <= 0 ? 1f : MathF.Exp(-0.6931472f * ticks / (halfLifeDays * calendar.TicksPerDay));

    private static float Impact(in Experience e)
    {
        if (EncounterCatalog.Default.Of(e.Kind).For(e.Role) is not { } effect) return 0f;
        float sum = effect.Grudge * 0.5f;
        foreach (var f in Enum.GetValues<Feeling>()) sum += MathF.Abs(effect.Of(f));
        return sum;
    }
}
