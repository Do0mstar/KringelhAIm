using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Zeitmessung je Abschnitt des Physikschritts im Baumodus (nur in Abläufen eingeschaltet): wo die Zeit hingeht, wenn
/// gebaut wird oder alles schläft. Mittelwert und 95. Perzentil je Schritt, dazu der ganze Physikschritt (mit Jolt).
/// </summary>
public partial class Observer
{
    private bool _prof;
    private readonly Dictionary<string, List<double>> _profParts = new();
    private readonly List<double> _profOwn = new(), _profFrame = new();
    private long _profAt, _profStart, _profPrevBegin;
    private readonly List<double> _profGap = new();
    private readonly int[] _profGc = new int[3];
    private ulong _profFrames0, _profSteps0;
    private System.TimeSpan _profPause0;
    private readonly Dictionary<string, long> _profBytes = new();
    private long _profBytesAt;

    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    private void ProfBegin()
    {
        if (!_prof) return;
        _profStart = _profAt = Stopwatch.GetTimestamp();
        _profBytesAt = System.GC.GetAllocatedBytesForCurrentThread();
        // Abstand zum letzten Schritt: alles dazwischen (Jolt-Schritt, Bildschritt, Müllsammler, andere Programme)
        if (_profPrevBegin != 0) _profGap.Add(Ms(_profStart - _profPrevBegin));
        _profPrevBegin = _profStart;
        // der ganze letzte Physikschritt (eigener Code, andere Knoten und der Jolt-Schritt)
        // Godots Wert ist der längste Schritt der letzten vollen Sekunde: die erste Sekunde zeigt noch das Bauen
        if (_profGap.Count >= Engine.PhysicsTicksPerSecond)
        _profFrame.Add(Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0);
        if (!_profParts.TryGetValue("jolt aktiv", out var act)) _profParts["jolt aktiv"] = act = new List<double>();
        act.Add(Performance.GetMonitor(Performance.Monitor.Physics3DActiveObjects));
        if (!_profParts.TryGetValue("wach (teile)", out var awake)) _profParts["wach (teile)"] = awake = new List<double>();
        awake.Add(_pieces.Count(p => !Asleep(p) && !p.Body.Freeze));
    }

    private void Prof(string part)
    {
        if (!_prof) return;
        long t = Stopwatch.GetTimestamp();
        if (!_profParts.TryGetValue(part, out var list)) _profParts[part] = list = new List<double>();
        list.Add(Ms(t - _profAt));
        long by = System.GC.GetAllocatedBytesForCurrentThread();
        _profBytes[part] = _profBytes.GetValueOrDefault(part) + by - _profBytesAt;
        _profBytesAt = by;
        _profAt = t;
    }

    private void ProfEnd()
    {
        if (!_prof) return;
        _profOwn.Add(Ms(Stopwatch.GetTimestamp() - _profStart));
    }

    private void ProfReset()
    {
        _profParts.Clear();
        _profOwn.Clear();
        _profFrame.Clear();
        _profGap.Clear();
        _profBytes.Clear();
        _profPrevBegin = 0;
        for (int g = 0; g < 3; g++) _profGc[g] = System.GC.CollectionCount(g);
        _profFrames0 = Engine.GetProcessFrames();
        _profSteps0 = Engine.GetPhysicsFrames();
        _profPause0 = System.GC.GetTotalPauseDuration();
    }

    private static string MeanP95(List<double> v)
    {
        if (v.Count == 0) return "–";
        var s = v.OrderBy(x => x).ToList();
        return $"{v.Average():0.000}/{s[(int)(0.95 * (s.Count - 1))]:0.000}/{s[^1]:0.0}";
    }

    /// <summary>Bericht: je Abschnitt Mittel/95 %/Höchstwert in ms je Schritt.</summary>
    private string ProfReport() =>
$"godot-monitor (höchster schritt je sekunde) {MeanP95(_profFrame)}, abstand der schritte {MeanP95(_profGap)} (über 20 ms: {_profGap.Count(g => g > 20)}), " +
        $"bilder je schritt {(double)(Engine.GetProcessFrames() - _profFrames0) / System.Math.Max(1UL, Engine.GetPhysicsFrames() - _profSteps0):0.0}, " +
        $"müllsammler {System.GC.CollectionCount(0) - _profGc[0]}/{System.GC.CollectionCount(1) - _profGc[1]}/{System.GC.CollectionCount(2) - _profGc[2]} (pausen zusammen {(System.GC.GetTotalPauseDuration() - _profPause0).TotalMilliseconds:0.0} ms), eigener code {MeanP95(_profOwn)}; " +
        string.Join(", ", _profParts.OrderByDescending(kv => kv.Value.Average()).Select(kv => $"{kv.Key} {MeanP95(kv.Value)}")) +
        $"; speicher je schritt: " + string.Join(", ", _profBytes.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value / System.Math.Max(1, _profOwn.Count)} B")) +
        $" (mittel/95 %/max ms, {_profOwn.Count} schritte)";
}
