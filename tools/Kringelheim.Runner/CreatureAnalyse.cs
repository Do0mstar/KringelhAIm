using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Runner;

/// <summary>
/// P0d: Rechenzeit, Aufrufe und Allokationen der inneren Abschnitte des Lebewesen-Systems auf der
/// Standardwelt. Messen nur – die Spiellogik bleibt unverändert (Prüfsummen wie im unveränderten Lauf).
/// </summary>
public static class CreatureAnalyse
{
    /// <summary>Anzeigename und Vorfahr jedes Abschnitts (Vorfahr = enthaltender Abschnitt, für Eigenanteile).</summary>
    private static readonly (string Name, CreaturePart? Parent)[] Parts =
    {
        ("Tick", null),
        ("RebuildIndex", CreaturePart.Tick),
        ("CarcassSpoil", CreaturePart.Tick),
        ("UpdateDrinkable", CreaturePart.Tick),
        ("UpdateBody", CreaturePart.Tick),
        ("ActKept", CreaturePart.Tick),
        ("Decide", CreaturePart.Tick),
        ("Perceive", CreaturePart.Decide),
        ("PerceiveCoverMap", CreaturePart.Perceive),
        ("PerceiveFoodMap", CreaturePart.Perceive),
        ("PerceiveSpiral", CreaturePart.Perceive),
        ("PerceiveSmell", CreaturePart.Perceive),
        ("CoverMapCompute", CreaturePart.PerceiveCoverMap),
        ("FoodMapCompute", CreaturePart.PerceiveFoodMap),
        ("MemoryUpdate", CreaturePart.Decide),
        ("ScoreLoop", CreaturePart.Decide),
        ("BestPlace", CreaturePart.Decide),
        ("Act", CreaturePart.Tick),
        ("Graze", CreaturePart.Act),
        ("Step", CreaturePart.Act),
        ("Converse", CreaturePart.Tick),
        ("Look", CreaturePart.Tick),
        ("Mark", CreaturePart.Tick),
        ("AdvanceStep", CreaturePart.Tick),
        ("DeathCleanup", CreaturePart.Tick),
        ("BirthAdd", CreaturePart.Tick),
    };

    private static readonly (string Key, string Description)[] Counters =
    {
        ("PerceiveCalls", "Wahrnehmungsafrufe"),
        ("PerceiveCells", "Felder in der Sichtspirale"),
        ("PerceiveCreaturesChecked", "Lebewesen-Kontrollen in der Spirale"),
        ("CoverMapCalls", "Deckungskarten-Aufrufe (auch Cache-Treffer)"),
        ("CoverMapRebuilds", "neuberechnete Deckungskarten"),
        ("FoodMapCalls", "Nahrungskarten-Aufrufe (auch Cache-Treffer)"),
        ("FoodMapRebuilds", "neuberechnete Nahrungskarten"),
        ("ScoreCalls", "Handlungsbewertungen (Evaluator.Score)"),
        ("GrazeCalls", "Fressvorgänge"),
        ("GrazePlantChecks", "Pflanzenpopulationen je Fressvorgang geprüft"),
        ("BestFishChecks", "Fischpopulationen je Fischfeld geprüft"),
        ("BestPlaceCalls", "Suchen im Ortsgedächtnis"),
        ("BestPlacePlacesScanned", "Ortseinträge je Suche geprüft"),
        ("UpdateDrinkableRuns", "Neubestimmung der Trinkstellen"),
        ("UpdateDrinkableCells", "Felder je Neubestimmung"),
        ("RebuildIndexAll", "Lebewesen im Feld-Index"),
        ("RebuildIndexTouched", "belegte Felder im Feld-Index"),
        ("TickCreatures", "Lebewesen-Durchläufe"),
        ("ActKeptCalls", "ActKept (gehegte Tiere)"),
        ("ConverseCalls", "Converse (Förmlinge)"),
        ("LookCalls", "Look (Förmlinge)"),
        ("MarkCalls", "Mark (Arten mit Marken)"),
        ("AdvanceStepCalls", "AdvanceStep"),
        ("DeathsRemoved", "entfernte Lebewesen"),
        ("BirthsAdded", "aufgenommene Neugeborene"),
    };

