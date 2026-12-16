using System.Diagnostics;
using System.Globalization;
using System.Text;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;

/// <summary>
/// Der feste Referenzlauf (Modus referenz): immer dieselben Läufe, archiviert nach Datum und Commit, damit sich
/// später nachvollziehen lässt, welche Änderung welche Folge hatte. Die Einstellungen hier nicht ändern, sonst sind
/// alte Einträge nicht mehr vergleichbar.
/// </summary>
static class ReferenceArchive
{
    private const int Width = 192, Height = 128, Years = 5, HunterYears = 2, BenchRepeats = 20;
    private static readonly List<ulong> Seeds = new() { 1, 2, 3 };

    public static string Run()
    {
        string root = Git("rev-parse --show-toplevel") ?? Directory.GetCurrentDirectory();
        string commit = Git("rev-parse --short HEAD") ?? "unbekannt";
        // Nicht gespeicherte Änderungen am Code gehören nicht zum Commit: im Bericht kenntlich machen
        bool changed = Git("status --porcelain --untracked-files=no -- sim tools") is { Length: > 0 };
        string date = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var results = BalanceReport.Run(Seeds.Select(s => new LongRunOptions(Width, Height, s, Years, Migration: false, MeasureTimings: true)).ToList());
        var sb = new StringBuilder();
        sb.AppendLine($"# Referenzlauf {date}, Commit {commit}");
        sb.AppendLine();
        if (changed) sb.AppendLine("**Achtung: Der Code enthielt Änderungen, die nicht in diesem Commit stehen.**").AppendLine();
        Head(sb, results, date, commit);
        Control(sb, results);
        sb.AppendLine(Nested(BalanceReport.Format(results)));
        SpeciesTables(sb, results);
        PlantTable(sb, results);
        sb.AppendLine(Nested(HunterReports.Bench(BenchRepeats)));
        sb.AppendLine(Nested(HunterReports.Survey(Width, Height, Seeds, HunterYears)));

        string folder = Path.Combine(root, "docs", "messungen", "referenz");
        Directory.CreateDirectory(folder);
        string stem = Path.Combine(folder, $"{date}-{commit}");
        string report = sb.ToString().Replace("\r\n", "\n").TrimEnd() + "\n";
        File.WriteAllText(stem + ".md", report);
        File.WriteAllText(stem + "-kopf.csv", HeadCsv(results, date, commit, changed));
        File.WriteAllText(stem + "-arten.csv", SpeciesCsv(results));
        File.WriteAllText(stem + "-pflanzen.csv", PlantCsv(results));
        Console.Error.WriteLine($"Archiviert: {stem}.md (dazu -kopf.csv, -arten.csv, -pflanzen.csv)");
        return report;
    }

    /// <summary>Überschriften eine Ebene tiefer, damit die Teilberichte unter den gemeinsamen Titel passen.</summary>
    private static string Nested(string report) =>
        string.Join("\n", report.Replace("\r\n", "\n").Split('\n').Select(l => l.StartsWith('#') ? "#" + l : l));

    private static readonly string[] DataFiles = { "tiere.json", "pflanzen.json", "fische.json" };

    private static List<(string System, double Ms)> Slowest(LongRunResult[] results) => results[0].Timings
        .Select((t, i) => (t.System, Ms: results.Average(r => r.Timings[i].MsPerTick))).OrderByDescending(t => t.Ms).Take(3).ToList();

    private static void Head(StringBuilder sb, LongRunResult[] results, string date, string commit)
    {
        sb.AppendLine("| Merkmal | Wert |");
        sb.AppendLine("|---|---|");
        sb.AppendLine($"| Datum, Commit | {date}, {commit} |");
        sb.AppendLine($"| Karte, Seeds, Jahre | {Width}×{Height}, Seeds {string.Join(", ", Seeds)}, {Years} Jahre |");
        sb.AppendLine("| Zuwanderung | aus |");
        sb.AppendLine($"| Startbestand (Seed {string.Join(" / ", Seeds)}) | {string.Join(", ", results[0].Species.Select((s, i) => $"{s.Name} {string.Join("/", results.Select(r => r.Species[i].Start))}"))} |");
        sb.AppendLine($"| Daten (SHA-256, gekürzt) | {string.Join(", ", DataFiles.Select(f => $"{f} {SpeciesCatalog.DataHash(f)}"))} |");
        sb.AppendLine($"| Prüfsumme der Welt am Ende | {string.Join(", ", results.Select(r => $"Seed {r.Options.Seed}: {r.Checksum:x16}"))} |");
        sb.AppendLine($"| Sekunden je Inseljahr (Läufe gleichzeitig gerechnet) | Mittel {results.Average(r => r.Seconds) / Years:0.0}; {string.Join(", ", results.Select(r => $"Seed {r.Options.Seed}: {r.Seconds / Years:0.0}"))} |");
        sb.AppendLine($"| Teuerste Systeme (ms je Tick, Mittel) | {string.Join(", ", Slowest(results).Select(t => $"{t.System} {t.Ms:0.000}"))} |");
        sb.AppendLine();
    }

