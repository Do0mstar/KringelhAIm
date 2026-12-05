using System.Linq;
using Godot;
using Kringelheim.Sim;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>
/// Baut die Welt vor dem Spiel: erzeugt sie aus dem Seed, lässt sie einige Jahre laufen, bis sie
/// eingependelt ist, und lässt dann die Förmlinge ankommen (Ankunft). Läuft im Ladebildschirm im Hintergrund.
/// </summary>
public static class WorldBuilder
{
    public const ulong Seed = 1337;
    public const int Size = 96;
    public const double TicksPerSecond = 10;
    /// <summary>So viele Jahre läuft die Welt vor der Ankunft.</summary>
    public const int WarmupYears = 2;

    /// <summary>Vom Ladebildschirm fertig gebaute Simulation; SimulationHost übernimmt sie.</summary>
    public static Simulation? Prepared { get; set; }
    /// <summary>Fortschritt 0..1 des Vorlaufs.</summary>
    public static volatile float Progress;

    /// <summary>"-- --schnell": nur wenige Tage Vorlauf (für Bildprüfungen).</summary>
    public static bool Quick => OS.GetCmdlineUserArgs().Contains("--schnell");
    /// <summary>"-- --haus": ein paar Probehäuser (ADR 0010) und Kamera beim ersten Haus.</summary>
    public static bool Houses => OS.GetCmdlineUserArgs().Contains("--haus");
    /// <summary>"-- --beobachter": ohne Ankunft, nur die Welt.</summary>
    public static bool ObserverOnly => OS.GetCmdlineUserArgs().Contains("--beobachter");

    public static float WarmupDays(Simulation sim) => Quick ? 8 : WarmupYears * sim.World.Calendar.DaysPerYear;

    public static Simulation Build(float? warmupDays = null)
    {
        Progress = 0;
        var sim = SimulationSetup.CreateStandard(Size, Size, Seed, TicksPerSecond, demoBuildings: Houses);
        // Vorlauf bis zum Morgen (9 Uhr) des Ankunftstags
        long ticks = (long)(((warmupDays ?? WarmupDays(sim)) + 0.375) * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++)
        {
            sim.Step();
            if (i % 500 == 0) Progress = (float)i / ticks;
        }
        if (!ObserverOnly) SimulationSetup.Arrive(sim);
        Progress = 1;
        return sim;
    }
}
