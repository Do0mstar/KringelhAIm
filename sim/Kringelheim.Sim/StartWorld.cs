using Kringelheim.Sim.Core;

namespace Kringelheim.Sim;

/// <summary>
/// Die Welt, mit der jedes neue Spiel beginnt: immer derselbe Seed, zwei Jahre Vorlauf bis zum Morgen der Ankunft. Weil
/// sie jedes Mal gleich ist, liegt sie der exportierten Datei fertig gerechnet bei (Runner-Modus <c>startwelt</c>,
/// aufgerufen von <c>tools/export-windows.sh</c>).
/// </summary>
public static class StartWorld
{
    public const ulong Seed = 1337;
    /// <summary>Weltgröße in Feldern: Breite entlang der Küste, Tiefe vom Gebirge (Norden) zum Meer (Süden).</summary>
    public const int Width = 192, Depth = 128;
    /// <summary>Ein Tag (500 Ticks) dauert bei Tempo x1 etwa 4 Minuten.</summary>
    public const double TicksPerSecond = 500.0 / 240.0;
    /// <summary>So viele Jahre läuft die Welt vor der Ankunft.</summary>
    public const int WarmupYears = 2;
    /// <summary>Uhrzeit der Ankunft.</summary>
    public const double StartHour = 9.0;

    public static Simulation Create(bool demoBuildings = false) =>
        SimulationSetup.CreateStandard(Width, Depth, Seed, TicksPerSecond, demoBuildings: demoBuildings);

    public static long WarmupTicks(Calendar calendar, double days, double hour) => (long)((days + hour / 24.0) * calendar.TicksPerDay);

    /// <summary>Rechnet den ganzen Vorlauf (dauert Minuten) und schreibt den Schnappschuss.</summary>
    public static Simulation Write(string path)
    {
        var sim = Create();
        long ticks = WarmupTicks(sim.World.Calendar, WarmupYears * sim.World.Calendar.DaysPerYear, StartHour);
        while (sim.World.Tick < ticks) sim.Step();
        using var file = File.Create(path);
        WorldSnapshot.Save(sim, file);
        return sim;
    }
}
