using System.Text;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Auswertung;

/// <summary>
/// Jagdbefund einer Jägerart (Phase 5): Wo reißt die Kette sehen → jagen → verfolgen → zugreifen → fangen ab, und warum?
/// Liest über <see cref="IHuntWatcher"/> und nach jedem Tick mit, verändert nichts und zieht keinen Zufall.
/// </summary>
public sealed class HuntDiagnosis : IHuntWatcher
{
    public sealed class Result
    {
        public long Ticks, Days;
        // Entscheidungen mit Beute in Sicht: Wahl und Grund, wenn es nicht Jagen ist
        public readonly Dictionary<string, int> SeenDecisions = new();
        public readonly Dictionary<string, int> NotHuntingReasons = new();
        public readonly List<float> HungerAtSeen = new();
        public readonly List<int> DistanceAtSeen = new();
        // Verfolgungen (Jagen mit Beute als Ziel) und wie sie enden
        public int Pursuits;
        public readonly Dictionary<string, int> PursuitEnds = new();
        public long PursuitTicks, StuckPursuits, BlockedLines;
        public readonly List<int> PursuitStartDistance = new();
        public readonly List<int> PursuitTicksToStrike = new();
        // Zugriffe
        public int Strikes, Catches, StrikesUnderSnow, StrikesInCover;
        public double ChanceSum, CoverSum, SnowSum;
        public readonly int[] StrikesBy = new int[4], CatchesBy = new int[4]; // je PreyAwareness
        // Tagesgang je Stunde: Jäger wach / jagt / sieht Beute; Beutetiere wach
        public readonly long[] HunterTicks = new long[24], HunterAwake = new long[24], HunterHunting = new long[24];
        public readonly long[] HunterSeesPrey = new long[24], PreyTicks = new long[24], PreyAwake = new long[24];
        public readonly long[] Strikes24 = new long[24], Catches24 = new long[24];
        // Nahrungssuche (Hunger ab 0,6 bis wieder 0,2): Dauer, Handlungen, Ausgang
        public long ForagingTicks;
        public readonly long[] ForagingActions = new long[Enum.GetValues<ActionKind>().Length];
        public int BoutsEnded, BoutsDied;
        public long BoutTicksSum;
        // Energie
        public double FoodPerCatch;
        public HunterTally Tally = new();
        public ulong Checksum;
    }

    private sealed class Chase { public int PreyId; public long Start; public int LastField; public int Still; public bool Stuck; public bool Struck; }

    private readonly string _species;
    private readonly HashSet<string> _prey;
    private readonly Result _r = new();
    private readonly Dictionary<int, Chase> _chases = new();
    private readonly Dictionary<int, long> _boutStart = new();
    private CreatureSystem _cs = null!;

    private HuntDiagnosis(string species, IEnumerable<string> prey) { _species = species; _prey = prey.ToHashSet(); }

