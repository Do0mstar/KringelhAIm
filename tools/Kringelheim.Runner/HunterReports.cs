using System.Text;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

/// <summary>Berichte zu Teststand und Jägern (Modi teststand, jaeger und referenz).</summary>
static class HunterReports
{
    private static readonly int TicksPerDay = new Calendar().TicksPerDay;

    public static string SeasonName(Season s) => s switch
    {
        Season.Spring => "Frühling", Season.Summer => "Sommer", Season.Autumn => "Herbst", _ => "Winter",
    };

    private static string Share(double part, double whole) => whole <= 0 ? "–" : $"{part / whole:P0}";

    /// <summary>Zeit bis Beutekontakt: Suchen (Jagen ohne Beute als Ziel) je neue Sichtung, in Spielstunden.</summary>
    private static string Search(HunterTally t) =>
        t.Sightings == 0 ? "–" : $"{(t.ActionTicks[(int)ActionKind.Hunt] - t.PursuitTicks) / (double)t.Sightings / (TicksPerDay / 24.0):0.0}";
    private static string Day(IEnumerable<double?> days)
    {
        var known = days.Where(d => d != null).Select(d => d!.Value).ToList();
        return known.Count == 0 ? "–" : $"{known.Average():0.0}";
    }

    // ---------- Teststand ----------

