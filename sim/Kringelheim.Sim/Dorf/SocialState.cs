using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Dorf;

/// <summary>
/// Begegnungen im Dorf (ADR 0029): Wer etwas geschehen lässt, meldet es hier einmal, das <see cref="SocialSystem"/>
/// verteilt es im selben Tick an alle, die es mitbekommen.
/// </summary>
public sealed class SocialState
{
    internal readonly List<Encounter> Open = new();
    /// <summary>Wann ein Paar zuletzt zusammen gegessen oder gearbeitet hat (Tick), je Paar die kleinere Nummer zuerst.</summary>
    internal readonly Dictionary<(EncounterKind Kind, int Low, int High), long> Shared = new();
    /// <summary>Bis wann (Tick) ein Paar nicht wieder miteinander redet.</summary>
    internal readonly Dictionary<(int Low, int High), long> TalkPause = new();
    /// <summary>Paare, die schon Freunde geworden sind; die Chronik meldet jedes nur einmal.</summary>
    internal readonly HashSet<(int Low, int High)> Friends = new();
    /// <summary>Vorgegebene Chemie, nur für Teststände.</summary>
    internal readonly Dictionary<(int Low, int High), float> FixedChemistry = new();
    private int _nextId = 1;

    /// <summary>Bisher gezählte Begegnungen.</summary>
    public int Count => _nextId - 1;

    /// <summary>Hält eine Begegnung fest. <paramref name="target"/> fehlt, wenn es niemandem galt.</summary>
    public Encounter Report(World world, EncounterKind kind, Foermling actor, Foermling? target = null, Skill skill = Skill.None, string? topic = null)
    {
        if (target == actor) throw new ArgumentException("Eine Begegnung braucht zwei verschiedene Förmlinge.", nameof(target));
        var e = new Encounter(_nextId++, world.Tick, actor.Field, kind, actor.Id, target?.Id ?? -1, skill, topic ?? EncounterCatalog.Default.Of(kind).Topic);
        Open.Add(e);
        return e;
    }

    public const float MaxChemistry = 15f;

    /// <summary>
    /// Chemie eines Paars (-15..15), für beide gleich und meist nahe null. Hängt nur an Weltseed und beiden Nummern, also
    /// nicht daran, wer wen zuerst trifft.
    /// </summary>
    public float Chemistry(ulong worldSeed, int a, int b)
    {
        var pair = a < b ? (a, b) : (b, a);
        if (FixedChemistry.TryGetValue(pair, out float set)) return set;
        var rng = SimRandom.Derive(worldSeed, 0xC4E3_1100_0000_0000UL ^ ((ulong)(uint)pair.Item1 << 32 | (uint)pair.Item2) * 0x9E37_79B9_7F4A_7C15UL);
        return (float)(rng.NextDouble() + rng.NextDouble() - 1.0) * MaxChemistry;
    }
}