    public static string Run(Dictionary<string, string> o)
    {
        var (width, depth) = Args.Size(o);
        int days = Args.Int(o, "tage", 4);
        ulong seed = (ulong)Args.Int(o, "seed", 1337);
        float scale = o.TryGetValue("population", out var p) ? float.Parse(p, CultureInfo.InvariantCulture) : 1f;
        int requestedThreads = Args.Int(o, "kerne", Environment.ProcessorCount);
        FieldParallel.MaxThreads = requestedThreads;
        int threadLimit = FieldParallel.MaxThreads;
        bool probe = !o.ContainsKey("ohne-probe");
        bool fpDiagnostic = !o.ContainsKey("ohne-feldparallel-diagnose");
        string? rawPath = o.GetValueOrDefault("rohdaten");

        long setupStart = Stopwatch.GetTimestamp();
        var sim = Kringelheim.Sim.SimulationSetup.CreateStandard(width, depth, seed, demoBuildings: true,
            startPopulationScale: scale);
        double setupMs = Stopwatch.GetElapsedTime(setupStart).TotalMilliseconds;

        long warmupTicks = sim.World.Calendar.TicksPerDay;
        long warmupStart = Stopwatch.GetTimestamp();
        for (long i = 0; i < warmupTicks; i++) sim.Step();
        double warmupMs = Stopwatch.GetElapsedTime(warmupStart).TotalMilliseconds;

        long ticks = (long)days * sim.World.Calendar.TicksPerDay;
        ulong checksumAfterWarmup = sim.World.Checksum();
        int populationStart = sim.World.Creatures.All.Count;
        var speciesStart = sim.World.Creatures.All
            .GroupBy(c => c.Species.Id).OrderBy(g => g.Key)
            .Select(g => (Id: g.Key, Count: g.Count())).ToList();
        sim.EnableTimings();

        if (probe) CreatureProbe.Reset();
        CreatureProbe.Enabled = probe;
        if (fpDiagnostic)
        {
            FieldParallel.ClearDiagnostics();
            FieldParallel.DiagnosticMode = true;
        }

        var proc = Process.GetCurrentProcess();
        proc.Refresh();
        long allocStart = GC.GetTotalAllocatedBytes(precise: true);
        int gc0Start = GC.CollectionCount(0), gc1Start = GC.CollectionCount(1), gc2Start = GC.CollectionCount(2);
        long wsStart = proc.WorkingSet64, peakStart = proc.PeakWorkingSet64;

        FieldParallel.DiagnosticRound[]? rounds = null;
        var watch = Stopwatch.StartNew();
        try
        {
            for (long i = 0; i < ticks; i++) sim.Step();
        }
        finally
        {
            watch.Stop();
            if (fpDiagnostic)
            {
                rounds = FieldParallel.DiagnosticRounds();
                FieldParallel.DiagnosticMode = false;
            }
        }
        double elapsedMs = watch.Elapsed.TotalMilliseconds;

        proc.Refresh();
        long allocEnd = GC.GetTotalAllocatedBytes(precise: true);
        int gc0End = GC.CollectionCount(0), gc1End = GC.CollectionCount(1), gc2End = GC.CollectionCount(2);
        long wsEnd = proc.WorkingSet64, peakEnd = proc.PeakWorkingSet64;
        int populationEnd = sim.World.Creatures.All.Count;
        ulong checksumEnd = sim.World.Checksum();
        CreatureProbe.Enabled = false;

        double ms = elapsedMs / ticks;
        var t = sim.SystemTimings!;
        double f = 1000.0 / Stopwatch.Frequency;
        int creatureIdx = -1;
        for (int i = 0; i < sim.Systems.Count; i++)
            if (ReferenceEquals(sim.Systems[i], sim.Creatures)) { creatureIdx = i; break; }
        double creatureMsPerTick = creatureIdx >= 0 ? t[creatureIdx] * f / ticks : 0;
        double systemSum = t.Sum() * f / ticks;

        var sb = new StringBuilder();
        sb.AppendLine($"# Lebewesen-Analyse (P0d): Welt {width}×{depth}, Seed {seed}, {days} Messtage ({ticks} Ticks), {FieldParallel.MaxThreads} Kerne");
        sb.AppendLine();
        sb.AppendLine($"- Startmenge je Art ×{scale:0.##}; Population am Messbeginn: {populationStart}, am Ende: {populationEnd}");
        sb.AppendLine($"- Zeit je Tick: **{ms:0.000} ms**, davon CreatureSystem **{creatureMsPerTick:0.000} ms** ({creatureMsPerTick / ms:P0}); Systemsumme {systemSum:0.000} ms");
        sb.AppendLine($"- Diagnose: Lebewesen-Schleife {(probe ? "an" : "aus")}, Feldparallel-Diagnose {(fpDiagnostic ? "an" : "aus")}; Prüfsummen nach Vorlauf `{checksumAfterWarmup:X16}`, nach Ende `{checksumEnd:X16}`");
        sb.AppendLine();
        sb.AppendLine("## Abschnitte (Zeiten je Aufruf, Anteil an Tick und CreatureSystem)");
        sb.AppendLine();
        sb.AppendLine("| Abschnitt | Aufrufe | ms gesamt | ms/Aufruf | ms je Tick | Anteil Tick | Anteil Creature | max ms | p95 ms (≈) | MB Allokation |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        double tickMs = CreatureProbe.TicksOf(CreaturePart.Tick) * f / ticks;
        foreach (var x in Parts.Select((name, i) => (Part: (CreaturePart)i, Name: name.Name, Parent: name.Parent))
                     .OrderByDescending(x => CreatureProbe.TicksOf(x.Part)))
        {
            CreaturePart part = x.Part;
            string info = x.Name;
            long calls = CreatureProbe.CallsOf(part);
            long totalTicks = CreatureProbe.TicksOf(part);
            double msTotal = totalTicks * f / ticks;
            double avgMs = calls > 0 ? (double)totalTicks * f / calls : 0;
            double maxMs = CreatureProbe.MaxTicksOf(part) * f / 1e6;
            double p95 = CreatureProbe.HistogramPercentileMs(part, 0.95);
            double allocMb = CreatureProbe.AllocOf(part) / 1e6;
            double shareTick = ms > 0 ? msTotal / ms : 0;
            double shareCreature = creatureMsPerTick > 0 ? msTotal / creatureMsPerTick : 0;
            sb.AppendLine($"| {info} | {calls:N0} | {msTotal:0.000} | {avgMs:0.0000} | {msTotal:0.000} | {shareTick:P0} | {shareCreature:P0} | {maxMs:0.000} | {p95:0.000} | {allocMb:0.0} |");
        }
        sb.AppendLine();
        sb.AppendLine("## Zähler");
        sb.AppendLine();
        sb.AppendLine("| Zähler | Wert | je Tick |");
        sb.AppendLine("|---|---|---|");
        foreach (var (key, description) in Counters)
        {
            long value = CreatureProbe.CounterOf((CreatureCounter)Enum.Parse(typeof(CreatureCounter), key));
            sb.AppendLine($"| {key} ({description}) | {value:N0} | {value / (double)ticks:0.0} |");
        }
        if (rounds != null)
        {
            sb.AppendLine();
            sb.AppendLine("## Feldparallel-Abschnitte im Lebewesen-System (Wandzeit inkl. Wartezeit, Rechenzeit je Threadrolle)");
            sb.AppendLine();
            sb.AppendLine("| System/Auftreter | Runden | Wand-ms | Aufrufer-rechnet ms | Helfer-rechnet ms | Warte-ms | Helfer-Anteil | MB Allokation (Aufrufer/Helfer) |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var g in rounds.Where(r => r.SystemName.StartsWith("CreatureSystem", StringComparison.Ordinal))
                         .GroupBy(r => (r.SystemName, r.Operation))
                         .OrderByDescending(x => x.Sum(r => r.WallTicks)))
            {
                long wall = g.Sum(r => r.WallTicks);
                long callerWork = g.Sum(r => r.ThreadIds.Length > 0 && r.WorkTicks != null
                    ? WorkOf(r, r.CallerThreadId) : 0);
                long helperWork = g.Sum(r => r.WorkTicks == null ? 0 : r.ThreadIds.Where(id => id != r.CallerThreadId).Sum(id => WorkOf(r, id)));
                long allocCaller = g.Sum(r => r.AllocBytes == null ? 0 : AllocOf(r, r.CallerThreadId));
                long allocHelper = g.Sum(r => r.AllocBytes == null ? 0 : r.ThreadIds.Where(id => id != r.CallerThreadId).Sum(id => AllocOf(r, id)));
                double wallMs = wall * f / ticks;
                double helperShare = wall > 0 ? (double)helperWork / wall : 0;
                sb.AppendLine($"| {g.Key.Item1}.{g.Key.Item2} | {g.Count():N0} | {wallMs:0.000} | {callerWork * f / ticks:0.000} | {helperWork * f / ticks:0.000} | {(wall - callerWork - helperWork) * f / ticks:0.000} | {helperShare:P0} | {allocCaller / 1e6:0.0} / {allocHelper / 1e6:0.0} |");
            }
        }
        sb.AppendLine();
        sb.AppendLine("Hinweis: Zeitspannen ineinander geschachtelter Abschnitte enthalten sich (z. B. Decide enthält Perceive).");
        sb.AppendLine("Perzentile kommen aus dem groben Zeit-Histogramm (Genauigkeit Faktor 2), die Allokationen stammen vom aufrufenden Thread;");
        sb.AppendLine("Allokationen der Feldparallel-Helfer stehen im Abschnitt „Feldparallel“.");

        if (rawPath != null)
        {
            var raw = new Dictionary<string, object?>
            {
                ["schema"] = "kringelheim.creaturen/1",
                ["timestamp_utc"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                ["config"] = new Dictionary<string, object?>
                {
                    ["mode"] = "creaturen",
                    ["width"] = width,
                    ["depth"] = depth,
                    ["fields"] = (long)width * depth,
                    ["seed"] = seed,
                    ["days"] = days,
                    ["warmup_days"] = 1,
                    ["warmup_ticks"] = warmupTicks,
                    ["ticks"] = ticks,
                    ["thread_limit_requested"] = requestedThreads,
                    ["thread_limit_effective"] = threadLimit,
                    ["population_scale"] = scale,
                    ["probe_enabled"] = probe,
                    ["field_parallel_diagnostic"] = fpDiagnostic,
                    ["os"] = RuntimeInformation.OSDescription,
                    ["framework"] = RuntimeInformation.FrameworkDescription,
                    ["process_architecture"] = RuntimeInformation.ProcessArchitecture.ToString(),
                    ["processor_count"] = Environment.ProcessorCount,
                },
                ["world"] = new Dictionary<string, object?>
                {
                    ["population_start"] = populationStart,
                    ["population_end"] = populationEnd,
                    ["population_by_species_start"] = speciesStart.ToDictionary(s => s.Id, s => (object?)s.Count),
                    ["checksum_after_warmup"] = $"0x{checksumAfterWarmup:X16}",
                    ["checksum_end"] = $"0x{checksumEnd:X16}",
                    ["setup_ms"] = setupMs,
                    ["warmup_ms"] = warmupMs,
                },
                ["measurement"] = new Dictionary<string, object?>
                {
                    ["elapsed_ms"] = elapsedMs,
                    ["ms_per_tick"] = ms,
                    ["measured_ticks"] = ticks,
                    ["creature_system_ms_per_tick"] = creatureMsPerTick,
                    ["system_time_sum_ms_per_tick"] = systemSum,
                    ["allocated_bytes_total"] = allocEnd - allocStart,
                    ["allocated_bytes_per_tick"] = ticks > 0 ? (double)(allocEnd - allocStart) / ticks : 0,
                    ["gc_gen0"] = gc0End - gc0Start,
                    ["gc_gen1"] = gc1End - gc1Start,
                    ["gc_gen2"] = gc2End - gc2Start,
                    ["working_set_start_bytes"] = wsStart,
                    ["working_set_end_bytes"] = wsEnd,
                    ["peak_working_set_bytes"] = peakEnd,
                    ["peak_working_set_at_measurement_start_bytes"] = peakStart,
                },
                ["parts"] = Parts.Select((info, i) =>
                {
                    var part = (CreaturePart)i;
                    long calls = CreatureProbe.CallsOf(part);
                    long totalTicks = CreatureProbe.TicksOf(part);
                    double msTotal = totalTicks * f / ticks;
                    return new Dictionary<string, object?>
                    {
                        ["key"] = info.Name,
                        ["index"] = i,
                        ["parent"] = info.Parent == null ? null : Parts[(int)info.Parent].Name,
                        ["calls"] = calls,
                        ["ms_total"] = msTotal,
                        ["ms_per_call"] = calls > 0 ? (double)totalTicks * f / calls : 0,
                        ["ms_per_tick"] = msTotal,
                        ["share_of_tick_ms"] = ms > 0 ? msTotal / ms : 0,
                        ["share_of_creature_ms"] = creatureMsPerTick > 0 ? msTotal / creatureMsPerTick : 0,
                        ["max_ms"] = CreatureProbe.MaxTicksOf(part) * f / 1e6,
                        ["p50_ms_approx"] = CreatureProbe.HistogramPercentileMs(part, 0.50),
                        ["p95_ms_approx"] = CreatureProbe.HistogramPercentileMs(part, 0.95),
                        ["p99_ms_approx"] = CreatureProbe.HistogramPercentileMs(part, 0.99),
                        ["percentile_method"] = "histogram-upper-bound",
                        ["alloc_bytes_total"] = CreatureProbe.AllocOf(part),
                        ["alloc_bytes_per_call"] = calls > 0 ? (double)CreatureProbe.AllocOf(part) / calls : 0,
                        ["alloc_bytes_per_tick"] = ticks > 0 ? (double)CreatureProbe.AllocOf(part) / ticks : 0,
                    };
                }).ToList(),
                ["counters"] = Counters.ToDictionary(
                    c => c.Key,
                    c => (object?)CreatureProbe.CounterOf((CreatureCounter)Enum.Parse(typeof(CreatureCounter), c.Key))),
                ["field_parallel"] = rounds != null ? FeldparallelAbschnitte(rounds) : null,
            };
            LeistungRohdaten.Write(rawPath, raw);
            Console.Error.WriteLine($"Rohdaten gespeichert: {rawPath}");
        }
        return sb.ToString();
    }

    private static long WorkOf(FieldParallel.DiagnosticRound r, int threadId)
    {
        if (r.WorkTicks == null) return 0;
        int i = Array.IndexOf(r.ThreadIds, threadId);
        return i >= 0 ? r.WorkTicks[i] : 0;
    }

    private static long AllocOf(FieldParallel.DiagnosticRound r, int threadId)
    {
        if (r.AllocBytes == null) return 0;
        int i = Array.IndexOf(r.ThreadIds, threadId);
        return i >= 0 ? r.AllocBytes[i] : 0;
    }

    /// <summary>Fasst die Arbeitsrunden der Feldparallel-Schleifen zusammen (Wandzeit, Rechenzeit je Rolle, Wartezeit, Allokationen).</summary>
    private static Dictionary<string, object?> FeldparallelAbschnitte(FieldParallel.DiagnosticRound[] rounds)
    {
        var loops = rounds.GroupBy(r => (r.SystemName, r.Operation))
            .Select(g =>
            {
                long wall = g.Sum(r => r.WallTicks);
                long callerWork = g.Sum(r => WorkOf(r, r.CallerThreadId));
                long helperWork = g.Sum(r => r.ThreadIds.Where(id => id != r.CallerThreadId).Sum(id => WorkOf(r, id)));
                long callerAlloc = g.Sum(r => AllocOf(r, r.CallerThreadId));
                long helperAlloc = g.Sum(r => r.ThreadIds.Where(id => id != r.CallerThreadId).Sum(id => AllocOf(r, id)));
                int[] participants = g.Select(r => r.ThreadIds.Length).OrderBy(x => x).ToArray();
                double tickMs = 1000.0 / Stopwatch.Frequency;
                return new Dictionary<string, object?>
                {
                    ["system"] = g.Key.SystemName,
                    ["operation"] = g.Key.Operation,
                    ["rounds"] = g.Count(),
                    ["requested_threads_min"] = g.Min(r => r.RequestedThreads),
                    ["requested_threads_max"] = g.Max(r => r.RequestedThreads),
                    ["packages_total"] = g.Sum(r => (long)r.Items),
                    ["participants_per_round_min"] = participants.Length == 0 ? 0 : participants[0],
                    ["participants_per_round_median"] = participants.Length == 0 ? 0 : LeistungRohdaten.MedianOfSorted(participants),
                    ["participants_per_round_max"] = participants.Length == 0 ? 0 : participants[^1],
                    ["wall_ms_total"] = wall * tickMs,
                    ["caller_work_ms_total"] = callerWork * tickMs,
                    ["helper_work_ms_total"] = helperWork * tickMs,
                    ["wait_ms_total"] = (wall - callerWork - helperWork) * tickMs,
                    ["helper_work_share"] = wall > 0 ? (double)helperWork / wall : 0,
                    ["caller_alloc_bytes_total"] = callerAlloc,
                    ["helper_alloc_bytes_total"] = helperAlloc,
                    ["distinct_threads"] = g.SelectMany(r => r.ThreadIds).Distinct().Count(),
                };
            })
            .OrderByDescending(d => (double?)d["wall_ms_total"] ?? 0.0)
            .ToList();
        return new Dictionary<string, object?>
        {
            ["window"] = "measurement ticks only",
            ["note"] = "Wandzeit umfasst die Wartezeit des Aufrufers auf die Helfer; Rechenzeit je Threadrolle getrennt.",
            ["loops"] = loops,
        };
    }
}