    public static string Bench(int repeats)
    {
        var results = Teststand.Standard().Select(s => (Scenario: s, Runs: Teststand.RunMany(s, repeats))).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"# Teststand: {Teststand.Size}×{Teststand.Size} Felder, je Szenario {repeats} Durchgänge");
        sb.AppendLine();
        sb.AppendLine("Funktionstests: Wirkt die Mechanik (sehen → verfolgen → fangen → Hunger sinkt)? Keine Aussage über stabile Bestände.");
        sb.AppendLine("Feste Jahreszeit, kein Wetter, keine Fortpflanzung, Wasser überall nah, Bewuchs wächst nicht nach. Winter: dünnes Gras (0,25) und volle Schneedecke.");
        sb.AppendLine("Das Tier startet mit Hunger 0,6 und ohne Fettreserve; ohne Nahrung stirbt es nach wenigen Tagen. Fressen ohne passenden Bewuchs heißt: zieht auf Futtersuche umher. Nahrung in Hunger-Einheiten (1 = von ganz hungrig bis satt).");
        sb.AppendLine();
        sb.AppendLine("## Jäger");
        sb.AppendLine();
        sb.AppendLine("| Szenario | Zeit | sieht Beute (ab Tag) | verfolgt | fängt (ab Tag) | Hunger sinkt beim Fang | Zugriffe | Fänge | Erfolg | Ertrag je Tag | Verbrauch je Tag | Sättigung Ø | Suche / Verfolgung / Fressen / Schlaf | verhungert | verhungert je 1.000 Tiertage | Beute übrig Ø |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var (s, runs) in results.Where(r => r.Scenario.Prey != null))
        {
            var t = Sum(runs.Select(r => r.Tally));
            double days = (double)t.Ticks / TicksPerDay;
            int caught = runs.Count(r => r.FirstCatch != null);
            long hunt = t.ActionTicks[(int)ActionKind.Hunt];
            sb.AppendLine($"| {s.Name} | {SeasonName(s.Season)} | {Share(runs.Count(r => r.FirstSighting != null), runs.Length)} ({Day(runs.Select(r => r.FirstSighting))}) | " +
                          $"{Share(runs.Count(r => r.FirstPursuit != null), runs.Length)} | {Share(caught, runs.Length)} ({Day(runs.Select(r => r.FirstCatch))}) | " +
                          $"{Share(runs.Count(r => r.HungerFellOnCatch), caught)} | {t.Strikes} | {t.Catches} | {Share(t.Catches, t.Strikes)} | " +
                          $"{(t.PreyGained + t.OtherGained) / days:0.00} | {t.Need / days:0.00} | {t.MeanSatiety:P0} | " +
                          $"{Share(hunt - t.PursuitTicks, t.Ticks)} / {Share(t.PursuitTicks, t.Ticks)} / {Share(t.ActionTicks[(int)ActionKind.Eat], t.Ticks)} / {Share(t.ActionTicks[(int)ActionKind.Sleep], t.Ticks)} | " +
                          $"{Share(runs.Count(r => !r.Survived), runs.Length)} | {BalanceReport.Rate(runs.Count(r => !r.Survived), runs.Sum(r => r.LifeDays))} | {runs.Average(r => r.PreyLeft):0.0} von {s.PreyCount} |");
        }
        sb.AppendLine();
        sb.AppendLine("## Pflanzenfresser bei abnehmendem Futter");
        sb.AppendLine();
        sb.AppendLine("| Szenario | Zeit | Sättigung Ø | Hunger am Ende Ø | Hunger über 0,9 ab Tag (Futterdichte dann) | Felder je Tag gegangen | verhungert | verhungert je 1.000 Tiertage | gelebt, Tage Ø |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var (s, runs) in results.Where(r => r.Scenario.Prey == null))
            sb.AppendLine($"| {s.Name} | {SeasonName(s.Season)} | {1 - runs.Average(r => r.MeanHunger):P0} | {runs.Average(r => r.EndHunger):0.00} | " +
                          $"{Day(runs.Select(r => r.HungryAt))}{(runs.Any(r => r.HungryAt != null) ? $" ({runs.Where(r => r.HungryAt != null).Average(r => r.DensityWhenHungry!.Value):0.00})" : "")} | " +
                          $"{runs.Sum(r => r.FieldsWalked) / runs.Sum(r => r.LifeDays):0} | {Share(runs.Count(r => !r.Survived), runs.Length)} | {BalanceReport.Rate(runs.Count(r => !r.Survived), runs.Sum(r => r.LifeDays))} | {runs.Average(r => r.LifeDays):0.0} |");
        return sb.ToString();
    }

    private static HunterTally Sum(IEnumerable<HunterTally> tallies)
    {
        var sum = new HunterTally();
        foreach (var t in tallies) sum.Add(t);
        return sum;
    }

    // ---------- Jäger in der Standardwelt ----------

    public static string Survey(int width, int depth, List<ulong> seeds, int years)
    {
        var results = new HunterSurveyResult[seeds.Count];
        Console.Error.WriteLine($"Jäger: {seeds.Count} Läufe à {years} Jahre auf {width}×{depth} …");
        Parallel.For(0, seeds.Count, i => results[i] = HunterSurvey.Run(width, depth, seeds[i], years));

        var rows = new List<(string Name, string Time, HunterTally Tally, double Hunters, double Prey)>();
        foreach (var h in CreatureCatalog.DefaultAnimals().Where(a => a.Diet.Hunts))
        {
            var seasons = Enum.GetValues<Season>();
            double Mean(Season s, bool prey) => results.Average(r => prey ? r.Counts[(h.Id, s)].Prey : r.Counts[(h.Id, s)].Hunters);
            rows.Add(($"**{h.Name}**", "**gesamt**", Sum(results.Select(r => r.Stats.Total(h.Id))), seasons.Average(s => Mean(s, false)), seasons.Average(s => Mean(s, true))));
            foreach (var s in seasons)
                rows.Add((h.Name, SeasonName(s), Sum(results.Select(r => r.Stats.Tallies.GetValueOrDefault((h.Id, s)) ?? new HunterTally())), Mean(s, false), Mean(s, true)));
        }

        var sb = new StringBuilder();
        sb.AppendLine($"# Jäger: {years} Jahre, Welt {width}×{depth}, Seeds {string.Join(", ", seeds)}, ohne Zuwanderung");
        sb.AppendLine();
        sb.AppendLine("Je Tag heißt je lebendes Tier und Kalendertag. Nahrung in Hunger-Einheiten (1 = von ganz hungrig bis satt), verwertet = gestillter Hunger + angesetzte Reserve.");
        sb.AppendLine();
        sb.AppendLine("## Nahrungskette");
        sb.AppendLine();
        sb.AppendLine("| Art | Zeit | Tiere Ø | Beutetiere Ø | Zeit mit Beute in Sicht | neue Sichtungen je Tag | neue Witterungen je Tag | Suche je Sichtung (Std.) | Wechsel zu Jagen je Tag | Verfolgungen je Tag | Zugriffe je Tag | Fänge je Tag | Erfolg je Zugriff | Beute verwertet je Tag (angeboten) | andere Nahrung je Tag | Verbrauch je Tag | Bilanz je Tag |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var (name, time, t, hunters, prey) in rows)
        {
            double d = (double)t.Ticks / TicksPerDay;
            if (d == 0) { sb.AppendLine($"| {name} | {time} | 0 | {prey:0} |{string.Concat(Enumerable.Repeat(" – |", 13))}"); continue; }
            sb.AppendLine($"| {name} | {time} | {hunters:0.0} | {prey:0} | {Share(t.PreyVisibleTicks, t.Ticks)} | {t.Sightings / d:0.00} | {t.Scents / d:0.00} | {Search(t)} | {t.HuntStarts / d:0.0} | {t.Pursuits / d:0.00} | " +
                          $"{t.Strikes / d:0.00} | {t.Catches / d:0.00} | {Share(t.Catches, t.Strikes)} | {t.PreyGained / d:0.00} ({t.PreyOffered / d:0.00}) | {t.OtherGained / d:0.00} | " +
                          $"{t.Need / d:0.00} | {(t.PreyGained + t.OtherGained - t.Need) / d:+0.00;-0.00;0.00} |");
        }
        sb.AppendLine();
        sb.AppendLine("## Zeit und Zustand");
        sb.AppendLine();
        sb.AppendLine("Hungrig = Hunger ab 0,5. Fressen enthält die Suche nach Pflanzen, auch wenn keine in Sicht sind. „Hungrig mit Beute in Sicht“ zeigt, womit ein hungriger Jäger diese Zeit verbringt.");
        sb.AppendLine();
        sb.AppendLine("| Art | Zeit | Suche | Verfolgung | Fressen | Trinken | Schlafen | Umherziehen | Sättigung Ø | Reserve Ø | Zeit hungrig (davon Beute in Sicht) | hungrig mit Beute in Sicht: jagt / schläft / trinkt / anderes | Geburten | Tode: Hunger / Durst / Alter / Kälte / gefressen |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var (name, time, t, _, _) in rows)
        {
            if (t.Ticks == 0) continue;
            string Act(ActionKind a) => Share(t.ActionTicks[(int)a], t.Ticks);
            long near = t.HungryVisibleActionTicks.Sum();
            long Near(ActionKind a) => t.HungryVisibleActionTicks[(int)a];
            long rest = near - Near(ActionKind.Hunt) - Near(ActionKind.Sleep) - Near(ActionKind.Drink);
            int Dead(DeathCause c) => t.Deaths[(int)c];
            sb.AppendLine($"| {name} | {time} | {Share(t.ActionTicks[(int)ActionKind.Hunt] - t.PursuitTicks, t.Ticks)} | {Share(t.PursuitTicks, t.Ticks)} | {Act(ActionKind.Eat)} | {Act(ActionKind.Drink)} | " +
                          $"{Act(ActionKind.Sleep)} | {Act(ActionKind.Wander)} | {t.MeanSatiety:P0} | {t.MeanReserve:P0} | {Share(t.HungryTicks, t.Ticks)} ({Share(near, t.HungryTicks)}) | " +
                          $"{Share(Near(ActionKind.Hunt), near)} / {Share(Near(ActionKind.Sleep), near)} / {Share(Near(ActionKind.Drink), near)} / {Share(rest, near)} | {t.Births} | " +
                          $"{Dead(DeathCause.Hunger)} / {Dead(DeathCause.Thirst)} / {Dead(DeathCause.Age)} / {Dead(DeathCause.Cold)} / {Dead(DeathCause.Eaten)} |");
        }
        return sb.ToString();
    }
}
