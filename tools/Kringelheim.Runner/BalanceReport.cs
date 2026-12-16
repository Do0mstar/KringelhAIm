using System.Text;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Lebewesen;

/// <summary>Langzeitläufe rechnen und als Markdown-Tabellen ausgeben (Modi lauf und referenz).</summary>
static class BalanceReport
{
    public static LongRunResult[] Run(List<LongRunOptions> jobs)
    {
        var results = new LongRunResult[jobs.Count];
        Console.Error.WriteLine($"{jobs.Count} Läufe à {jobs[0].Years} Jahre auf {jobs[0].Width}×{jobs[0].Height} …");
        Parallel.For(0, jobs.Count, i =>
        {
            results[i] = LongRun.Run(jobs[i]);
            Console.Error.WriteLine($"  fertig: Seed {jobs[i].Seed}, Zuwanderung {(jobs[i].Migration ? "an" : "aus")}, {results[i].Seconds:0} s");
        });
        return results;
    }

    public static string Format(LongRunResult[] results)
    {
        var o = results[0].Options;
        var sb = new StringBuilder();
        sb.AppendLine($"# Langzeitlauf: {o.Years} Jahre, Welt {o.Width}×{o.Height}, Seeds {string.Join(", ", results.Select(r => r.Options.Seed).Distinct())}");
        sb.AppendLine();
        foreach (bool m in results.Select(r => r.Options.Migration).Distinct())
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
            RateTable(sb, rs);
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

    /// <summary>Todesursachen in der Reihenfolge der Berichte.</summary>
    public static readonly DeathCause[] Causes = { DeathCause.Hunger, DeathCause.Thirst, DeathCause.Age, DeathCause.Cold, DeathCause.Eaten };

    /// <summary>Rate je 1.000 Tiertage als Text, "–" ohne Tiertage.</summary>
    public static string Rate(double count, double animalDays) => Rates.PerThousand(count, animalDays) is { } r ? $"{r:0.0}" : "–";

    /// <summary>Tag seit Start als "J2 T14", oder "–".</summary>
    public static string When(int? day, int daysPerYear)
    {
        if (day is not { } d) return "–";
        var (year, inYear) = Rates.YearAndDay(d, daysPerYear);
        return $"J{year} T{inYear}";
    }

    /// <summary>Aussterben eines Laufs: erstes Mal auf 0 und ab wann endgültig; "lebt", wenn nie ausgestorben.</summary>
    public static string Extinction(SpeciesRecord s, int daysPerYear) =>
        s.FirstExtinctionDay == null ? "lebt"
        : s.FinalExtinctionDay == null ? $"{When(s.FirstExtinctionDay, daysPerYear)}, lebt am Ende"
        : s.FirstExtinctionDay == s.FinalExtinctionDay ? When(s.FinalExtinctionDay, daysPerYear)
        : $"{When(s.FirstExtinctionDay, daysPerYear)} → {When(s.FinalExtinctionDay, daysPerYear)}";

    /// <summary>
    /// Raten über alle Seeds zusammen (Summe der Ereignisse / Summe der Tiertage), dazu das Aussterben je Seed. Absolute
    /// Todeszahlen hängen vom Bestand ab; zum Vergleichen die Raten nehmen.
    /// </summary>
    private static void RateTable(StringBuilder sb, List<LongRunResult> rs)
    {
        sb.AppendLine("Raten je 1.000 Tiertage (Tiertage = Summe der täglichen Bestände), alle Seeds zusammen. Ausgestorben je Seed " +
                      $"{string.Join(" / ", rs.Select(r => r.Options.Seed))}: Jahr und Tag, an dem der Bestand auf 0 fiel; mit Pfeil: erstes Mal → endgültig.");
        sb.AppendLine();
        sb.AppendLine("| Art | Tiertage je Lauf Ø | Geburten | Tode | Hunger | Durst | Alter | Kälte | gefressen | ausgestorben je Seed | wieder aufgetaucht |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var id in rs[0].Species.Select(s => s.Id))
        {
            var sp = rs.Select(r => r.Species.First(s => s.Id == id)).ToList();
            double days = sp.Sum(s => s.AnimalDays);
            int Dead(DeathCause c) => sp.Sum(s => s.Deaths.GetValueOrDefault(c));
            sb.AppendLine($"| {sp[0].Name} | {days / sp.Count:0} | {Rate(sp.Sum(s => s.Births), days)} | {Rate(sp.Sum(s => s.Deaths.Values.Sum()), days)} | " +
                          string.Join(" | ", Causes.Select(c => Rate(Dead(c), days))) +
                          $" | {string.Join(" / ", rs.Select((r, i) => Extinction(sp[i], r.DaysPerYear)))} | {sp.Sum(s => s.Reappearances)} |");
        }
        sb.AppendLine();
    }

    public static string CauseName(DeathCause c) => c switch
    {
        DeathCause.Hunger => "Hunger",
        DeathCause.Thirst => "Durst",
        DeathCause.Age => "Alter",
        DeathCause.Cold => "Kälte",
        DeathCause.Eaten => "gefressen",
        _ => c.ToString(),
    };
}
