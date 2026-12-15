using System.Text;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

/// <summary>Bericht zum Durst (Modus durst): Wasser in der Landschaft, Wissen und Verhalten durstiger Tiere, Tode.</summary>
static class ThirstReport
{
    private static string Share(double part, double whole) => whole <= 0 ? "–" : $"{part / whole:P0}";

    public static string Run(int width, int depth, List<ulong> seeds, int years)
    {
        var results = new ThirstSurveyResult[seeds.Count];
        Console.Error.WriteLine($"Durst: {seeds.Count} Läufe à {years} Jahre auf {width}×{depth} …");
        Parallel.For(0, seeds.Count, i => results[i] = ThirstSurvey.Run(width, depth, seeds[i], years));

        var sb = new StringBuilder();
        sb.AppendLine($"# Durst: {years} Jahre, Welt {width}×{depth}, Seeds {string.Join(", ", seeds)}, ohne Zuwanderung");
        sb.AppendLine();
        sb.AppendLine("## Wasser in der Landschaft");
        sb.AppendLine();
        sb.AppendLine($"Je Zelle Seed {string.Join(" / ", seeds)}. Trinkstelle: offenes Wasser auf oder neben dem Feld oder sehr nasser Boden.");
        sb.AppendLine();
        sb.AppendLine("| Jahr | Zeit | Landfelder mit Trinkstelle | Landfelder mehr als 10 Felder entfernt | mittlerer Abstand (Felder) |");
        sb.AppendLine("|---|---|---|---|---|");
        for (int i = 0; i < results[0].Water.Count; i++)
        {
            string Each(Func<WaterSeason, string> f) => string.Join(" / ", results.Select(r => f(r.Water[i])));
            sb.AppendLine($"| {results[0].Water[i].Year} | {HunterReports.SeasonName(results[0].Water[i].Season)} | {Each(w => $"{w.Drinkable:P0}")} | {Each(w => $"{w.Far:P0}")} | {Each(w => $"{w.MeanDistance:0.0}")} |");
        }
        sb.AppendLine();
        sb.AppendLine("## Durstige Tiere");
        sb.AppendLine();
        sb.AppendLine($"Durstig = Durst ab {ThirstStats.Thirsty:0.0}. Wissen und Handlung in Anteilen der durstigen Zeit.");
        sb.AppendLine();
        sb.AppendLine("| Art | Zeit | Tage durstig | sieht Wasser / kennt nasses / kennt trockenes / kennt keins | trinkt / sucht oder geht hin / schläft / frisst, jagt / anderes |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var a in CreatureCatalog.DefaultAnimals())
            foreach (var s in Enum.GetValues<Season>())
            {
                var t = new ThirstTally();
                foreach (var r in results) if (r.Stats.Tallies.TryGetValue((a.Id, s), out var x)) t.Add(x);
                if (t.Ticks == 0) continue;
                long n = t.ThirstyTicks, drink = t.ThirstyByAction[(int)ActionKind.Drink], sleep = t.ThirstyByAction[(int)ActionKind.Sleep];
                long food = t.ThirstyByAction[(int)ActionKind.Eat] + t.ThirstyByAction[(int)ActionKind.Hunt];
                sb.AppendLine($"| {a.Name} | {HunterReports.SeasonName(s)} | {Share(n, t.Ticks)} | {string.Join(" / ", t.ThirstyByKnowledge.Select(k => Share(k, n)))} | " +
                              $"{Share(t.DrinkingTicks, n)} / {Share(drink - t.DrinkingTicks, n)} / {Share(sleep, n)} / {Share(food, n)} / {Share(n - drink - sleep - food, n)} |");
            }
        sb.AppendLine();
        sb.AppendLine("## Durst-Tode");
        sb.AppendLine();
        sb.AppendLine($"Schritte: begehbarer Weg zur nächsten Trinkstelle im Moment des Todes (gesucht bis {ThirstStats.MaxSteps}).");
        sb.AppendLine();
        sb.AppendLine("| Art | Zeit | Tode | 0–5 Schritte | 6–10 | 11–20 | 21–40 | weiter | keine erreichbar | Median | sah Wasser / kannte nasses / kannte trockenes / kannte keins | nie getrunken | zugleich verhungernd | schlief |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        var all = results.SelectMany(r => r.Stats.Deaths).ToList();
        void Row(string name, string time, List<ThirstDeath> d)
        {
            if (d.Count == 0) return;
            string In(int lo, int hi) => Share(d.Count(x => x.Steps >= lo && x.Steps <= hi), d.Count);
            var known = d.Where(x => x.Steps >= 0).Select(x => x.Steps).OrderBy(x => x).ToList();
            sb.AppendLine($"| {name} | {time} | {d.Count} | {In(0, 5)} | {In(6, 10)} | {In(11, 20)} | {In(21, 40)} | {In(41, int.MaxValue)} | {In(-1, -1)} | {(known.Count == 0 ? "–" : known[known.Count / 2])} | " +
                          $"{string.Join(" / ", Enum.GetValues<WaterKnowledge>().Select(k => Share(d.Count(x => x.Knowledge == k), d.Count)))} | {Share(d.Count(x => !x.EverDrank), d.Count)} | " +
                          $"{Share(d.Count(x => x.Starving), d.Count)} | {Share(d.Count(x => x.Action == ActionKind.Sleep), d.Count)} |");
        }
        foreach (var s in Enum.GetValues<Season>()) Row("**alle**", HunterReports.SeasonName(s), all.Where(d => d.Season == s).ToList());
        for (int y = 1; y <= years; y++) Row("**alle**", $"Sommer Jahr {y}", all.Where(d => d.Season == Season.Summer && d.Year == y).ToList());
        foreach (var a in CreatureCatalog.DefaultAnimals())
            foreach (var s in Enum.GetValues<Season>()) Row(a.Name, HunterReports.SeasonName(s), all.Where(d => d.Species == a.Id && d.Season == s).ToList());
        return sb.ToString();
    }
}
