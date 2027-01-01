using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Core;

/// <summary>Kompletter Simulationszustand. Die Präsentation liest ihn nur.</summary>
public sealed class World
{
    public World(int width, int height, ulong seed, Calendar? calendar = null)
    {
        Seed = seed;
        Random = new SimRandom(seed);
        Terrain = TerrainGenerator.Generate(width, height, Random.Fork(1));
        Calendar = calendar ?? new Calendar();
        Ecology = new EcologyState(Terrain);
        Creatures = new CreatureState(Terrain.FieldCount);
        Building = new BuildingState(Terrain);
        Stacks = new StackState();
        Village = new VillageState(Terrain.FieldCount);
    }

    public ulong Seed { get; }
    /// <summary>Insel oder Teststand Lichtung; der Spielstand legt danach die Welt an.</summary>
    public WorldKind Kind { get; internal set; }
    public long Tick { get; internal set; }
    public SimRandom Random { get; }
    public TerrainGrid Terrain { get; }
    public Calendar Calendar { get; }
    public EcologyState Ecology { get; }
    public CreatureState Creatures { get; }
    public BuildingState Building { get; }
    /// <summary>Stapel von Gütern, die in der Welt liegen (ADR 0009).</summary>
    public StackState Stacks { get; }
    public VillageState Village { get; }
    /// <summary>Geruchsfeld (Phase 4, ADR 0021); ohne angemeldete Arten leer.</summary>
    public ScentField Scent { get; internal set; } = new();
    /// <summary>Ereignis-Log (Tode, Aussterben, Fluten, Entscheidungen …); ohne Ziel abgeschaltet.</summary>
    [field: NotInSnapshot] public EventLog Log { get; } = new();

    /// <summary>Datum zum aktuellen Tick.</summary>
    public CalendarDate Date => DateAt(Tick);

    /// <summary>Datum zu einem beliebigen Tick; im Teststand mit fester Jahreszeit gilt diese auch rückwirkend (z. B. für die Chronik).</summary>
    public CalendarDate DateAt(long tick)
    {
        var d = Calendar.DateAt(tick);
        if (FixedSeason is not { } s) return d;
        int day = Calendar.DaysPerSeason / 2;
        return d with { Season = s, DayOfSeason = day, DayOfYear = (int)s * Calendar.DaysPerSeason + day, YearFraction = ((int)s + 0.5f) / 4f };
    }

    /// <summary>Nur für den Teststand: hält die Jahreszeit in ihrer Mitte fest (null = normaler Jahreslauf).</summary>
    public Season? FixedSeason { get; set; }
    /// <summary>Nur für den Teststand: hält die Tageszeit 0..1 fest (null = normaler Tageslauf).</summary>
    public float? FixedTimeOfDay { get; set; }
    /// <summary>Tageszeit 0..1 zum aktuellen Tick, 0 = Mitternacht.</summary>
    public float TimeOfDay => FixedTimeOfDay ?? Calendar.TimeOfDay(Tick);

    /// <summary>Prüfsumme über den Zustand, für Determinismus-Tests und später Replays.</summary>
    public ulong Checksum()
    {
        ulong h = 1469598103934665603UL;
        void Mix(ulong v) { h ^= v; h *= 1099511628211UL; }
        void MixAll(float[] a) { foreach (var v in a) Mix((ulong)BitConverter.SingleToInt32Bits(v)); }
        Mix((ulong)Tick);
        Mix(Random.State);
        MixAll(Terrain.Heights);
        foreach (var l in Terrain.Layers) Mix((ulong)l);
        MixAll(Ecology.Moisture);
        MixAll(Ecology.Snow);
        MixAll(Ecology.WaterDepth);
        MixAll(Ecology.Temperature);
        foreach (var p in Ecology.Plants) MixAll(p.Density);
        foreach (var p in Ecology.Fish) MixAll(p.Density);
        foreach (var c in Creatures.All) { Mix((ulong)c.Id); Mix((ulong)c.Field); Mix((ulong)BitConverter.SingleToInt32Bits(c.Hunger)); }
        Mix((ulong)BitConverter.SingleToInt32Bits(Ecology.Weather.Temperature));
        Mix((ulong)BitConverter.SingleToInt32Bits(Ecology.Weather.Precipitation));
        return h;
    }
}
