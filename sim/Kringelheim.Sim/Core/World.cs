using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Core;

/// <summary>Kompletter Simulationszustand. Die Präsentation liest ihn nur.</summary>
public sealed class World
{
    public World(int width, int height, ulong seed)
    {
        Seed = seed;
        Random = new SimRandom(seed);
        Terrain = TerrainGenerator.Generate(width, height, Random.Fork(1));
    }

    public ulong Seed { get; }
    public long Tick { get; internal set; }
    public SimRandom Random { get; }
    public TerrainGrid Terrain { get; }

    /// <summary>Prüfsumme über den Zustand, für Determinismus-Tests und später Replays.</summary>
    public ulong Checksum()
    {
        ulong h = 1469598103934665603UL;
        void Mix(ulong v) { h ^= v; h *= 1099511628211UL; }
        Mix((ulong)Tick);
        Mix(Random.State);
        foreach (var v in Terrain.Heights) Mix((ulong)BitConverter.SingleToInt32Bits(v));
        foreach (var l in Terrain.Levels) Mix((ulong)l);
        return h;
    }
}
