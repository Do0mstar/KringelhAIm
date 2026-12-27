using System.Text;
using System.Text.Json;
using Kringelheim.Sim.Core;

namespace Kringelheim.Runner;

/// <summary>
/// Maschinenlesbare Rohdaten und Diagnose-Auswertung für den Runner-Modus „leistung“ (P0).
/// Die Markdown-Ausgabe bleibt unverändert; hier stehen dieselben und zusätzliche Größen mit voller
/// Gleitkommagenauigkeit, unabhängig von der deutschen Zahlenformatierung des Textberichts.
/// </summary>
public static class LeistungRohdaten
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static void Write(string path, object data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(data, Options) + "\n", new UTF8Encoding(false));
    }

    public static double[] SortedCopy(double[] values)
    {
        var copy = (double[])values.Clone();
        Array.Sort(copy);
        return copy;
    }

    /// <summary>Median einer aufsteigend sortierten Reihe (gerade Anzahl: Mittel der beiden Mittleren).</summary>
    public static double MedianOfSorted(double[] sorted) => sorted.Length == 0
        ? 0
        : sorted.Length % 2 == 1
            ? sorted[sorted.Length / 2]
            : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2.0;

    public static double MedianOfSorted(int[] sorted) => sorted.Length == 0
        ? 0
        : sorted.Length % 2 == 1
            ? sorted[sorted.Length / 2]
            : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2.0;

    /// <summary>Perzentil nach Nearest-Rank: kleinster Wert, der mindestens <paramref name="p"/> der Stichprobe abdeckt.</summary>
    public static double PercentileNearestRank(double[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        int rank = (int)Math.Ceiling(p * sorted.Length);
        return sorted[Math.Clamp(rank - 1, 0, sorted.Length - 1)];
    }

    /// <summary>Kennzahlen der einzelnen Tickzeiten aus dem Diagnoselauf (nur Messsticks).</summary>
    public static Dictionary<string, object?> TickZeiten(double[] tickMs)
    {
        var sorted = SortedCopy(tickMs);
        double sum = 0;
        foreach (double v in tickMs) sum += v;
        return new Dictionary<string, object?>
        {
            ["samples"] = tickMs.Length,
            ["mean"] = tickMs.Length == 0 ? 0 : sum / tickMs.Length,
            ["min"] = sorted.Length == 0 ? 0 : sorted[0],
            ["median"] = MedianOfSorted(sorted),
            ["p95"] = PercentileNearestRank(sorted, 0.95),
            ["p99"] = PercentileNearestRank(sorted, 0.99),
            ["max"] = sorted.Length == 0 ? 0 : sorted[^1],
            ["percentile_method"] = "nearest-rank",
            ["unit"] = "ms",
        };
    }

    private sealed class LoopStat
    {
        public string System = "";
        public string Operation = "";
        public int Rounds;
        public int RequestedMin = int.MaxValue, RequestedMax;
        public readonly List<int> PackagesPerRound = new();
        public readonly List<int> ParticipantsPerRound = new();
        public long PackagesTotal, CallerPackages, HelperPackages;
        public readonly Dictionary<int, ThreadStat> Threads = new();

        public sealed class ThreadStat
        {
            public int Packages;
            public int Rounds;
            public bool Caller;
        }
    }

    /// <summary>
    /// Fasst die Arbeitsrunden aus <see cref="FieldParallel.DiagnosticRounds"/> je System und Aufrufer zusammen.
    /// Ein Arbeitspaket ist ein Stück einer Feldschleife (<c>For</c>) oder ein Index einer <c>ForEach</c>-Runde;
    /// der rufende Thread wird getrennt von den Helfern gezählt. Die Thread-IDs belegen Beteiligung, nicht
    /// gleichzeitige Auslastung.
    /// </summary>
    public static Dictionary<string, object?> Beteiligung(FieldParallel.DiagnosticRound[] rounds)
    {
        var loops = new Dictionary<(string System, string Operation), LoopStat>();
        foreach (var r in rounds)
        {
            string system = string.IsNullOrEmpty(r.SystemName) ? "Unbekannt" : r.SystemName;
            var key = (system, r.Operation ?? "");
            if (!loops.TryGetValue(key, out var stat))
            {
                stat = new LoopStat { System = system, Operation = key.Item2 };
                loops.Add(key, stat);
            }

            stat.Rounds++;
            stat.RequestedMin = Math.Min(stat.RequestedMin, r.RequestedThreads);
            stat.RequestedMax = Math.Max(stat.RequestedMax, r.RequestedThreads);
            int packages = r.Items;
            stat.PackagesTotal += packages;
            stat.PackagesPerRound.Add(packages);
            stat.ParticipantsPerRound.Add(r.ThreadIds.Length);

            var counts = r.ItemCounts ?? new int[r.ThreadIds.Length];
            for (int i = 0; i < r.ThreadIds.Length; i++)
            {
                int id = r.ThreadIds[i];
                int work = i < counts.Length ? counts[i] : 0;
                if (!stat.Threads.TryGetValue(id, out var thread))
                {
                    thread = new LoopStat.ThreadStat { Caller = id == r.CallerThreadId };
                    stat.Threads.Add(id, thread);
                }
                thread.Packages += work;
                thread.Rounds++;
                if (id == r.CallerThreadId) stat.CallerPackages += work;
                else stat.HelperPackages += work;
            }
        }

        long callerTotal = 0, helperTotal = 0, packagesTotal = 0;
        var allThreads = new HashSet<int>();
        var loopList = new List<Dictionary<string, object?>>();
        foreach (var stat in loops.Values
                     .OrderByDescending(s => s.PackagesTotal)
                     .ThenBy(s => s.System, StringComparer.Ordinal)
                     .ThenBy(s => s.Operation, StringComparer.Ordinal))
        {
            callerTotal += stat.CallerPackages;
            helperTotal += stat.HelperPackages;
            packagesTotal += stat.PackagesTotal;
            foreach (int id in stat.Threads.Keys) allThreads.Add(id);

            int[] packages = stat.PackagesPerRound.OrderBy(x => x).ToArray();
            int[] participants = stat.ParticipantsPerRound.OrderBy(x => x).ToArray();
            var histogram = new SortedDictionary<int, int>();
            foreach (int p in participants)
            {
                histogram[p] = histogram.TryGetValue(p, out int n) ? n + 1 : 1;
            }

            var threads = stat.Threads
                .OrderBy(kv => kv.Key)
                .Select(kv => new Dictionary<string, object?>
                {
                    ["id"] = kv.Key,
                    ["role"] = kv.Value.Caller ? "caller" : "helper",
                    ["packages"] = kv.Value.Packages,
                    ["rounds"] = kv.Value.Rounds,
                })
                .ToList();

            loopList.Add(new Dictionary<string, object?>
            {
                ["system"] = stat.System,
                ["operation"] = stat.Operation,
                ["rounds"] = stat.Rounds,
                ["requested_threads_min"] = stat.RequestedMin,
                ["requested_threads_max"] = stat.RequestedMax,
                ["packages_total"] = stat.PackagesTotal,
                ["packages_per_round"] = new Dictionary<string, object?>
                {
                    ["min"] = packages[0],
                    ["median"] = MedianOfSorted(packages),
                    ["max"] = packages[^1],
                },
                ["participants_per_round"] = new Dictionary<string, object?>
                {
                    ["min"] = participants[0],
                    ["median"] = MedianOfSorted(participants),
                    ["max"] = participants[^1],
                    ["histogram"] = histogram.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value),
                },
                ["caller_packages"] = stat.CallerPackages,
                ["helper_packages"] = stat.HelperPackages,
                ["distinct_threads"] = stat.Threads.Count,
                ["threads"] = threads,
            });
        }

        return new Dictionary<string, object?>
        {
            ["window"] = "measurement ticks only",
            ["note"] = "Thread-IDs belegen Beteiligung, nicht gleichzeitige Auslastung.",
            ["unit"] = "Ein Arbeitspaket ist ein Stück einer For- oder ein Index einer ForEach-Runde.",
            ["rounds_total"] = rounds.Length,
            ["packages_total"] = packagesTotal,
            ["caller_packages_total"] = callerTotal,
            ["helper_packages_total"] = helperTotal,
            ["distinct_threads_total"] = allThreads.Count,
            ["loops"] = loopList,
        };
    }
}
