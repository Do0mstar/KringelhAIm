namespace Kringelheim.Sim.Core;

/// <summary>
/// Deterministischer Zufallsgenerator (SplitMix64). Gleicher Seed => gleiche Welt,
/// Grundlage für reproduzierbare Emergenz, Replays und Tests.
/// Niemals System.Random oder Godot-RNG im Simulationskern verwenden.
/// </summary>
public sealed class SimRandom
{
    private ulong _state;

    public SimRandom(ulong seed) => _state = seed;

    public ulong State => _state;

    public ulong NextULong()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Gleichverteilt in [0, 1).</summary>
    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <summary>Gleichverteilt in [minInclusive, maxExclusive).</summary>
    public int Range(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        return minInclusive + (int)(NextULong() % (ulong)(maxExclusive - minInclusive));
    }

    /// <summary>
    /// Teilstrom aus diesem Strom. Achtung: Fork rückt diesen Strom selbst weiter, ein zusätzlicher Fork verschiebt
    /// also alle späteren Forks. Für neue Systeme deshalb <see cref="Derive"/> nehmen.
    /// </summary>
    public SimRandom Fork(ulong salt) => new(NextULong() ^ (salt * 0x9E3779B97F4A7C15UL));

    /// <summary>
    /// Eigener Strom aus dem Welt-Seed und einem festen Salz je System. Liest keinen anderen Strom, ein neues System
    /// verschiebt so die Zufallsfolgen der bestehenden nicht.
    /// </summary>
    public static SimRandom Derive(ulong worldSeed, ulong salt) => new(worldSeed ^ salt);
}
