using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Kringelheim.Runner;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

// Kringelheim ohne Bildschirm.
//   lauf      Langzeitlauf über mehrere Seeds, mit und/oder ohne Zuwanderung, Tabelle je Art
//   leistung  Zeit je Tick und je System auf einer Welt, gemessen gegen das Budget für Tempo x100
//   creaturen P0d: innere Abschnitte des Lebewesen-Systems einzeln messen (Zeit, Aufrufe, Allokationen,
//             Feldparallel-Abschnitte); --population <faktor> staffelt die Startmenge, --ohne-probe schaltet die
//             Schleifen-Diagnose ab (Vergleichslauf ohne Messaufwand)
//   wasser    Hochwasser je Schicht, Trinkstellen und Jahresregen über mehrere Seeds (--jahre 2 --seeds 1-3)
//   fische    Gewässer nach Tiefe, Fischbestände und Fischotter je Jahreszeit (--jahre 2 --seeds 1-3, ADR 0015)
//   teststand Funktionstests der Tier-Mechanik in einer kleinen festen Welt, Dauer Sekunden (--wiederholungen 20)
//   lichtung  Teststand „Lichtung“ (M1): Förmlinge sammeln Äste und Feldsteine ins Lager, je Seed zweimal (bitgleich?) (--tage 3 --seeds 1-3)
//   gespraeche  Runde am Feuer über viele Tage: wie oft und wie gut sie reden, wer wen am Ende mag (--tage 60 --seeds 1-4)
//   runde     Teststand „Runde am Feuer“: wer sitzt wo, wohin schauen sie, was zeigen die Blasen, je Seed zweimal (bitgleich?) (--stunden 5 --seeds 1-3)
//   jaeger    Zähler je Jägerart und Jahreszeit: sehen, verfolgen, fangen, satt werden (--jahre 2 --seeds 1-3, ohne Zuwanderung)
//   jagdbefund Warum eine Jägerart nicht satt wird: Entscheidungen mit Beute in Sicht, Verfolgungen, Zugriffe, Energie,
//             Tagesgang (--art eule --jahre 2 --seeds 1-3, ohne Zuwanderung)
//   fluchtbefund Flucht der Beutetiere: Gründe, Schritte, Müdigkeit, Deckung, Ducken, Wachsamkeit, Gefahrenorte, Marken
//             (--jahre 2 --seeds 1-3, ohne Zuwanderung)
//   durst     Wasser in der Landschaft, Wissen und Verhalten durstiger Tiere, Lage beim Durst-Tod (--jahre 2 --seeds 1-3, ohne Zuwanderung)
//   startwelt rechnet die Startwelt des Spiels (Seed 1337, zwei Jahre Vorlauf) und schreibt sie als Datei (--datei game/startwelt.bin)
//   referenz  fester Referenzlauf (lauf 5 Jahre, teststand, jaeger 2 Jahre, je Seeds 1-3) ins Archiv docs/messungen/referenz;
//             ohne Optionen, nach jeder größeren Änderung der Mechanik laufen lassen (siehe README dort)
//   vergleich zwei Archiv-CSVs nebeneinander, absolute Zahlen und Raten je 1.000 Tiertage (--vorher <…-arten.csv> --nachher <…-arten.csv>)
//   fehlerprobe löst absichtlich einen Fehler in einer parallelen Feldschleife aus (Abnahme Workerpool)
// Weltgröße: --breite 192 --tiefe 128 (Standard wie im Spiel), --groesse N für eine quadratische Welt
// Beispiele:
//   dotnet run -c Release --project tools/Kringelheim.Runner -- lauf --jahre 20 --seeds 1-5 --zuwanderung beide
//   dotnet run -c Release --project tools/Kringelheim.Runner -- leistung --tage 4   (--kerne N begrenzt die Kerne;
//              --rohdaten <datei.json> schreibt maschinenlesbare Rohdaten, --diagnose ergänzt Tickzeiten und Thread-Beteiligung)
//   --log <ordner> schreibt bei "lauf" je Lauf ein Ereignis-Log (rollende Dateien)

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
try
{
    var opts = Args.Parse(args);
    string mode = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "lauf";
    string report = mode switch
    {
        "lauf" => Balance(opts),
        "leistung" => Performance(opts),
        "creaturen" => CreatureAnalyse.Run(opts),
        "wasser" => Water(opts),
        "fische" => Fish(opts),
        "teststand" => HunterReports.Bench(Args.Int(opts, "wiederholungen", 20)),
        "lichtung" => Clearing(opts),
        "feuerstelle" => Fireplace(opts),
        "runde" => FireRound(opts),
        "beziehungen" => Bonds(opts),
        "gespraeche" => Talks(opts),
        "jaeger" => Hunters(opts),
        "jagdbefund" => HuntFindings(opts),
        "fluchtbefund" => FlightFindings(opts),
        "durst" => ThirstReport.Run(Args.Size(opts).Width, Args.Size(opts).Depth, Args.Seeds(opts.GetValueOrDefault("seeds", "1-3")), Args.Int(opts, "jahre", 2)),
        "toepfern" => Pottery(opts),
        "startwelt" => WriteStartWorld(opts),
        "referenz" => ReferenceArchive.Run(),
        "vergleich" => RateComparison.Run(opts),
        "fehlerprobe" => FaultProbe(),
        _ => throw new ArgumentException($"Unbekannter Modus '{mode}'. Erlaubt: lauf, leistung, wasser, fische, teststand, lichtung, feuerstelle, runde, beziehungen, gespraeche, jaeger, jagdbefund, fluchtbefund, durst, toepfern, startwelt, referenz, vergleich, fehlerprobe."),
    };
    Console.WriteLine(report);
    if (opts.TryGetValue("ausgabe", out var path))
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, report);
        Console.Error.WriteLine($"Bericht gespeichert: {path}");
    }
}
catch (FieldParallelException e)
{
    // Kontrollierte Ausgabe statt Prozessabbruch aus einem Hintergrundthread.
    Console.Error.WriteLine($"FEHLER: {e.Message}");
    if (e.InnerException?.StackTrace is { } stack) Console.Error.WriteLine(stack);
    Environment.ExitCode = 1;
}
catch (Exception e)
{
    Console.Error.WriteLine($"FEHLER: {e}");
    Environment.ExitCode = 1;
}

