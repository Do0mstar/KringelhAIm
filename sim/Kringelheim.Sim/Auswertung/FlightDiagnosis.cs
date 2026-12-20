using System.Text;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Auswertung;

/// <summary>
/// Fluchtbefund der Beutetiere (Phase 6, ADR 0024): Fluchtbeginne mit Grund und Abstand, gerannte und gegangene
/// Schritte, Müdigkeit am Ende, Fluchten in Deckung, Ducken, Sackgassen, Wachsamkeit, gemiedene Gefahrenorte und
/// Raubtiermarken, Alarmgeruch und wie oft ein Ziel zwischen zwei Entscheidungen aus der Wahrnehmung verschwindet.
/// Zählt nur mit, verändert nichts und zieht keinen Zufall (wie <see cref="HuntDiagnosis"/>).
/// </summary>
public sealed class FlightDiagnosis : IHuntWatcher
{
    public sealed class SpeciesFlight
    {
        public long AnimalTicks;
        public int FlightStarts, Ended, EndedInCover, EndedByDeath;
        public readonly Dictionary<string, int> StartReasons = new();
        public readonly Dictionary<string, int> EndReasons = new();
        public readonly List<int> StartDistances = new();
        public long FleeTicks, RanSteps, WalkedSteps, CrouchTicks;
        public readonly List<float> TirednessAtEnd = new();
        public int AlertDecisions;
        public long AlertTicks;
        public int DeadEnds, DangerAvoided, MarksAvoided;
        public int FlightsWithAlarm, FlightsWithoutAlarm;
        public int TargetsLostBetween;
    }

    public sealed class Result
    {
        public long Ticks, Days, TicksPerDay;
        public readonly Dictionary<string, SpeciesFlight> Species = new();
        public ulong Checksum;
    }

    private sealed class SeenState
    {
        public string Action = "", Species = "";
        public int Field = -1;
        public bool HasTarget;
        public bool Cornered;
    }

    private readonly Result _r = new();
    private readonly HashSet<string> _preySpecies;
    private readonly Dictionary<int, SeenState> _state = new();
    private HashSet<int> _decided = new();
    private CreatureSystem _cs = null!;

    private FlightDiagnosis(IEnumerable<string> preySpecies)
    {
        _preySpecies = preySpecies.ToHashSet();
        foreach (var s in _preySpecies) _r.Species[s] = new SpeciesFlight();
    }

    /// <summary>Alle Arten, die von einer Tierart gefressen werden (Beute im Fraßnetz).</summary>
    public static IReadOnlyList<string> PreyKinds()
    {
        var animals = CreatureCatalog.DefaultAnimals();
        var prey = new SortedSet<string>();
        foreach (var a in animals)
            if (a.Diet.Prey != null)
                foreach (var p in a.Diet.Prey)
                    if (animals.Any(x => x.Id == p)) prey.Add(p);
        return prey.ToList();
    }

    public static Result Run(int width, int height, ulong seed, int years)
    {
        var sim = SimulationSetup.CreateStandard(width, height, seed, migration: false);
        var w = sim.World;
        var d = new FlightDiagnosis(PreyKinds()) { _cs = sim.Creatures! };
        sim.Creatures!.HuntWatch = d;
        long n = years * w.Calendar.TicksPerYear;
        for (long i = 0; i < n; i++)
        {
            sim.Step();
            d.AfterTick(w);
        }
        d._r.Ticks = n;
        d._r.Days = n / w.Calendar.TicksPerDay;
        d._r.TicksPerDay = w.Calendar.TicksPerDay;
        d._r.Checksum = w.Checksum();
        return d._r;
    }

    private static void Inc(Dictionary<string, int> map, string key) => map[key] = map.GetValueOrDefault(key) + 1;

    private SpeciesFlight? Get(Creature c) =>
        _cs is not null && _preySpecies.Contains(c.Species.Id) ? _r.Species[c.Species.Id] : null;