    /// <summary>Werte einer Art über mehrere Jahreszeiten zusammengefasst.</summary>
    private sealed record Span(int Start, int Min, int Max, double Mean, int End, int DaysExtinct, int Births, int Arrivals, int Departures,
        Dictionary<DeathCause, int> Deaths, int Gap, double AnimalDays)
    {
        public static Span Of(IEnumerable<SpeciesSeason> seasons)
        {
            var s = seasons.ToList();
            return new Span(s[0].Start, s.Min(x => x.Min), s.Max(x => x.Max), s.Average(x => x.Mean), s[^1].End, s.Sum(x => x.DaysExtinct),
                s.Sum(x => x.Births), s.Sum(x => x.Arrivals), s.Sum(x => x.Departures),
                s.SelectMany(x => x.Deaths).GroupBy(d => d.Key).ToDictionary(g => g.Key, g => g.Sum(d => d.Value)), s.Sum(x => x.Gap), s.Sum(x => x.AnimalDays));
        }

        public int Dead(DeathCause c) => Deaths.GetValueOrDefault(c);
    }

    private static void Control(StringBuilder sb, LongRunResult[] results)
    {
        var wrong = results.SelectMany(r => r.Seasons.Where(s => s.Gap != 0).Select(s => (r.Options.Seed, S: s))).ToList();
        int years = results.Length * Years * results[0].Species.Count;
        sb.AppendLine("## Kontrollrechnung");
        sb.AppendLine();
        sb.AppendLine("Ende − Anfang = Geburten − Tode + Zuzüge − Abgänge, je Seed, Art und Jahr. Abgänge gibt es im Modell bisher nicht (kein Tier verlässt die Karte).");
        sb.AppendLine();
        if (wrong.Count == 0) { sb.AppendLine($"Geht in allen {years} Artenjahren auf."); sb.AppendLine(); return; }
        sb.AppendLine($"**FEHLER: {wrong.Count} Jahreszeiten gehen nicht auf. Zuerst die Zählung prüfen, nicht die Mechanik.**");
        sb.AppendLine();
        sb.AppendLine("| Seed | Art | Jahr | Zeit | Abweichung |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var (seed, s) in wrong) sb.AppendLine($"| {seed} | {s.Id} | {s.Year} | {HunterReports.SeasonName(s.Season)} | **{s.Gap:+0;-0}** |");
        sb.AppendLine();
    }

    private static void SpeciesTables(StringBuilder sb, LongRunResult[] results)
    {
        sb.AppendLine("## Bestand je Art und Jahr");
        sb.AppendLine();
        sb.AppendLine($"Je Zelle Seed {string.Join(" / ", Seeds)}. Winterminimum: kleinster Tagesbestand im Winter. Verschwunden: Jahr, in dem der Bestand zum ersten Mal auf 0 fiel.");
        sb.AppendLine();
        sb.AppendLine("| Art | Jahr | Anfang | Mittel | Winterminimum | Ende | Geburten | Tode | Abweichung | verschwunden |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        foreach (var sp in results[0].Species)
            for (int y = 1; y <= Years; y++)
            {
                var spans = results.Select(r => Span.Of(r.Seasons.Where(s => s.Id == sp.Id && s.Year == y))).ToList();
                string Each(Func<Span, string> f) => string.Join(" / ", spans.Select(f));
                string winter = string.Join(" / ", results.Select(r => r.Seasons.First(s => s.Id == sp.Id && s.Year == y && s.Season == Season.Winter).Min));
                string gone = y > 1 ? "" : string.Join(" / ", results.Select(r => r.Species.First(s => s.Id == sp.Id).FirstExtinctionYear is { } f ? $"{f:0.0}" : "nie"));
                string gap = spans.All(s => s.Gap == 0) ? "0" : $"**{Each(s => $"{s.Gap:+0;-0;0}")}**";
                sb.AppendLine($"| {sp.Name} | {y} | {Each(s => $"{s.Start}")} | {Each(s => $"{s.Mean:0}")} | {winter} | {Each(s => $"{s.End}")} | {Each(s => $"{s.Births}")} | {Each(s => $"{s.Deaths.Values.Sum()}")} | {gap} | {gone} |");
            }
        sb.AppendLine();
        sb.AppendLine("## Raten je Art und Seed");
        sb.AppendLine();
        sb.AppendLine("Je 1.000 Tiertage über den ganzen Lauf. Absolute Todeszahlen hängen vom Bestand ab, zum Vergleichen die Raten nehmen. " +
                      "Ausgestorben: Jahr und Tag, an dem der Bestand zum ersten Mal auf 0 fiel, und ab wann die Art bis zum Ende fehlt.");
        sb.AppendLine();
        sb.AppendLine("| Art | Seed | Tiertage | Geburten | Tode | Hunger | Durst | Alter | Kälte | gefressen | zuerst ausgestorben | endgültig ausgestorben | wieder aufgetaucht |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var sp in results[0].Species)
            foreach (var r in results)
            {
                var s = r.Species.First(x => x.Id == sp.Id);
                sb.AppendLine($"| {sp.Name} | {r.Options.Seed} | {s.AnimalDays:0} | {BalanceReport.Rate(s.Births, s.AnimalDays)} | {BalanceReport.Rate(s.Deaths.Values.Sum(), s.AnimalDays)} | " +
                              string.Join(" | ", BalanceReport.Causes.Select(c => BalanceReport.Rate(s.Deaths.GetValueOrDefault(c), s.AnimalDays))) +
                              $" | {BalanceReport.When(s.FirstExtinctionDay, r.DaysPerYear)} | {BalanceReport.When(s.FinalExtinctionDay, r.DaysPerYear)} | {s.Reappearances} |");
            }
        sb.AppendLine();
        sb.AppendLine("## Geburten und Tode je Jahreszeit");
        sb.AppendLine();
        sb.AppendLine($"Summe über {Years} Jahre und Seeds {string.Join(", ", Seeds)}. Einzelwerte je Jahr und Seed stehen in der CSV.");
        sb.AppendLine();
        sb.AppendLine("| Art | Zeit | Geburten | Hunger | Durst | Alter | Kälte | gefressen |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var sp in results[0].Species)
            foreach (var season in Enum.GetValues<Season>())
            {
                var s = Span.Of(results.SelectMany(r => r.Seasons.Where(x => x.Id == sp.Id && x.Season == season)));
                sb.AppendLine($"| {sp.Name} | {HunterReports.SeasonName(season)} | {s.Births} | {s.Dead(DeathCause.Hunger)} | {s.Dead(DeathCause.Thirst)} | {s.Dead(DeathCause.Age)} | {s.Dead(DeathCause.Cold)} | {s.Dead(DeathCause.Eaten)} |");
            }
        sb.AppendLine();
    }

    private static void PlantTable(StringBuilder sb, LongRunResult[] results)
    {
        sb.AppendLine("## Pflanzen je Jahreszeit");
        sb.AppendLine();
        sb.AppendLine("Summe der Dichte über alle Felder am Ende der Jahreszeit, dazu Fraß durch Tiere und Nettozuwachs (Wachstum minus natürliches Absterben). Mittel der Seeds.");
        sb.AppendLine();
        sb.AppendLine("| Pflanze | Jahr | Zeit | Bestand | Fraß | Nettozuwachs |");
        sb.AppendLine("|---|---|---|---|---|---|");
        for (int i = 0; i < results[0].PlantSeasons.Count; i++)
        {
            var p = results.Select(r => r.PlantSeasons[i]).ToList();
            string name = results[0].Plants.First(x => x.Id == p[0].Id).Name;
            sb.AppendLine($"| {name} | {p[0].Year} | {HunterReports.SeasonName(p[0].Season)} | {p.Average(x => x.End):0} | {p.Average(x => x.Grazed):0} | {p.Average(x => x.NetGrowth):+0;-0;0} |");
        }
        sb.AppendLine();
    }

    // ---------- CSV: Komma getrennt, Dezimalpunkt ----------

    private static string Num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string RateCsv(double count, double animalDays) =>
        Rates.PerThousand(count, animalDays) is { } r ? r.ToString("0.###", CultureInfo.InvariantCulture) : "";

    private static string HeadCsv(LongRunResult[] results, string date, string commit, bool changed)
    {
        var sb = new StringBuilder("merkmal,wert\n");
        void Row(string key, string value) => sb.Append(key).Append(',').Append(value).Append('\n');
        Row("datum", date);
        Row("commit", commit);
        Row("ungespeicherte_aenderungen", changed ? "ja" : "nein");
        Row("breite", $"{Width}");
        Row("tiefe", $"{Height}");
        Row("jahre", $"{Years}");
        Row("seeds", string.Join(" ", Seeds));
        Row("zuwanderung", "aus");
        foreach (var f in DataFiles) Row($"sha256_{f}", SpeciesCatalog.DataHash(f));
        foreach (var r in results)
        {
            Row($"pruefsumme_seed{r.Options.Seed}", $"{r.Checksum:x16}");
            Row($"sekunden_je_inseljahr_seed{r.Options.Seed}", Num(r.Seconds / Years));
        }
        Row("sekunden_je_inseljahr_mittel", Num(results.Average(r => r.Seconds) / Years));
        foreach (var (system, ms) in Slowest(results)) Row($"ms_je_tick_{system}", ms.ToString("0.0000", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    private static string SpeciesCsv(LongRunResult[] results)
    {
        var sb = new StringBuilder("seed,art,jahr,zeitraum,start,mittel,min,max,ende,tage_bei_0,geburten,zuzuege,abgaenge,tod_hunger,tod_durst,tod_alter,tod_kaelte,tod_gefressen,abweichung,verschwunden_jahr," +
            "tiertage,geburten_je_1000,tode_je_1000,hunger_je_1000,durst_je_1000,alter_je_1000,kaelte_je_1000,gefressen_je_1000," +
            "zuerst_ausgestorben_tag,endgueltig_ausgestorben_tag,wieder_aufgetaucht\n");
        foreach (var r in results)
            foreach (var sp in r.Species)
            {
                var all = r.Seasons.Where(s => s.Id == sp.Id).ToList();
                void Row(string year, string time, Span s) => sb.Append(string.Join(",", r.Options.Seed, sp.Id, year, time, s.Start, Num(s.Mean), s.Min, s.Max, s.End, s.DaysExtinct,
                    s.Births, s.Arrivals, s.Departures, s.Dead(DeathCause.Hunger), s.Dead(DeathCause.Thirst), s.Dead(DeathCause.Age), s.Dead(DeathCause.Cold), s.Dead(DeathCause.Eaten), s.Gap,
                    sp.FirstExtinctionYear is { } f ? Num(f) : "", Num(s.AnimalDays), RateCsv(s.Births, s.AnimalDays), RateCsv(s.Deaths.Values.Sum(), s.AnimalDays),
                    string.Join(",", BalanceReport.Causes.Select(c => RateCsv(s.Dead(c), s.AnimalDays))),
                    sp.FirstExtinctionDay?.ToString(CultureInfo.InvariantCulture) ?? "", sp.FinalExtinctionDay?.ToString(CultureInfo.InvariantCulture) ?? "",
                    sp.Reappearances)).Append('\n');
                Row("alle", "gesamt", Span.Of(all));
                foreach (var year in all.GroupBy(s => s.Year))
                {
                    Row($"{year.Key}", "jahr", Span.Of(year));
                    foreach (var s in year) Row($"{year.Key}", HunterReports.SeasonName(s.Season).ToLowerInvariant(), Span.Of(new[] { s }));
                }
            }
        return sb.ToString();
    }

    private static string PlantCsv(LongRunResult[] results)
    {
        var sb = new StringBuilder("seed,pflanze,jahr,zeitraum,anfang,ende,frass,nettozuwachs\n");
        foreach (var r in results)
            foreach (var p in r.PlantSeasons)
                sb.Append(string.Join(",", r.Options.Seed, p.Id, p.Year, HunterReports.SeasonName(p.Season).ToLowerInvariant(), Num(p.Start), Num(p.End), Num(p.Grazed), Num(p.NetGrowth))).Append('\n');
        return sb.ToString();
    }

    /// <summary>Ausgabe eines git-Befehls oder null, wenn git fehlt oder fehlschlägt.</summary>
    private static string? Git(string arguments)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("git", arguments) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false })!;
            p.ErrorDataReceived += (_, _) => { };
            p.BeginErrorReadLine();
            string text = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();
            return p.ExitCode == 0 ? text : null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return null; }
    }
}