static string FaultProbe()
{
    var sim = new Simulation(new World(8, 8, 1));
    sim.Add(new FehlerSystem());
    sim.Step();
    return "Fehlerprobe: unerwartet kein Fehler ausgelöst.";
}

static string Bonds(Dictionary<string, string> o)
{
    int days = Args.Int(o, "tage", 60), runs = Args.Int(o, "laeufe", 200);
    var sb = new StringBuilder();
    sb.AppendLine($"Rechenprobe Beziehungsstern, {days} Tage, {runs} Durchläufe; Anteile an allen Richtungen");
    sb.AppendLine("Förmlinge | Zuneigung ab 60 | unter 15 | mit Groll | Zuneigung | Verbundenheit | Vertrauen (Mittel)");
    foreach (int people in new[] { 5, 12, 30 })
    {
        var r = Enumerable.Range(1, runs).AsParallel().Select(s => BeziehungsProbe.Run((ulong)s, people, days)).ToList();
        sb.AppendLine($"{people} | {r.Average(x => x.Friends):P0} | {r.Average(x => x.Dislikes):P0} | {r.Average(x => x.Grudges):P0} | {r.Average(x => x.Affection):0} | {r.Average(x => x.Attachment):0} | {r.Average(x => x.Trust):0}");
    }
    return sb.ToString();
}

