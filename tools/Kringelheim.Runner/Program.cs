using System.Globalization;
using System.Text;
using Kringelheim.Sim.Auswertung;

// Kringelheim ohne Bildschirm.
//   lauf      Langzeitlauf über mehrere Seeds, mit und/oder ohne Zuwanderung, Tabelle je Art
//   leistung  Zeit je Tick und je System auf einer Welt, gemessen gegen das Budget für Tempo x100
//   wasser    Hochwasser je Schicht, Trinkstellen und Jahresregen über mehrere Seeds (--jahre 2 --seeds 1-3)
//   fische    Gewässer nach Tiefe, Fischbestände und Fischotter je Jahreszeit (--jahre 2 --seeds 1-3, ADR 0015)
// Weltgröße: --breite 192 --tiefe 128 (Standard wie im Spiel), --groesse N für eine quadratische Welt
// Beispiele:
//   dotnet run -c Release --project tools/Kringelheim.Runner -- lauf --jahre 20 --seeds 1-5 --zuwanderung beide
//   dotnet run -c Release --project tools/Kringelheim.Runner -- leistung --tage 4   (--kerne N begrenzt die Kerne)
//   --log <ordner> schreibt bei "lauf" je Lauf ein Ereignis-Log (rollende Dateien)

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
var opts = Args.Parse(args);
string mode = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "lauf";
string report = mode switch
{
    "lauf" => Balance(opts),
    "leistung" => Performance(opts),
    "wasser" => Water(opts),
    "fische" => Fish(opts),
    _ => throw new ArgumentException($"Unbekannter Modus '{mode}'. Erlaubt: lauf, leistung, wasser, fische."),
};
Console.WriteLine(report);
if (opts.TryGetValue("ausgabe", out var path))
{
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
    File.WriteAllText(path, report);
    Console.Error.WriteLine($"Bericht gespeichert: {path}");
}

