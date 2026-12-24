namespace Kringelheim.Sim.Core;

/// <summary>Ein Messpunkt der Populationskurven.</summary>
public sealed record StatSample(long Tick, float Day, float[] Values);

/// <summary>
/// Zeichnet in festen Abständen Werte auf (Tierzahlen je Art, Bewuchs je Pflanzenart, Wetter).
/// Ist der Speicher voll, wird jeder zweite Punkt verworfen und der Abstand verdoppelt:
/// so bleibt die ganze Geschichte erhalten, nur gröber.
/// </summary>
public sealed class Statistics : ISimSystem
{
    [NotInSnapshot] private readonly List<(string Name, string Group, Func<World, float> Read)> _series = new();

    public Statistics(int sampleTicks = 125, int capacity = 512)
    {
        SampleTicks = sampleTicks;
        Capacity = capacity;
    }

    public int SampleTicks { get; private set; }
    public int Capacity { get; }
    public List<StatSample> Samples { get; } = new();
    public IReadOnlyList<(string Name, string Group, Func<World, float> Read)> Series => _series;

    public Statistics Track(string name, string group, Func<World, float> read)
    {
        _series.Add((name, group, read));
        return this;
    }

    public void Tick(World world)
    {
        if (world.Tick % SampleTicks != 0) return;
        var values = new float[_series.Count];
        for (int i = 0; i < values.Length; i++) values[i] = _series[i].Read(world);
        Samples.Add(new StatSample(world.Tick, (float)world.Tick / world.Calendar.TicksPerDay, values));
        if (Samples.Count >= Capacity)
        {
            // Gerade Indizes bleiben (0, 2, 4 …), so auch der Weltbeginn; alle Ticks liegen danach im neuen Raster
            int write = 0;
            for (int read = 0; read < Samples.Count; read += 2) Samples[write++] = Samples[read];
            Samples.RemoveRange(write, Samples.Count - write);
            SampleTicks *= 2;
        }
    }
}