static string Talks(Dictionary<string, string> o)
{
    int days = Args.Int(o, "tage", 60);
    var sb = new StringBuilder();
    sb.AppendLine($"Gespräche in der Runde am Feuer, {days} Tage; Anteile an allen Richtungen");
    sb.AppendLine("Förmlinge | Seed | leben | Gespräche je Kopf und Tag | gut | danebengegangen | Zuneigung ab 60 | unter 15 | kennen sich nicht | Zuneigung (Mittel) | Freundschaften in der Chronik");
    foreach (int people in new[] { 5, 12 })
        foreach (var (seed, r) in Args.Seeds(o.GetValueOrDefault("seeds", "1-4")).AsParallel().AsOrdered().Select(s => (s, Gespraeche.Run((ulong)s, people, days))))
            sb.AppendLine($"{people} | {seed} | {r.Alive} | {r.PerDay:0.0} | {r.Good:P0} | {r.Awkward:P0} | {r.Friends:P0} | {r.Dislikes:P0} | {r.Unknown:P0} | {r.Affection:0} | {r.Announced}");
    return sb.ToString();
}

static string FireRound(Dictionary<string, string> o)
{
    int hours = Args.Int(o, "stunden", 5);
    var sb = new StringBuilder();
    sb.AppendLine($"Runde am Feuer, {hours} Stunden ab {Runde.StartHour:0} Uhr; Anteile an der Sitzzeit");
    sb.AppendLine("Seed | höchstens gleichzeitig | Sitzzeit je Kopf (h) | Feuer | Person | Traum | geradeaus | mit Blase | zu spät bemerkt | 2. Lauf gleich");
    foreach (ulong seed in Args.Seeds(o.GetValueOrDefault("seeds", "1-3")))
    {
        (string Row, ulong Sum) One()
        {
            var (sim, _) = Runde.Create(seed);
            var w = sim.World;
            var gaze = new int[4];
            int most = 0, seated = 0, pictures = 0, late = 0;
            var asked = new HashSet<int>();
            for (long i = (long)(hours / 24f * w.Calendar.TicksPerDay); i > 0; i--)
            {
                sim.Step();
                int now = 0;
                foreach (var m in w.Village.Members)
                {
                    bool wonders = m.Picture is { Sign: Kringelheim.Sim.Dorf.Sign.Question };
                    if (wonders ? asked.Add(m.Id) : asked.Remove(m.Id) && false) late++;
                    if (m.Seat < 0) continue;
                    now++; seated++; gaze[(int)m.Gaze.Kind]++;
                    if (m.Picture != null) pictures++;
                }
                most = Math.Max(most, now);
            }
            string Share(int n) => $"{100f * n / Math.Max(1, seated):0} %";
            return ($"{seed} | {most} | {seated * 24f / w.Calendar.TicksPerDay / Runde.Standard.Count:0.0} | {Share(gaze[1])} | {Share(gaze[2])} | {Share(gaze[3])} | {Share(gaze[0])} | {Share(pictures)} | {late}", Lichtung.Checksum(w));
        }
        var a = One();
        var b = One();
        sb.AppendLine($"{a.Row} | {(a == b ? "ja" : "NEIN")}");
    }
    return sb.ToString();
}

static string WriteStartWorld(Dictionary<string, string> o)
{
    string path = o.GetValueOrDefault("datei", "game/startwelt.bin");
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var sim = Kringelheim.Sim.StartWorld.Write(path);
    double computed = watch.Elapsed.TotalSeconds;
    // Gleich wieder laden: Eine unbrauchbare Datei soll hier auffallen und nicht erst beim Spieler
    watch.Restart();
    var loaded = Kringelheim.Sim.StartWorld.Create();
    using (var file = File.OpenRead(path)) Kringelheim.Sim.Core.WorldSnapshot.Load(loaded, file);
    if (loaded.World.Checksum() != sim.World.Checksum()) throw new InvalidOperationException("Geladene Startwelt weicht ab.");
    return $"Startwelt {path}: Tick {sim.World.Tick}, {sim.World.Creatures.All.Count} Tiere, {new FileInfo(path).Length / 1e6:0.0} MB; " +
           $"gerechnet in {computed:0} s, geladen in {watch.Elapsed.TotalSeconds:0.0} s, Prüfsumme {sim.World.Checksum():X16}";
}

