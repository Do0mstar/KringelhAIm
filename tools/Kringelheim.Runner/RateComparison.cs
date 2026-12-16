using System.Globalization;
using System.Text;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

/// <summary>
/// Modus vergleich: zwei Archiv-CSVs (…-arten.csv) vorher/nachher nebeneinander, absolute Zahlen und Raten je 1.000
/// Tiertage. Ältere Archive ohne Spalte tiertage: Tiertage aus den Jahreszeit-Zeilen (Mittel × Tage je Jahreszeit).
/// </summary>
static class RateComparison
{
    /// <summary>Summen einer Art über alle Seeds eines Archivs.</summary>
    public sealed record Totals(string Id, int Runs, double AnimalDays, double MeanSum, int Births, Dictionary<string, int> Deaths,
        int FirstExtinct, int EndExtinct)
    {
        public int AllDeaths => Deaths.Values.Sum();
        public int Dead(string cause) => Deaths.GetValueOrDefault(cause);
    }

    private static readonly string[] CauseColumns = { "hunger", "durst", "alter", "kaelte", "gefressen" };

    public static string Run(Dictionary<string, string> o)
    {
        string before = o.GetValueOrDefault("vorher") ?? throw new ArgumentException("--vorher <…-arten.csv> fehlt");
        string after = o.GetValueOrDefault("nachher") ?? throw new ArgumentException("--nachher <…-arten.csv> fehlt");
        return Format(Read(File.ReadAllLines(before)), Read(File.ReadAllLines(after)), Path.GetFileName(before), Path.GetFileName(after));
    }

    /// <summary>Liest eine Archiv-CSV und summiert je Art über die Seeds.</summary>
    public static List<Totals> Read(IReadOnlyList<string> lines)
    {
        var head = lines[0].Split(',').Select((name, i) => (name, i)).ToDictionary(x => x.name, x => x.i);
        bool hasDays = head.ContainsKey("tiertage");
        int daysPerSeason = new Kringelheim.Sim.Core.Calendar().DaysPerSeason;
        var rows = lines.Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')).ToList();
        string Get(string[] r, string col) => r[head[col]];
        double Num(string[] r, string col) => double.Parse(Get(r, col), CultureInfo.InvariantCulture);
        var seasonNames = Enum.GetValues<Season>().Select(s => HunterReports.SeasonName(s).ToLowerInvariant()).ToHashSet();
        var result = new List<Totals>();
        foreach (var id in rows.Select(r => Get(r, "art")).Distinct())
        {
            var whole = rows.Where(r => Get(r, "art") == id && Get(r, "zeitraum") == "gesamt").ToList();
            double days = hasDays
                ? whole.Sum(r => Num(r, "tiertage"))
                : rows.Where(r => Get(r, "art") == id && seasonNames.Contains(Get(r, "zeitraum"))).Sum(r => Num(r, "mittel") * daysPerSeason);
            result.Add(new Totals(id, whole.Count, days, whole.Sum(r => Num(r, "mittel")), whole.Sum(r => (int)Num(r, "geburten")),
                CauseColumns.ToDictionary(c => c, c => whole.Sum(r => (int)Num(r, $"tod_{c}"))),
                whole.Count(r => Get(r, "verschwunden_jahr").Length > 0), whole.Count(r => Num(r, "ende") == 0)));
        }
        return result;
    }

    public static string Format(List<Totals> before, List<Totals> after, string nameBefore, string nameAfter)
    {
        var names = CreatureCatalog.DefaultAnimals().ToDictionary(a => a.Id, a => a.Name);
        var sb = new StringBuilder();
        sb.AppendLine($"# Vergleich: {nameBefore} → {nameAfter}");
        sb.AppendLine();
        sb.AppendLine("**Absolute Todeszahlen hängen vom Bestand ab** (mehr Tiere, mehr Tote). Ob eine Mechanik das Überleben verbessert, " +
                      "zeigen die Raten je 1.000 Tiertage (Tiertage = Summe der täglichen Bestände, über alle Seeds). Je Zelle vorher → nachher.");
        sb.AppendLine();
        sb.AppendLine("| Art | Bestand Ø | Tiertage | Geburten je 1.000 | Tode je 1.000 | Hungertote | Hunger je 1.000 | Durst je 1.000 | gefressen je 1.000 | Alter je 1.000 | zuerst / am Ende ausgestorben (Läufe) |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        string R(double count, double days) => BalanceReport.Rate(count, days);
        foreach (var a in after)
        {
            var b = before.FirstOrDefault(x => x.Id == a.Id);
            if (b == null) continue;
            string Pair(Func<Totals, string> f) => $"{f(b)} → {f(a)}";
            sb.AppendLine($"| {names.GetValueOrDefault(a.Id, a.Id)} | {Pair(t => $"{t.MeanSum / Math.Max(1, t.Runs):0}")} | {Pair(t => $"{t.AnimalDays:0}")} | " +
                          $"{Pair(t => R(t.Births, t.AnimalDays))} | {Pair(t => R(t.AllDeaths, t.AnimalDays))} | {Pair(t => $"{t.Dead("hunger")}")} | " +
                          $"{Pair(t => R(t.Dead("hunger"), t.AnimalDays))} | {Pair(t => R(t.Dead("durst"), t.AnimalDays))} | {Pair(t => R(t.Dead("gefressen"), t.AnimalDays))} | " +
                          $"{Pair(t => R(t.Dead("alter"), t.AnimalDays))} | {Pair(t => $"{t.FirstExtinct}/{t.EndExtinct}")} |");
        }
        Totals Sum(List<Totals> ts, Func<Totals, bool> keep)
        {
            var k = ts.Where(keep).ToList();
            return new Totals("alle", 1, k.Sum(t => t.AnimalDays), k.Sum(t => t.MeanSum / Math.Max(1, t.Runs)), k.Sum(t => t.Births),
                CauseColumns.ToDictionary(c => c, c => k.Sum(t => t.Dead(c))), 0, 0);
        }
        var sa = Sum(after, _ => true);
        var sbf = Sum(before, _ => true);
        sb.AppendLine($"| **alle Arten** | {sbf.MeanSum:0} → {sa.MeanSum:0} | {sbf.AnimalDays:0} → {sa.AnimalDays:0} | {R(sbf.Births, sbf.AnimalDays)} → {R(sa.Births, sa.AnimalDays)} | " +
                      $"{R(sbf.AllDeaths, sbf.AnimalDays)} → {R(sa.AllDeaths, sa.AnimalDays)} | {sbf.Dead("hunger")} → {sa.Dead("hunger")} | " +
                      $"{R(sbf.Dead("hunger"), sbf.AnimalDays)} → {R(sa.Dead("hunger"), sa.AnimalDays)} | {R(sbf.Dead("durst"), sbf.AnimalDays)} → {R(sa.Dead("durst"), sa.AnimalDays)} | " +
                      $"{R(sbf.Dead("gefressen"), sbf.AnimalDays)} → {R(sa.Dead("gefressen"), sa.AnimalDays)} | {R(sbf.Dead("alter"), sbf.AnimalDays)} → {R(sa.Dead("alter"), sa.AnimalDays)} | |");
        sb.AppendLine();
        return sb.ToString();
    }
}
