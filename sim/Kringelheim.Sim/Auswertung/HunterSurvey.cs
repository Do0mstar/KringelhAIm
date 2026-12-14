using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Auswertung;

/// <summary>Zähler je Jägerart aus einem Lauf, dazu die mittlere Zahl der Jäger und ihrer Beutetiere je Jahreszeit.</summary>
public sealed record HunterSurveyResult(ulong Seed, HunterStats Stats,
    IReadOnlyDictionary<(string Species, Season Season), (double Hunters, double Prey)> Counts);

/// <summary>Lässt die Standardwelt ohne Zuwanderung laufen und zählt bei den Jägern mit (Runner-Modus jaeger).</summary>
public static class HunterSurvey
{
    public static HunterSurveyResult Run(int width, int height, ulong seed, int years)
    {
        var sim = SimulationSetup.CreateStandard(width, height, seed, migration: false);
        var w = sim.World;
        var stats = sim.Creatures!.Hunters = new HunterStats();
        var hunters = CreatureCatalog.DefaultAnimals().Where(a => a.Diet.Hunts).ToList();
        var sums = new Dictionary<(string, Season), (double Hunters, double Prey, int Days)>();
        for (long i = 1; i <= years * w.Calendar.TicksPerYear; i++)
        {
            var season = w.Date.Season;
            sim.Step();
            if (i % w.Calendar.TicksPerDay != 0) continue;
            var counts = w.Creatures.All.GroupBy(c => c.Species.Id).ToDictionary(g => g.Key, g => g.Count());
            foreach (var h in hunters)
            {
                var s = sums.GetValueOrDefault((h.Id, season));
                sums[(h.Id, season)] = (s.Hunters + counts.GetValueOrDefault(h.Id), s.Prey + h.Diet.Prey!.Sum(p => counts.GetValueOrDefault(p)), s.Days + 1);
            }
        }
        return new HunterSurveyResult(seed, stats, sums.ToDictionary(x => x.Key, x => (x.Value.Hunters / x.Value.Days, x.Value.Prey / x.Value.Days)));
    }
}