static string Clearing(Dictionary<string, string> o)
{
    int days = Args.Int(o, "tage", 3);
    var sb = new StringBuilder();
    sb.AppendLine($"Teststand „Lichtung“, {days} Tage, Sammelziel {Lichtung.BranchTarget:0} Äste und {Lichtung.StoneTarget:0} Feldsteine");
    sb.AppendLine("Seed | Äste Lager | Feldsteine Lager | Beeren Lager | Äste draußen | Feldsteine draußen | Förmlinge | Gehölz vorher → nachher | Prüfsumme | 2. Lauf gleich");
    foreach (ulong seed in Args.Seeds(o.GetValueOrDefault("seeds", "1-3")))
    {
        var a = Lichtung.Run(seed, days);
        var b = Lichtung.Run(seed, days);
        sb.AppendLine($"{seed} | {a.StoredOf("aeste"):0.#} | {a.StoredOf("feldstein"):0.#} | {a.StoredOf("beeren"):0.#} | {a.LooseOf("aeste"):0.#} | {a.LooseOf("feldstein"):0.#} | " +
                      $"{a.Alive} | {a.CanopyBefore:0.00} → {a.CanopyAfter:0.00} | {a.Checksum:X16} | {(a.Checksum == b.Checksum ? "ja" : "NEIN")}");
    }
    return sb.ToString();
}

/// <summary>M1 Schritt 3/4: Lichtung mit Beispiel-Feuerstelle; wann ist sie gebaut, brennt das Feuer und wann geht es aus, und ist der Lauf bitgleich?</summary>
static string Fireplace(Dictionary<string, string> o)
{
    int days = Args.Int(o, "tage", 3);
    var sb = new StringBuilder();
    sb.AppendLine($"Teststand „Lichtung“ mit Feuerstelle (8 Feldsteine, 19 Äste), bis {days} Tage; ohne Nachlegen brennt das Feuer gut 6 Stunden, glüht 2 Stunden und geht aus");
    sb.AppendLine("Seed | Blöcke gebaut | fertig nach Stunden | Feuer am Ende | erloschen nach Stunden | Prüfsumme | 2. Lauf gleich");
    foreach (ulong seed in Args.Seeds(o.GetValueOrDefault("seeds", "1-3")))
    {
        (int Built, int Count, double BuiltHours, string Feuer, double OutHours, ulong Sum) Run()
        {
            var sim = Lichtung.Create(seed);
            var w = sim.World;
            var plot = Lichtung.PlanFireplace(w)!;
            var fire = sim.Systems.OfType<FireSystem>().First();
            long ticks = (long)(days * w.Calendar.TicksPerDay);
            double builtHours = double.NaN, outHours = double.NaN;
            bool wasLit = false;
            for (long i = 0; i < ticks; i++)
            {
                sim.Step();
                if (double.IsNaN(builtHours) && plot.Complete) builtHours = 24.0 * w.Tick / w.Calendar.TicksPerDay;
                var f = fire.FireOf(plot.Id);
                if (f is { Lit: false } && wasLit && double.IsNaN(outHours)) outHours = 24.0 * w.Tick / w.Calendar.TicksPerDay;
                wasLit = f?.Lit ?? false;
            }
            var last = fire.FireOf(plot.Id);
            string feuer = last == null ? "kein Feuer"
                : last.Lit ? $"brennt, Brennstoff {last.Fuel:0.0}"
                : last.Glow ? "Glut" : "erloschen";
            ulong sum = Lichtung.Checksum(w) ^ (ulong)plot.Shapes.Count(s => s.Built) * 0x9E3779B97F4A7C15UL;
            return (plot.Shapes.Count(s => s.Built), plot.Shapes.Count, builtHours, feuer, outHours, sum);
        }
        var a = Run();
        var b = Run();
        sb.AppendLine($"{seed} | {a.Built}/{a.Count} | {(double.IsNaN(a.BuiltHours) ? "nicht fertig" : a.BuiltHours.ToString("0.0"))} | {a.Feuer} | " +
                      $"{(double.IsNaN(a.OutHours) ? "-" : a.OutHours.ToString("0.0"))} | {a.Sum:X16} | {(a.Sum == b.Sum ? "ja" : "NEIN")}");
    }
    return sb.ToString();
}