    public void Decided(World world, Creature c, ActionKind next, in Perception p)
    {
        _decided.Add(c.Id);
        var f = Get(c);
        if (f == null) return;
        string nextName = next.ToString();
        string prevName = c.Action.ToString();
        bool wasFlee = prevName == "Flee";
        bool wasAlert = prevName == "Alert";
        if (nextName == "Flee" && !wasFlee)
        {
            f.FlightStarts++;
            string reason;
            int dist;
            if (p.Threat != null)
            {
                reason = "wahrgenommen";
                dist = p.ThreatDistance;
            }
            else if (p.ThreatScentField >= 0)
            {
                reason = "gerochen";
                dist = -1;
            }
            else
            {
                reason = "erinnert";
                dist = p.ThreatMemoryDistance;
            }
            Inc(f.StartReasons, reason);
            if (dist >= 0) f.StartDistances.Add(dist);
            f.FlightsWithoutAlarm++;
        }
        if (nextName == "Alert" && !wasAlert) f.AlertDecisions++;
    }

    public void Strike(World world, Creature hunter, Creature prey, float chance, bool caught) { }

    private static int Hour(World w) => Math.Clamp((int)(w.TimeOfDay * 24f), 0, 23);

    private void AfterTick(World w)
    {
        var seen = new HashSet<int>();
        foreach (var c in w.Creatures.All)
        {
            if (!c.Alive) continue;
            var f = Get(c);
            if (f == null) continue;
            seen.Add(c.Id);
            f.AnimalTicks++;
            _state.TryGetValue(c.Id, out var prev);
            string action = c.Action.ToString();
            if (action == "Flee") f.FleeTicks++;
            if (action == "Alert") f.AlertTicks++;
            if (prev != null)
            {
                if (prev.Action == "Flee")
                {
                    if (c.Field != prev.Field)
                    {
                        if (c.Ran) f.RanSteps++; else f.WalkedSteps++;
                    }
                    else if (c.TargetCreature == null && CreatureSystem.Cover(w, c.Field) >= _cs.HideCover)
                        f.CrouchTicks++;
                }
                if (action == "Flee" && c.FleeCornerLogged && prev is not { Cornered: true }) f.DeadEnds++;
                if (prev.Action == "Flee" && action != "Flee")
                {
                    f.Ended++;
                    Inc(f.EndReasons, action);
                    if (CreatureSystem.Cover(w, c.Field) >= _cs.HideCover) f.EndedInCover++;
                    f.TirednessAtEnd.Add(c.Tiredness);
                }
                if (!_decided.Contains(c.Id) && prev.HasTarget && c.TargetCreature == null && action == prev.Action
                    && (action == "Hunt" || action == "Flee"))
                    f.TargetsLostBetween++;
            }
            _state[c.Id] = new SeenState { Action = action, Field = c.Field, HasTarget = c.TargetCreature != null, Species = c.Species.Id, Cornered = action == "Flee" && c.FleeCornerLogged };
        }
        // Tiere, die während einer Flucht verschwunden sind (gefressen oder gestorben)
        foreach (var id in _state.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            var prev = _state[id];
            if (prev.Action == "Flee" && _r.Species.TryGetValue(prev.Species, out var f))
            {
                f.Ended++;
                f.EndedByDeath++;
                Inc(f.EndReasons, "gestorben");
            }
            _state.Remove(id);
        }
        _decided.Clear();
    }