    public static Result Run(int width, int height, ulong seed, int years, string species)
    {
        var sim = SimulationSetup.CreateStandard(width, height, seed, migration: false);
        var w = sim.World;
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == species);
        var d = new HuntDiagnosis(species, kind.Diet.Prey ?? Array.Empty<string>()) { _cs = sim.Creatures! };
        var stats = sim.Creatures!.Hunters = new HunterStats();
        sim.Creatures.HuntWatch = d;
        d._r.FoodPerCatch = kind.Diet.Prey!.Select(p => CreatureCatalog.DefaultAnimals().First(a => a.Id == p).PreyNutrition).Average()
                            / w.Calendar.LifeScale;
        long n = years * w.Calendar.TicksPerYear;
        for (long i = 0; i < n; i++)
        {
            sim.Step();
            d.AfterTick(w);
        }
        d._r.Ticks = n;
        d._r.Days = n / w.Calendar.TicksPerDay;
        d._r.Tally = stats.Total(species);
        d._r.Checksum = w.Checksum();
        return d._r;
    }

    private static void Inc(Dictionary<string, int> map, string key) => map[key] = map.GetValueOrDefault(key) + 1;

    public void Decided(World world, Creature c, ActionKind next, in Perception p)
    {
        if (c.Species.Id != _species || p.Prey == null) return;
        Inc(_r.SeenDecisions, next.ToString());
        _r.HungerAtSeen.Add(c.Hunger);
        _r.DistanceAtSeen.Add(p.PreyDistance);
        if (next == ActionKind.Hunt) return;
        string reason;
        if (c.HuntCooldown > 0f) reason = "Erholung nach Fehlgriff";
        else if (!c.Foraging) reason = "nicht auf Nahrungssuche (satt, Hunger unter 0,6 seit dem letzten Sattwerden)";
        else
        {
            reason = $"auf Nahrungssuche, {next} gewinnt";
        }
        Inc(_r.NotHuntingReasons, reason);
    }

    public void Strike(World world, Creature hunter, Creature prey, float chance, bool caught)
    {
        if (hunter.Species.Id != _species) return;
        _r.Strikes++;
        if (caught) _r.Catches++;
        _r.ChanceSum += chance;
        float cover = CreatureSystem.Cover(world, prey.Field);
        _r.CoverSum += cover;
        if (cover > 0.2f) _r.StrikesInCover++;
        if (prey.Species.UnderSnow && world.Ecology.Snow[prey.Field] > 0.05f) { _r.StrikesUnderSnow++; _r.SnowSum += world.Ecology.Snow[prey.Field]; }
        int aw = (int)_cs.Awareness(world, prey);
        _r.StrikesBy[aw]++;
        if (caught) _r.CatchesBy[aw]++;
        int hour = Hour(world);
        _r.Strikes24[hour]++;
        if (caught) _r.Catches24[hour]++;
        if (_chases.TryGetValue(hunter.Id, out var ch)) { ch.Struck = true; _r.PursuitTicksToStrike.Add((int)(world.Tick - ch.Start)); }
    }

    private static int Hour(World w) => Math.Clamp((int)(w.TimeOfDay * 24f), 0, 23);

    private void AfterTick(World w)
    {
        int hour = Hour(w);
        var t = w.Terrain;
        var seen = new HashSet<int>();
        foreach (var c in w.Creatures.All)
        {
            if (!c.Alive) continue;
            if (_prey.Contains(c.Species.Id))
            {
                _r.PreyTicks[hour]++;
                if (c.Action != ActionKind.Sleep) _r.PreyAwake[hour]++;
                continue;
            }
            if (c.Species.Id != _species) continue;
            seen.Add(c.Id);
            _r.HunterTicks[hour]++;
            if (c.Action != ActionKind.Sleep) _r.HunterAwake[hour]++;
            if (c.Action == ActionKind.Hunt) _r.HunterHunting[hour]++;
            if (c.Foraging)
            {
                _r.ForagingTicks++;
                _r.ForagingActions[(int)c.Action]++;
                _boutStart.TryAdd(c.Id, w.Tick);
            }
            else if (_boutStart.Remove(c.Id, out long st)) { _r.BoutsEnded++; _r.BoutTicksSum += w.Tick - st; }
            bool chasing = c.Action == ActionKind.Hunt && c.TargetCreature is { Alive: true };
            if (chasing) _r.HunterSeesPrey[hour]++;
            _chases.TryGetValue(c.Id, out var ch);
            if (chasing && (ch == null || ch.PreyId != c.TargetCreature!.Id))
            {
                if (ch != null) End(w, c, ch, "neue Beute als Ziel");
                ch = new Chase { PreyId = c.TargetCreature!.Id, Start = w.Tick, LastField = c.Field };
                _chases[c.Id] = ch;
                _r.Pursuits++;
                _r.PursuitStartDistance.Add(t.CoordOf(c.Field).DistanceTo(t.CoordOf(c.TargetCreature.Field)));
            }
            else if (!chasing && ch != null)
            {
                string why = ch.Struck ? "Zugriff"
                    : c.TargetCreature is { Alive: false } || w.Creatures.All.FirstOrDefault(x => x.Id == ch.PreyId) is not { Alive: true }
                        ? "Beute tot (anderer Jäger oder Alter)"
                    : c.Action == ActionKind.Hunt ? "Beute aus der Wahrnehmung, sucht weiter"
                    : $"Handlung gewechselt: {c.Action}";
                if (!ch.Struck && why.StartsWith("Beute aus") && LineBlocked(w, c.Field, ch.PreyId)) _r.BlockedLines++;
                End(w, c, ch, why);
                _chases.Remove(c.Id);
            }
            if (chasing && ch != null)
            {
                _r.PursuitTicks++;
                if (c.Field == ch.LastField) { if (++ch.Still >= 6 && c.TargetCreature!.Field != c.Field) ch.Stuck = true; }
                else { ch.Still = 0; ch.LastField = c.Field; }
            }
        }
        foreach (var id in _chases.Keys.Where(id => !seen.Contains(id)).ToList()) { End(w, null, _chases[id], "Jäger tot"); _chases.Remove(id); }
        foreach (var id in _boutStart.Keys.Where(id => !seen.Contains(id)).ToList()) { _r.BoutsDied++; _boutStart.Remove(id); }
    }

    private void End(World w, Creature? c, Chase ch, string why)
    {
        Inc(_r.PursuitEnds, why);
        if (ch.Stuck) _r.StuckPursuits++;
    }

    /// <summary>Liegt zwischen Jäger und Beute Wasser oder eine Stufe über <see cref="CreatureSystem.MaxClimb"/>?</summary>
    private bool LineBlocked(World w, int from, int preyId)
    {
        var prey = w.Creatures.All.FirstOrDefault(x => x.Id == preyId);
        if (prey == null) return false;
        var t = w.Terrain;
        var (ax, ay) = t.CoordOf(from).Center();
        var (bx, by) = t.CoordOf(prey.Field).Center();
        int steps = t.CoordOf(from).DistanceTo(t.CoordOf(prey.Field)) * 2;
        int last = from;
        for (int k = 1; k <= steps; k++)
        {
            float f = (float)k / steps;
            var h = HexCoord.FromPoint(ax + (bx - ax) * f, ay + (by - ay) * f);
            var (col, row) = h.ToOffset();
            if (!t.InBounds(col, row)) return true;
            int i = row * t.Width + col;
            if (i == last) continue;
            if (t.Layers[i] <= TerrainGrid.WaterLayer || w.Ecology.WaterDepth[i] > _cs.WadeDepth
                || Math.Abs(t.Layers[i] - t.Layers[last]) > _cs.MaxClimb || w.Building.IsBlocked(t, i)) return true;
            last = i;
        }
        return false;
    }

    /// <summary>Bericht über mehrere Seeds.</summary>
    public static string Report(string species, IReadOnlyList<(ulong Seed, Result R)> runs, int width, int height, int years)
    {
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == species);
        var sb = new StringBuilder();
        sb.AppendLine($"# Jagdbefund {kind.Name}: {years} Jahre, Welt {width}×{height}, Seeds {string.Join(", ", runs.Select(r => r.Seed))}, ohne Zuwanderung");
        sb.AppendLine();
        Dictionary<string, int> Sum(Func<Result, Dictionary<string, int>> f)
        {
            var m = new Dictionary<string, int>();
            foreach (var (_, r) in runs) foreach (var (k, v) in f(r)) m[k] = m.GetValueOrDefault(k) + v;
            return m;
        }
        long S(Func<Result, long> f) => runs.Sum(x => f(x.R));
        double animalDays = runs.Sum(x => (double)x.R.Tally.Ticks) / (runs[0].R.Ticks / runs[0].R.Days);
        string P(double a, double b) => b <= 0 ? "–" : $"{a / b:P0}";

        sb.AppendLine($"Tiertage gesamt: {animalDays:0}. Je Tag heißt je lebendes Tier und Kalendertag.");
        sb.AppendLine();
        sb.AppendLine("## 1. Entscheidungen mit Beute in Sicht");
        sb.AppendLine();
        var dec = Sum(r => r.SeenDecisions);
        int decTotal = dec.Values.Sum();
        sb.AppendLine($"{decTotal} Entscheidungen mit Beute in Sicht ({decTotal / animalDays:0.0} je Tag).");
        sb.AppendLine();
        sb.AppendLine("| gewählt | Anzahl | Anteil |");
        sb.AppendLine("|---|---|---|");
        foreach (var (k, v) in dec.OrderByDescending(x => x.Value)) sb.AppendLine($"| {k} | {v} | {P(v, decTotal)} |");
        sb.AppendLine();
        sb.AppendLine("Nicht Jagen, obwohl Beute in Sicht, weil:");
        sb.AppendLine();
        sb.AppendLine("| Grund | Anzahl | Anteil an allen mit Beute in Sicht |");
        sb.AppendLine("|---|---|---|");
        foreach (var (k, v) in Sum(r => r.NotHuntingReasons).OrderByDescending(x => x.Value)) sb.AppendLine($"| {k} | {v} | {P(v, decTotal)} |");
        sb.AppendLine();
        var hungers = runs.SelectMany(x => x.R.HungerAtSeen).OrderBy(x => x).ToList();
        var dists = runs.SelectMany(x => x.R.DistanceAtSeen).OrderBy(x => x).ToList();
        if (hungers.Count > 0)
            sb.AppendLine($"Hunger bei diesen Entscheidungen: Median {hungers[hungers.Count / 2]:0.00}, unter 0,6: {P(hungers.Count(h => h < 0.6f), hungers.Count)}. " +
                          $"Abstand zur Beute: Median {dists[dists.Count / 2]} Felder.");
        sb.AppendLine();

        sb.AppendLine("## 2. Verfolgungen und Zugriffe");
        sb.AppendLine();
        int pursuits = runs.Sum(x => x.R.Pursuits);
        sb.AppendLine($"{pursuits} Verfolgungen ({pursuits / animalDays:0.00} je Tag), Ø {S(r => r.PursuitTicks) / (double)Math.Max(1, pursuits):0.0} Ticks lang. " +
                      $"Startabstand Median {Median(runs.SelectMany(x => x.R.PursuitStartDistance))} Felder; bis zum Zugriff Median {Median(runs.SelectMany(x => x.R.PursuitTicksToStrike))} Ticks.");
        sb.AppendLine();
        sb.AppendLine("| Ende der Verfolgung | Anzahl | Anteil |");
        sb.AppendLine("|---|---|---|");
        var ends = Sum(r => r.PursuitEnds);
        foreach (var (k, v) in ends.OrderByDescending(x => x.Value)) sb.AppendLine($"| {k} | {v} | {P(v, ends.Values.Sum())} |");
        sb.AppendLine();
        sb.AppendLine($"Hängt fest (6 Ticks und mehr auf demselben Feld, Beute woanders): {S(r => r.StuckPursuits)} Verfolgungen ({P(S(r => r.StuckPursuits), pursuits)}). " +
                      $"Beute aus der Wahrnehmung mit Wasser, Steilstufe oder Haus auf der Linie: {S(r => r.BlockedLines)}.");
        sb.AppendLine();
        int strikes = runs.Sum(x => x.R.Strikes), catches = runs.Sum(x => x.R.Catches);
        sb.AppendLine($"{strikes} Zugriffe, {catches} Fänge ({P(catches, strikes)}). Ø Erfolgschance {runs.Sum(x => x.R.ChanceSum) / Math.Max(1, strikes):0.00} " +
                      $"(Geschick {kind.HuntSkill:0.00}); Ø Deckung am Feld der Beute {runs.Sum(x => x.R.CoverSum) / Math.Max(1, strikes):0.00}, " +
                      $"in Deckung über 0,2: {P(runs.Sum(x => x.R.StrikesInCover), strikes)}; unter Schnee: {P(runs.Sum(x => x.R.StrikesUnderSnow), strikes)}.");
        sb.AppendLine();
        sb.AppendLine("| Beute beim Zugriff | Anteil der Zugriffe | Erfolg |");
        sb.AppendLine("|---|---|---|");
        foreach (var a in Enum.GetValues<PreyAwareness>())
        {
            int s = runs.Sum(x => x.R.StrikesBy[(int)a]);
            sb.AppendLine($"| {a} | {P(s, strikes)} | {P(runs.Sum(x => x.R.CatchesBy[(int)a]), s)} |");
        }
        sb.AppendLine();

        long fTicks = S(r => r.ForagingTicks);
        long tpd = runs[0].R.Ticks / runs[0].R.Days;
        sb.AppendLine($"Auf Nahrungssuche: {P(fTicks, S(r => r.Tally.Ticks))} der Zeit. Je Suchtag {strikes / (fTicks / (double)tpd):0.00} Zugriffe und {catches / (fTicks / (double)tpd):0.00} Fänge. " +
                      $"Suchen beendet (satt): {S(r => r.BoutsEnded)}, Ø {S(r => r.BoutTicksSum) / (double)Math.Max(1, S(r => r.BoutsEnded)) / tpd:0.00} Tage; während der Suche gestorben: {S(r => r.BoutsDied)}.");
        sb.AppendLine();
        sb.AppendLine("| Handlung auf Nahrungssuche | Anteil |");
        sb.AppendLine("|---|---|");
        foreach (var a in Enum.GetValues<ActionKind>())
        {
            long v = runs.Sum(x => x.R.ForagingActions[(int)a]);
            if (v > 0) sb.AppendLine($"| {a} | {P(v, fTicks)} |");
        }
        sb.AppendLine();

        sb.AppendLine("## 3. Energie");
        sb.AppendLine();
        var tally = new HunterTally();
        foreach (var (_, r) in runs) tally.Add(r.Tally);
        double need = tally.Need / animalDays, food = runs[0].R.FoodPerCatch;
        sb.AppendLine($"Eine Beute bringt {food:0.00} Hunger-Einheiten (Nährwert ÷ LifeScale). Verbrauch {need:0.00} je Tag, also {need / food:0.00} Fänge je Tag nötig; " +
                      $"gefangen {tally.Catches / animalDays:0.00} je Tag, verwertet {tally.PreyGained / animalDays:0.00}, Bilanz {(tally.PreyGained + tally.OtherGained - tally.Need) / animalDays:+0.00;-0.00}.");
        sb.AppendLine();

        sb.AppendLine("## 4. Tagesgang");
        sb.AppendLine();
        sb.AppendLine("| Stunde | Jäger wach | jagt | verfolgt Beute | Beute wach | Zugriffe | Fänge |");
        sb.AppendLine("|---|---|---|---|---|---|---|");
        for (int h = 0; h < 24; h++)
        {
            long ht = S(r => r.HunterTicks[h]);
            sb.AppendLine($"| {h:00} | {P(S(r => r.HunterAwake[h]), ht)} | {P(S(r => r.HunterHunting[h]), ht)} | {P(S(r => r.HunterSeesPrey[h]), ht)} | " +
                          $"{P(S(r => r.PreyAwake[h]), S(r => r.PreyTicks[h]))} | {S(r => r.Strikes24[h])} | {S(r => r.Catches24[h])} |");
        }
        return sb.ToString();
    }

    private static string Median(IEnumerable<int> xs)
    {
        var l = xs.OrderBy(x => x).ToList();
        return l.Count == 0 ? "–" : l[l.Count / 2].ToString();
    }
}