static string Hunters(Dictionary<string, string> o)
{
    var (width, depth) = Args.Size(o);
    return HunterReports.Survey(width, depth, Args.Seeds(o.GetValueOrDefault("seeds", "1-3")), Args.Int(o, "jahre", 2));
}

static string HuntFindings(Dictionary<string, string> o)
{
    var (width, depth) = Args.Size(o);
    var seeds = Args.Seeds(o.GetValueOrDefault("seeds", "1-3"));
    int years = Args.Int(o, "jahre", 2);
    string species = o.GetValueOrDefault("art", "eule");
    var results = new (ulong, HuntDiagnosis.Result)[seeds.Count];
    Parallel.For(0, seeds.Count, i => results[i] = (seeds[i], HuntDiagnosis.Run(width, depth, seeds[i], years, species)));
    return HuntDiagnosis.Report(species, results, width, depth, years);
}

static string FlightFindings(Dictionary<string, string> o)
{
    var (width, depth) = Args.Size(o);
    var seeds = Args.Seeds(o.GetValueOrDefault("seeds", "1-3"));
    int years = Args.Int(o, "jahre", 2);
    var results = new (ulong, FlightDiagnosis.Result)[seeds.Count];
    Parallel.For(0, seeds.Count, i => results[i] = (seeds[i], FlightDiagnosis.Run(width, depth, seeds[i], years)));
    return FlightDiagnosis.Report(results, width, depth, years);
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
    var results = BalanceReport.Run(variants.SelectMany(m => seeds.Select(s => new LongRunOptions(width, depth, s, years, m, LogDirectory: logDir))).ToList());
    return BalanceReport.Format(results);
}