    /// <summary>Bericht über mehrere Seeds.</summary>
    public static string Report(IReadOnlyList<(ulong Seed, Result R)> runs, int width, int height, int years)
    {
        var animals = CreatureCatalog.DefaultAnimals();
        var sb = new StringBuilder();
        sb.AppendLine($"# Fluchtbefund: {years} Jahre, Welt {width}×{height}, Seeds {string.Join(", ", runs.Select(r => r.Seed))}, ohne Zuwanderung");
        sb.AppendLine();
        long tpd = runs[0].R.TicksPerDay;
        double animalDays(SpeciesFlight f) => f.AnimalTicks / (double)tpd;
        string P(double a, double b) => b <= 0 ? "–" : $"{a / b:P0}";

        foreach (var sp in runs[0].R.Species.Keys)
        {
            var kind = animals.First(a => a.Id == sp);
            var all = runs.Select(x => x.R.Species[sp]).ToList();
            long S(Func<SpeciesFlight, long> f) => all.Sum(f);
            Dictionary<string, int> D(Func<SpeciesFlight, Dictionary<string, int>> f)
            {
                var m = new Dictionary<string, int>();
                foreach (var x in all) foreach (var (k, v) in f(x)) m[k] = m.GetValueOrDefault(k) + v;
                return m;
            }
            double d = all.Sum(animalDays);
            if (S(f => f.AnimalTicks) == 0) continue;
            var starts = D(f => f.StartReasons);
            var ends = D(f => f.EndReasons);
            var dists = all.SelectMany(f => f.StartDistances).OrderBy(x => x).ToList();
            var tired = all.SelectMany(f => f.TirednessAtEnd).OrderBy(x => x).ToList();
            long steps = S(f => f.RanSteps) + S(f => f.WalkedSteps);
            sb.AppendLine($"## {kind.Name} ({sp})");
            sb.AppendLine();
            sb.AppendLine($"Tiertage {d:0}; Fluchtbeginne {S(f => f.FlightStarts)} ({S(f => f.FlightStarts) / Math.Max(1, d):0.00} je Tag), " +
                          $"davon beendet {S(f => f.Ended)} (in Deckung {P(S(f => f.EndedInCover), S(f => f.Ended))}, " +
                          $"gestorben {S(f => f.EndedByDeath)}).");
            sb.AppendLine($"Startabstand Median {(dists.Count == 0 ? "–" : dists[dists.Count / 2].ToString())} Felder; " +
                          $"Fluchtticks {S(f => f.FleeTicks)} ({P(S(f => f.FleeTicks), S(f => f.AnimalTicks))} der Zeit).");
            sb.AppendLine();
            sb.AppendLine("| Fluchtgrund | Anzahl | Anteil |");
            sb.AppendLine("|---|---|---|");
            foreach (var (k, v) in starts.OrderByDescending(x => x.Value)) sb.AppendLine($"| {k} | {v} | {P(v, starts.Values.Sum())} |");
            sb.AppendLine();
            sb.AppendLine("| Fluchtende | Anzahl | Anteil |");
            sb.AppendLine("|---|---|---|");
            foreach (var (k, v) in ends.OrderByDescending(x => x.Value)) sb.AppendLine($"| {k} | {v} | {P(v, ends.Values.Sum())} |");
            sb.AppendLine();
            sb.AppendLine("| Merkmal | Wert |");
            sb.AppendLine("|---|---|");
            sb.AppendLine($"| gerannte Schritte | {S(f => f.RanSteps)} ({P(S(f => f.RanSteps), steps)}) |");
            sb.AppendLine($"| gegangene Schritte | {S(f => f.WalkedSteps)} ({P(S(f => f.WalkedSteps), steps)}) |");
            sb.AppendLine($"| Müdigkeit am Fluchtende (Median / Mittel) | {(tired.Count == 0 ? "–" : $"{tired[tired.Count / 2]:0.00} / {tired.Average():0.00}")} |");
            sb.AppendLine($"| Ducken (Ticks) | {S(f => f.CrouchTicks)} |");
            sb.AppendLine($"| Sackgassen | {S(f => f.DeadEnds)} |");
            sb.AppendLine($"| Wachsam-Entscheidungen | {S(f => f.AlertDecisions)} |");
            sb.AppendLine($"| Wachsam-Ticks (je Entscheidung) | {S(f => f.AlertTicks)} ({(S(f => f.AlertDecisions) == 0 ? "–" : $"{S(f => f.AlertTicks) / (double)S(f => f.AlertDecisions):0}")}) |");
            sb.AppendLine($"| gemiedene Gefahrenorte | {S(f => f.DangerAvoided)} |");
            sb.AppendLine($"| gemiedene Raubtiermarken | {S(f => f.MarksAvoided)} |");
            sb.AppendLine($"| Fluchten mit / ohne Alarm | {S(f => f.FlightsWithAlarm)} / {S(f => f.FlightsWithoutAlarm)} |");
            sb.AppendLine($"| Ziele zwischen Entscheidungen aus der Wahrnehmung verschwunden | {S(f => f.TargetsLostBetween)} |");
            sb.AppendLine();
        }
        sb.AppendLine("Prüfsummen: " + string.Join(", ", runs.Select(r => $"{r.Seed}: {r.R.Checksum:x16}")));
        return sb.ToString();
    }
}
