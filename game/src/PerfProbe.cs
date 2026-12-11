using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Leistungsmessung für die Darstellung: "-- --messen=N" lässt das Spiel ohne VSync N Sekunden laufen (nach 3 Sekunden
/// Anlauf), schreibt mittlere Bildrate, langsamstes Prozent, Prozess-/Render-/GPU-Zeit, Draw Calls und Dreiecke als
/// eine Zeile "MESSUNG …" nach stdout und beendet sich. Mit "--tempo=X" (SimulationHost) läuft die Simulation dabei mit Tempo X.
/// </summary>
public partial class PerfProbe : Node
{
    public static float? Seconds => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--messen="))?[9..] is { } s
        && float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null;

    /// <summary>Teuerste Einzelaufrufe je Name (ms), nur während einer Messung; für Ruckler-Suche.</summary>
    private static readonly Dictionary<string, (double Max, double Sum, int Count)> _spans = new();
    public static bool Active { get; private set; }

    /// <summary>Misst einen Abschnitt, wenn gerade gemessen wird; sonst nur der Aufruf.</summary>
    public static void Time(string name, System.Action work)
    {
        if (!Active) { work(); return; }
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        work();
        double ms = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        var (max, sum, count) = _spans.GetValueOrDefault(name);
        _spans[name] = (System.Math.Max(max, ms), sum + ms, count + 1);
    }

    private const double Warmup = 3;
    private double _time;
    private readonly List<double> _frames = new();
    private double _cpu, _gpu, _draws, _prims;

    public override void _Ready()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_time < Warmup) return;
        Active = true;
        var vp = GetViewport().GetViewportRid();
        _frames.Add(delta * 1000);
        
        _cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp) + RenderingServer.GetFrameSetupTimeCpu();
        _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp);
        _draws += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        _prims += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
        if (_time < Warmup + Seconds!.Value) return;

        int n = _frames.Count;
        double avg = _frames.Average();
        var sorted = _frames.OrderByDescending(f => f).ToList();
        double worst1 = sorted.Take(System.Math.Max(1, n / 100)).Average();
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        GD.Print(string.Format(ci,
            "MESSUNG bilder={0} fps={1:0.0} fps_1%={2:0.0} bild_ms={3:0.00} render_cpu_ms={5:0.00} gpu_ms={6:0.00} drawcalls={7:0} dreiecke={8:0}",
            n, 1000 / avg, 1000 / worst1, avg, 0, _cpu / n, _gpu / n, _draws / n, _prims / n));
        foreach (var (name, (max, sum, count)) in _spans.OrderByDescending(s => s.Value.Max))
            GD.Print(string.Format(ci, "MESSUNG-ABSCHNITT {0}: max {1:0.0} ms, mittel {2:0.00} ms, {3}×", name, max, sum / count, count));
        // "-- --messbild=<pfad.png>": Bild vom letzten gemessenen Frame (mit "--fps" samt Bildrate in der Kopfzeile)
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--messbild="))?[11..] is { } png)
            GetViewport().GetTexture().GetImage().SavePng(png);
        GetTree().Quit();
    }
}