static string Performance(Dictionary<string, string> o)
{
    var (width, depth) = Args.Size(o);
    int days = Args.Int(o, "tage", 4);
    ulong seed = (ulong)Args.Int(o, "seed", 1337);
    double speed = Args.Int(o, "tempo", 100);
    double budgetShare = 0.6; // Anteil der Bildzeit, den die Simulation höchstens nutzen darf; der Rest gehört der Darstellung
    bool diagnostic = o.ContainsKey("diagnose");
    string? rawPath = o.GetValueOrDefault("rohdaten");
    if (rawPath == "ja") throw new ArgumentException("--rohdaten braucht einen Dateipfad.");
    if (rawPath == null && o.TryGetValue("ausgabe", out var reportPath) && reportPath.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        rawPath = Path.ChangeExtension(reportPath, ".json");
    int requestedThreads = Args.Int(o, "kerne", Environment.ProcessorCount);
    FieldParallel.MaxThreads = requestedThreads;
    int threadLimit = FieldParallel.MaxThreads;

    long setupStart = Stopwatch.GetTimestamp();
    var sim = Kringelheim.Sim.SimulationSetup.CreateStandard(width, depth, seed, demoBuildings: true);
    bool snapshot = o.ContainsKey("snapshot"); // P1a: Wahrnehmung zu Tickbeginn parallel vorausberechnen
    if (snapshot) sim.Creatures!.SnapshotPerception = true;
    double setupMs = Stopwatch.GetElapsedTime(setupStart).TotalMilliseconds;
    var proc = Process.GetCurrentProcess();
    proc.Refresh();
    long peakAfterSetup = proc.PeakWorkingSet64;

    long warmupTicks = sim.World.Calendar.TicksPerDay;
    long warmupStart = Stopwatch.GetTimestamp();
    // Einen Tag einschwingen (wärmt auch den JIT auf), wie das Spiel mit seinem Vorlauf
    for (long i = 0; i < warmupTicks; i++) sim.Step();
    double warmupMs = Stopwatch.GetElapsedTime(warmupStart).TotalMilliseconds;
    proc.Refresh();
    long peakAfterWarmup = proc.PeakWorkingSet64;

    long ticks = (long)days * sim.World.Calendar.TicksPerDay;
    // Weltzustand an den Grenzen der Messung; Prüfsummen und Speicherabfragen liegen außerhalb der Tickzeit.
    ulong checksumAfterWarmup = sim.World.Checksum();
    int populationStart = sim.World.Creatures.All.Count;
    sim.EnableTimings();
    // Messspeicher vorab reservieren, damit die Tickzeitmessung im Diagnoselauf nicht dafür allokiert.
    long[]? tickStamps = diagnostic ? new long[ticks + 1] : null;
    if (diagnostic)
    {
        FieldParallel.ClearDiagnostics();
        FieldParallel.DiagnosticMode = true;
    }

    proc.Refresh();
    long allocStart = GC.GetTotalAllocatedBytes(precise: true);
    int gc0Start = GC.CollectionCount(0), gc1Start = GC.CollectionCount(1), gc2Start = GC.CollectionCount(2);
    long heapStart = GC.GetTotalMemory(false);
    long wsStart = proc.WorkingSet64, peakStart = proc.PeakWorkingSet64;

    FieldParallel.DiagnosticRound[]? rounds = null;
    var watch = Stopwatch.StartNew();
    if (tickStamps != null) tickStamps[0] = Stopwatch.GetTimestamp();
    try
    {
        for (long i = 0; i < ticks; i++)
        {
            sim.Step();
            if (tickStamps != null) tickStamps[i + 1] = Stopwatch.GetTimestamp();
        }
    }
    finally
    {
        watch.Stop();
        if (diagnostic)
        {
            rounds = FieldParallel.DiagnosticRounds();
            FieldParallel.DiagnosticMode = false;
        }
    }
    double elapsedMs = watch.Elapsed.TotalMilliseconds;

    proc.Refresh();
    long allocEnd = GC.GetTotalAllocatedBytes(precise: true);
    int gc0End = GC.CollectionCount(0), gc1End = GC.CollectionCount(1), gc2End = GC.CollectionCount(2);
    long heapEnd = GC.GetTotalMemory(false);
    long wsEnd = proc.WorkingSet64, peakEnd = proc.PeakWorkingSet64;
    int populationEnd = sim.World.Creatures.All.Count;
    ulong checksumEnd = sim.World.Checksum();

    double ms = elapsedMs / ticks;
    double ticksPerSecond = sim.TicksPerSecond * speed;
    double budget = 1000.0 / ticksPerSecond * budgetShare;

    var sb = new StringBuilder();
    sb.AppendLine($"# Leistung: Welt {width}×{depth}, Seed {seed}, {days} Tage ({ticks} Ticks), {sim.World.Creatures.All.Count} Tiere am Ende, {FieldParallel.MaxThreads} Kerne, Wahrnehmung {(snapshot ? "Snapshot (parallel)" : "seriell")}");
    sb.AppendLine();
    sb.AppendLine($"- Zeit je Tick: **{ms:0.000} ms**");
    sb.AppendLine($"- Tempo x{speed:0} braucht {ticksPerSecond:0} Ticks/s. Budget bei {budgetShare:P0} der Bildzeit: **{budget:0.000} ms** je Tick");
    sb.AppendLine($"- Ergebnis: {(ms <= budget ? "im Budget" : $"**{ms / budget:0.0}× über dem Budget**")}, höchstes flüssiges Tempo etwa x{1000.0 * budgetShare / ms / sim.TicksPerSecond:0}");
    sb.AppendLine();
    sb.AppendLine("| System | ms je Tick | Anteil |");
    sb.AppendLine("|---|---|---|");
    double f = 1000.0 / Stopwatch.Frequency;
    var t = sim.SystemTimings!;
    double sum = t.Sum() * f / ticks;
    var systems = sim.Systems.Select((s, i) => (Name: s.GetType().Name, Ms: t[i] * f / ticks))
        .OrderByDescending(x => x.Ms).ToList();
    foreach (var (name, v) in systems)
        sb.AppendLine($"| {name} | {v:0.000} | {v / sum:P0} |");

    if (rawPath != null)
    {
        double[]? tickMs = null;
        if (tickStamps != null)
        {
            tickMs = new double[ticks];
            for (long i = 0; i < ticks; i++)
                tickMs[i] = (tickStamps[i + 1] - tickStamps[i]) * 1000.0 / Stopwatch.Frequency;
        }

        var raw = new Dictionary<string, object?>
        {
            ["schema"] = "kringelheim.leistung/1",
            ["timestamp_utc"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            ["config"] = new Dictionary<string, object?>
            {
                ["mode"] = "leistung",
                ["width"] = width,
                ["depth"] = depth,
                ["fields"] = (long)width * depth,
                ["seed"] = seed,
                ["days"] = days,
                ["warmup_days"] = 1,
                ["warmup_ticks"] = warmupTicks,
                ["ticks"] = ticks,
                ["speed"] = speed,
                ["budget_share"] = budgetShare,
                ["budget_ms_per_tick"] = budget,
                ["ticks_per_second_needed"] = ticksPerSecond,
                ["thread_limit_requested"] = requestedThreads,
                ["thread_limit_effective"] = threadLimit,
                ["diagnostic"] = diagnostic,
                ["snapshot_perception"] = snapshot,
                ["os"] = RuntimeInformation.OSDescription,
                ["framework"] = RuntimeInformation.FrameworkDescription,
                ["process_architecture"] = RuntimeInformation.ProcessArchitecture.ToString(),
                ["processor_count"] = Environment.ProcessorCount,
            },
            ["world"] = new Dictionary<string, object?>
            {
                ["population_start"] = populationStart,
                ["population_end"] = populationEnd,
                ["checksum_after_warmup"] = $"0x{checksumAfterWarmup:X16}",
                ["checksum_end"] = $"0x{checksumEnd:X16}",
                ["setup_ms"] = setupMs,
                ["warmup_ms"] = warmupMs,
                ["peak_working_set_after_setup_bytes"] = peakAfterSetup,
                ["peak_working_set_after_warmup_bytes"] = peakAfterWarmup,
                ["peak_working_set_includes_world_build"] = true,
            },
            ["measurement"] = new Dictionary<string, object?>
            {
                ["elapsed_ms"] = elapsedMs,
                ["ms_per_tick"] = ms,
                ["measured_ticks"] = ticks,
                ["measured_ticks_per_second"] = elapsedMs > 0 ? ticks / (elapsedMs / 1000.0) : 0,
                ["budget_ratio"] = budget > 0 ? ms / budget : 0,
                ["max_smooth_speed"] = ms > 0 ? 1000.0 * budgetShare / ms / sim.TicksPerSecond : 0,
                ["system_time_sum_ms_per_tick"] = sum,
                ["tick_ms"] = tickMs != null ? LeistungRohdaten.TickZeiten(tickMs) : null,
            },
            ["systems"] = systems.Select(x => new Dictionary<string, object?>
            {
                ["name"] = x.Name,
                ["ms_per_tick"] = x.Ms,
                ["share_of_system_sum"] = sum > 0 ? x.Ms / sum : 0,
                ["share_of_tick_time"] = ms > 0 ? x.Ms / ms : 0,
            }).ToList(),
            ["memory"] = new Dictionary<string, object?>
            {
                ["allocated_bytes_total"] = allocEnd - allocStart,
                ["allocated_bytes_per_tick"] = ticks > 0 ? (double)(allocEnd - allocStart) / ticks : 0,
                ["gc_gen0"] = gc0End - gc0Start,
                ["gc_gen1"] = gc1End - gc1Start,
                ["gc_gen2"] = gc2End - gc2Start,
                ["working_set_start_bytes"] = wsStart,
                ["working_set_end_bytes"] = wsEnd,
                ["peak_working_set_bytes"] = peakEnd,
                ["peak_working_set_at_measurement_start_bytes"] = peakStart,
                ["peak_working_set_includes_world_build"] = true,
                ["peak_working_set_is_process_wide"] = true,
                ["managed_heap_start_bytes"] = heapStart,
                ["managed_heap_end_bytes"] = heapEnd,
                ["diagnostic_allocation_overhead_included"] = diagnostic,
            },
            ["participation"] = rounds != null ? LeistungRohdaten.Beteiligung(rounds) : null,
        };
        LeistungRohdaten.Write(rawPath, raw);
        Console.Error.WriteLine($"Rohdaten gespeichert: {rawPath}");
    }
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

/// <summary>Töpfern: ein Dorfjahr ab der Ankunft mit und ohne Lehmplatz (Schalen); Durst-Tode und Durst in der Chronik.</summary>
static string Pottery(Dictionary<string, string> o)
{
    int size = Args.Int(o, "groesse", 96);
    int days = Args.Int(o, "tage", 60);
    var seeds = Args.Seeds(o.GetValueOrDefault("seeds", "1-3"));
    var runs = seeds.SelectMany(s => new[] { (s, false), (s, true) }).ToList();
    var results = new Kringelheim.Sim.Auswertung.ToepferLauf[runs.Count];
    Console.Error.WriteLine($"Töpfern: {runs.Count} Läufe à {days} Tage auf {size}×{size} …");
    Parallel.For(0, runs.Count, i => results[i] = Kringelheim.Sim.Auswertung.ToepferVergleich.Run(size, size, runs[i].Item1, days, runs[i].Item2));
    var sb = new StringBuilder();
    sb.AppendLine($"# Töpfern: {days} Tage ab der Ankunft, Welt {size}×{size}, ohne Zuwanderung; Tisch und Feuerstelle immer, Lehmplatz nur „mit“");
    sb.AppendLine();
    sb.AppendLine("| Seed | Töpferei | Lehmplatz | Förmlinge Anfang → Ende | verdurstet | anders gestorben | Tage mit großem Durst | „hat großen Durst“ | Gefäße | am Ende gefüllt | Schlucke daraus | bester Töpfer |");
    sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
    foreach (var r in results)
        sb.AppendLine($"| {r.Seed} | {(r.Pottery ? "mit" : "ohne")} | {(r.PitField >= 0 ? $"{r.PitDistance} Felder weg" : "–")}{(r.Workshop < 0 ? ", kein Platz für den Tisch" : "")} | {r.Start} → {r.End} | {r.ThirstDeaths} | {r.OtherDeaths} | {r.ThirstyDays:0.0} | {r.ThirstNotes} | {r.Vessels} | {r.FilledAtEnd} | {r.Sips:0} | {r.Best} (Können {r.BestSkill:0.00}) |");
    foreach (bool p in new[] { false, true })
    {
        var x = results.Where(r => r.Pottery == p).ToList();
        sb.AppendLine($"| **Summe** | {(p ? "mit" : "ohne")} | | {x.Sum(r => r.Start)} → {x.Sum(r => r.End)} | {x.Sum(r => r.ThirstDeaths)} | {x.Sum(r => r.OtherDeaths)} | {x.Sum(r => r.ThirstyDays):0.0} | {x.Sum(r => r.ThirstNotes)} | {x.Sum(r => r.Vessels)} | {x.Sum(r => r.FilledAtEnd)} | {x.Sum(r => r.Sips):0} | |");
    }
    return sb.ToString();
}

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