static string Balance(Dictionary<string, string> o)
{
    int years = Args.Int(o, "jahre", 20);
    var (width, depth) = Args.Size(o);
    var seeds = Args.Seeds(o.GetValueOrDefault("seeds", "1-5"));
    var variants = o.GetValueOrDefault("zuwanderung", "beide") switch
    {
        "an" => new[] { true },
        "aus" => new[] { false },
        _ => new[] { true, false },
    };

    string? logDir = o.GetValueOrDefault("log"); // --log <ordner>: Ereignis-Log je Lauf
    var jobs = variants.SelectMany(m => seeds.Select(s => new LongRunOptions(width, depth, s, years, m, LogDirectory: logDir))).ToList();
    var results = new LongRunResult[jobs.Count];
    Console.Error.WriteLine($"{jobs.Count} Läufe à {years} Jahre auf {width}×{depth} …");
    Parallel.For(0, jobs.Count, i =>
    {
        results[i] = LongRun.Run(jobs[i]);
        Console.Error.WriteLine($"  fertig: Seed {jobs[i].Seed}, Zuwanderung {(jobs[i].Migration ? "an" : "aus")}, {results[i].Seconds:0} s");
    });

    var sb = new StringBuilder();
    sb.AppendLine($"# Langzeitlauf: {years} Jahre, Welt {width}×{depth}, Seeds {string.Join(", ", seeds)}");
    sb.AppendLine();
    foreach (bool m in variants)
    {
        var rs = results.Where(r => r.Options.Migration == m).ToList();
        sb.AppendLine($"## Zuwanderung {(m ? "an" : "aus")}");
        sb.AppendLine();
        if (m) sb.AppendLine($"Zuwanderungen insgesamt: {rs.Sum(r => r.Arrivals)} (je Lauf {string.Join(", ", rs.Select(r => r.Arrivals))})");
        sb.AppendLine($"Arten am Ende erhalten: {string.Join(", ", rs.Select(r => $"Seed {r.Options.Seed}: {r.Survivors}/{r.Species.Count}"))}");
        sb.AppendLine();
        sb.AppendLine("| Art | überlebt | Start Ø | Mittel Ø | Min | Max | Ende Ø | ausgestorben (Läufe, erstes Jahr) | Tage bei 0 Ø | häufigste Todesursache |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        var names = rs[0].Species.Select(s => s.Id).ToList();
        foreach (var id in names)
        {
            var sp = rs.Select(r => r.Species.First(s => s.Id == id)).ToList();
            int extinctRuns = sp.Count(s => s.Extinctions > 0);
            var first = sp.Where(s => s.FirstExtinctionYear != null).Select(s => s.FirstExtinctionYear!.Value).DefaultIfEmpty().Min();
            var deaths = sp.SelectMany(s => s.Deaths).GroupBy(d => d.Key).Select(g => (Cause: g.Key, N: g.Sum(x => x.Value)))
                .OrderByDescending(d => d.N).ToList();
            int totalDeaths = deaths.Sum(d => d.N);
            string top = totalDeaths == 0 ? "–" : $"{CauseName(deaths[0].Cause)} {100.0 * deaths[0].N / totalDeaths:0} %";
            sb.AppendLine($"| {sp[0].Name} | {sp.Count(s => s.Survived)}/{sp.Count} | {sp.Average(s => s.Start):0} | {sp.Average(s => s.Mean):0} | " +
                          $"{sp.Min(s => s.Min)} | {sp.Max(s => s.Max)} | {sp.Average(s => s.End):0} | " +
                          $"{(extinctRuns == 0 ? "nie" : $"{extinctRuns}×, ab Jahr {first:0.0}")} | {sp.Average(s => s.DaysExtinct):0} | {top} |");
        }
        sb.AppendLine();
        sb.AppendLine("| Pflanze | Start Ø | Min Ø | Ende Ø | Ende in % vom Start | unter 1 % gefallen (Läufe, erstes Jahr) |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var id in rs[0].Plants.Select(p => p.Id))
        {
            var pl = rs.Select(r => r.Plants.First(p => p.Id == id)).ToList();
            var gone = pl.Where(p => p.GoneYear != null).ToList();
            sb.AppendLine($"| {pl[0].Name} | {pl.Average(p => p.Start):0} | {pl.Average(p => p.Min):0} | {pl.Average(p => p.End):0} | " +
                          $"{100 * pl.Average(p => p.Start == 0 ? 0 : p.End / p.Start):0} % | " +
                          $"{(gone.Count == 0 ? "nie" : $"{gone.Count}×, ab Jahr {gone.Min(p => p.GoneYear)!.Value:0.0}")} |");
        }
        sb.AppendLine();
    }
    return sb.ToString();
}

static string Performance(Dictionary<string, string> o)
{
    var (width, depth) = Args.Size(o);
    int days = Args.Int(o, "tage", 4);
    ulong seed = (ulong)Args.Int(o, "seed", 1337);
    double speed = Args.Int(o, "tempo", 100);
    double budgetShare = 0.6; // Anteil der Bildzeit, den die Simulation höchstens nutzen darf; der Rest gehört der Darstellung
    if (o.TryGetValue("kerne", out var cores)) Kringelheim.Sim.Core.FieldParallel.MaxThreads = int.Parse(cores);

    var sim = Kringelheim.Sim.SimulationSetup.CreateStandard(width, depth, seed, demoBuildings: true);
    long ticks = (long)days * sim.World.Calendar.TicksPerDay;
    // Einen Tag einschwingen (wärmt auch den JIT auf), wie das Spiel mit seinem Vorlauf
    for (long i = 0; i < sim.World.Calendar.TicksPerDay; i++) sim.Step();
    sim.EnableTimings();
    var watch = System.Diagnostics.Stopwatch.StartNew();
    for (long i = 0; i < ticks; i++) sim.Step();
    watch.Stop();
    double ms = watch.Elapsed.TotalMilliseconds / ticks;
    double ticksPerSecond = sim.TicksPerSecond * speed;
    double budget = 1000.0 / ticksPerSecond * budgetShare;

    var sb = new StringBuilder();
    sb.AppendLine($"# Leistung: Welt {width}×{depth}, Seed {seed}, {days} Tage ({ticks} Ticks), {sim.World.Creatures.All.Count} Tiere am Ende, {Kringelheim.Sim.Core.FieldParallel.MaxThreads} Kerne");
    sb.AppendLine();
    sb.AppendLine($"- Zeit je Tick: **{ms:0.000} ms**");
    sb.AppendLine($"- Tempo x{speed:0} braucht {ticksPerSecond:0} Ticks/s. Budget bei {budgetShare:P0} der Bildzeit: **{budget:0.000} ms** je Tick");
    sb.AppendLine($"- Ergebnis: {(ms <= budget ? "im Budget" : $"**{ms / budget:0.0}× über dem Budget**")}, höchstes flüssiges Tempo etwa x{1000.0 * budgetShare / ms / sim.TicksPerSecond:0}");
    sb.AppendLine();
    sb.AppendLine("| System | ms je Tick | Anteil |");
    sb.AppendLine("|---|---|---|");
    double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    var t = sim.SystemTimings!;
    double sum = t.Sum() * f / ticks;
    foreach (var (name, v) in sim.Systems.Select((s, i) => (s.GetType().Name, t[i] * f / ticks)).OrderByDescending(x => x.Item2))
        sb.AppendLine($"| {name} | {v:0.000} | {v / sum:P0} |");
    return sb.ToString();
}

static string Water(Dictionary<string, string> o)
{
    int years = Args.Int(o, "jahre", 2);
    var (width, depth) = Args.Size(o);
    var seeds = Args.Seeds(o.GetValueOrDefault("seeds", "1-3"));
    var results = new FloodReport[seeds.Count];
    Console.Error.WriteLine($"{seeds.Count} Läufe à {years} Jahre auf {width}×{depth} …");
    Parallel.For(0, seeds.Count, k =>
    {
        var sim = Kringelheim.Sim.SimulationSetup.CreateStandard(width, depth, seeds[k], migration: false);
        var hydrology = sim.Systems.OfType<Kringelheim.Sim.Oekosystem.HydrologySystem>().First();
        var survey = new FloodSurvey();
        long ticks = years * sim.World.Calendar.TicksPerYear, perDay = sim.World.Calendar.TicksPerDay;
        for (long i = 1; i <= ticks; i++)
        {
            sim.Step();
            if (i % perDay == 0) survey.Sample(sim.World, hydrology.RainDepth);
        }
        int arrival = Kringelheim.Sim.Dorf.Arrival.ChooseField(sim.World, sim.Creatures!, sim.World.Random.Fork(90));
        results[k] = survey.Report(sim.World, arrival);
        Console.Error.WriteLine($"  fertig: Seed {seeds[k]}");
    });

    var sb = new StringBuilder();
    sb.AppendLine($"# Hochwasser: {years} Jahre, Welt {width}×{depth}, Seeds {string.Join(", ", seeds)}");
    sb.AppendLine();
    sb.AppendLine("Überflutet: mehr als 0,15 Schichthöhen Wasser, einmal am Tag gemessen. Trinkstelle: mehr als 0,01. " +
                  "Bachbetten aus dem Weltbau zählen nicht zu den Schichten.");
    sb.AppendLine();
    sb.AppendLine("| Seed | Regen je Jahr | Schicht 1 (Felder) | Spitze Schicht 1 | Spitze Schicht 2 | Mittel Schicht 1 | " +
                  "mehr als die Hälfte der Tage nass (Schicht 1 / 2) | Trinkstellen Sommer / Jahr | Ankunftsort nass (Feld / Umkreis 2) | Bachbett (Felder) |");
    sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
    foreach (var r in results)
        sb.AppendLine($"| {r.Seed} | {r.RainPerYear * 1000:0} mm | {r.Layer1Fields} | {r.PeakLayer1:P0} | {r.PeakLayer2:P0} | {r.MeanLayer1:P0} | " +
                      $"{r.OftenLayer1:P0} / {r.OftenLayer2:P0} | {r.DrinkableSummer:P1} / {r.DrinkableAll:P1} | {r.ArrivalFlooded:P0} / {r.ArrivalAreaFlooded:P0} | {r.RiverBedFields} |");
    return sb.ToString();
}

static string Fish(Dictionary<string, string> o)
{
    int years = Args.Int(o, "jahre", 2);
    var (width, depth) = Args.Size(o);
    var seeds = Args.Seeds(o.GetValueOrDefault("seeds", "1-3"));
    var rows = new List<string>[seeds.Count];
    Console.Error.WriteLine($"{seeds.Count} Läufe à {years} Jahre auf {width}×{depth} …");
    Parallel.For(0, seeds.Count, k =>
    {
        var sim = Kringelheim.Sim.SimulationSetup.CreateStandard(width, depth, seeds[k], migration: false);
        var w = sim.World;
        var t = w.Terrain;
        var eco = w.Ecology;
        var list = new List<string>();
        long perSeason = w.Calendar.TicksPerDay * w.Calendar.DaysPerYear / 4;
        for (int season = 1; season <= years * 4; season++)
        {
            for (long i = 0; i < perSeason; i++) sim.Step();
            // Gewässer nach Art und Tiefe (Landfelder)
            int streams = 0, stream30 = 0, stream50 = 0, still30 = 0, still50 = 0, sea = 0;
            for (int i = 0; i < t.FieldCount; i++)
            {
                if (t.Layers[i] <= Kringelheim.Sim.Welt.TerrainGrid.WaterLayer) { sea++; continue; }
                float d = eco.WaterDepth[i];
                if (eco.IsStream(i)) { streams++; if (d >= 0.3f) stream30++; if (d >= 0.5f) stream50++; }
                else { if (d >= 0.3f) still30++; if (d >= 0.5f) still50++; }
            }
            string fish = string.Join(" | ", eco.Fish.Select(f => $"{f.Density.Sum():0} ({f.Density.Count(x => x > 0.05f)})"));
            list.Add($"| {seeds[k]} | {w.Date.Year + 1}/{w.Date.Season} | {streams} | {stream30} / {stream50} | {still30} / {still50} | {sea} | {fish} | {w.Creatures.Count("fischotter")} | {w.Creatures.Count("ente")} |");
        }
        rows[k] = list;
        Console.Error.WriteLine($"  fertig: Seed {seeds[k]}");
    });
    var names = Kringelheim.Sim.Oekosystem.FishCatalog.DefaultFish().Select(f => f.Name).ToList();
    var sb = new StringBuilder();
    sb.AppendLine($"# Fische: {years} Jahre, Welt {width}×{depth}, Seeds {string.Join(", ", seeds)}, ohne Zuwanderung");
    sb.AppendLine();
    sb.AppendLine("Bachfelder = Abfluss über 0,5 m je Tag. Tiefe in m (ab 0,3 / ab 0,5). Fische: Summe der Dichte (Felder über 5 %).");
    sb.AppendLine();
    sb.AppendLine($"| Seed | Jahr/Zeit | Bachfelder | Bach tief | stehend tief | Meer | {string.Join(" | ", names)} | Fischotter | Stockenten |");
    sb.AppendLine($"|---|---|---|---|---|---|{string.Concat(names.Select(_ => "---|"))}---|---|");
    foreach (var r in rows) foreach (var line in r) sb.AppendLine(line);
    return sb.ToString();
}

static string CauseName(Kringelheim.Sim.Lebewesen.DeathCause c) => c switch
{
    Kringelheim.Sim.Lebewesen.DeathCause.Hunger => "Hunger",
    Kringelheim.Sim.Lebewesen.DeathCause.Thirst => "Durst",
    Kringelheim.Sim.Lebewesen.DeathCause.Age => "Alter",
    Kringelheim.Sim.Lebewesen.DeathCause.Cold => "Kälte",
    Kringelheim.Sim.Lebewesen.DeathCause.Eaten => "gefressen",
    _ => c.ToString(),
};

static class Args
{
    public static Dictionary<string, string> Parse(string[] args)
    {
        var d = new Dictionary<string, string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--")) continue;
            string key = args[i][2..];
            d[key] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "ja";
        }
        return d;
    }

    public static int Int(Dictionary<string, string> d, string key, int fallback) =>
        d.TryGetValue(key, out var v) ? int.Parse(v, CultureInfo.InvariantCulture) : fallback;

    /// <summary>Weltgröße: --breite/--tiefe (Standard wie im Spiel), --groesse N für quadratisch.</summary>
    public static (int Width, int Depth) Size(Dictionary<string, string> d) =>
        d.ContainsKey("groesse") ? (Int(d, "groesse", 96), Int(d, "groesse", 96)) : (Int(d, "breite", 192), Int(d, "tiefe", 128));

    /// <summary>"1-5" oder "3,7,11".</summary>
    public static List<ulong> Seeds(string s) => s.Contains('-')
        ? Enumerable.Range(int.Parse(s.Split('-')[0]), int.Parse(s.Split('-')[1]) - int.Parse(s.Split('-')[0]) + 1).Select(x => (ulong)x).ToList()
        : s.Split(',').Select(ulong.Parse).ToList();
}
