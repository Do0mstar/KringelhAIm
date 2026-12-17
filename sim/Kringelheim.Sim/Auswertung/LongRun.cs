using System.Diagnostics;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Auswertung;

/// <summary>Einstellungen für einen Langzeitlauf ohne Bildschirm.</summary>
public sealed record LongRunOptions(
    int Width = 96,
    int Height = 96,
    ulong Seed = 1,
    int Years = 20,
    bool Migration = true,
    bool MeasureTimings = false,
    string? LogDirectory = null); // Ereignis-Log in rollende Dateien dieses Ordners, je Lauf eigene Dateien

/// <summary>Verlauf einer Tierart über den ganzen Lauf, einmal pro Tag gemessen.</summary>
public sealed record SpeciesRecord(string Id, string Name, int Start, int Min, int Max, double Mean, int End,
    int DaysExtinct, int Extinctions, float? FirstExtinctionYear, int Births,
    IReadOnlyDictionary<Lebewesen.DeathCause, int> Deaths)
{
    public bool Survived => End > 0;
    /// <summary>Summe der täglichen Bestände, Bezugsgröße für Raten (<see cref="Rates"/>).</summary>
    public double AnimalDays { get; init; }
    /// <summary>Tag seit Start (ab 1), an dem der Bestand zum ersten Mal auf 0 fiel.</summary>
    public int? FirstExtinctionDay { get; init; }
    /// <summary>Tag seit Start, ab dem die Art bis zum Ende fehlt; null, wenn sie am Ende lebt.</summary>
    public int? FinalExtinctionDay { get; init; }
    /// <summary>Wie oft die Art nach einem Aussterben wieder auftauchte (Zuwanderung).</summary>
    public int Reappearances { get; init; }
}

/// <summary>Bewuchs einer Pflanzenart (Summe der Dichte über alle Felder), einmal pro Tag gemessen.</summary>
public sealed record PlantRecord(string Id, string Name, float Start, float Min, float End, float? GoneYear);

/// <summary>
/// Bilanz einer Tierart über eine Jahreszeit, Bestand einmal am Tag gezählt. Geburten, Tode und Zuzüge zählt die
/// Simulation unabhängig vom Bestand; <see cref="Gap"/> prüft beides gegeneinander.
/// </summary>
public sealed record SpeciesSeason(string Id, int Year, Season Season, int Start, int Min, int Max, double Mean, int End, int DaysExtinct,
    int Births, int Arrivals, int Departures, IReadOnlyDictionary<Lebewesen.DeathCause, int> Deaths)
{
    /// <summary>Kontrollrechnung: (Ende − Anfang) − (Geburten − Tode + Zuzüge − Abgänge). Ungleich 0 heißt: zuerst die Zählung prüfen.</summary>
    public int Gap => End - Start - (Births - Deaths.Values.Sum() + Arrivals - Departures);
    /// <summary>Summe der täglichen Bestände in dieser Jahreszeit (= Mittel × Tage).</summary>
    public double AnimalDays { get; init; }
}

/// <summary>Bewuchs einer Pflanzenart über eine Jahreszeit (Summe der Dichte). Zuwachs ist netto, also nach natürlichem Absterben.</summary>
public sealed record PlantSeason(string Id, int Year, Season Season, float Start, float End, double Grazed)
{
    public double NetGrowth => End - Start + Grazed;
}

/// <summary>Ergebnis eines Langzeitlaufs: Tierbestände, Zuwanderungen und optional Zeit je System.</summary>
public sealed record LongRunResult(LongRunOptions Options, IReadOnlyList<SpeciesRecord> Species,
    IReadOnlyList<PlantRecord> Plants, int Arrivals,
    long Ticks, double Seconds, IReadOnlyList<(string System, double MsPerTick)> Timings)
{
    public double MsPerTick => Ticks == 0 ? 0 : Seconds * 1000 / Ticks;
    public int Survivors => Species.Count(s => s.Survived);
    /// <summary>Bilanz je Art, Jahr und Jahreszeit.</summary>
    public IReadOnlyList<SpeciesSeason> Seasons { get; init; } = Array.Empty<SpeciesSeason>();
    public IReadOnlyList<PlantSeason> PlantSeasons { get; init; } = Array.Empty<PlantSeason>();
    /// <summary>Prüfsumme der Welt am Ende; gleiche Regeln und Daten ergeben denselben Wert.</summary>
    public ulong Checksum { get; init; }
    /// <summary>Tage je Jahr des Kalenders, um Tage seit Start in Jahr und Tag umzurechnen.</summary>
    public int DaysPerYear { get; init; } = 60;
}

/// <summary>
/// Lässt die Standard-Simulation über viele Jahre laufen und fasst die Tierbestände zusammen.
/// Gedacht, um Balancing messbar zu machen: gleiche Seeds, mit und ohne Zuwanderung vergleichen.
/// </summary>
public static class LongRun
{
    public static LongRunResult Run(LongRunOptions o, Action<int>? onYear = null)
    {
        var sim = SimulationSetup.CreateStandard(o.Width, o.Height, o.Seed, migration: o.Migration);
        if (o.MeasureTimings) sim.EnableTimings();
        using var logFile = o.LogDirectory == null ? null
            : new RollingFileLog(o.LogDirectory, $"lauf-seed{o.Seed}-zuwanderung-{(o.Migration ? "an" : "aus")}");
        sim.World.Log.Sink = logFile;
        var w = sim.World;
        var species = Lebewesen.CreatureCatalog.DefaultAnimals().Select(a => (a.Id, a.Name)).ToList();
        int n = species.Count;
        var start = new int[n];
        var min = new int[n];
        var max = new int[n];
        var sum = new double[n];
        var daysExtinct = new int[n];
        var extinctions = new int[n];
        var firstExtinct = new float?[n];
        var last = new int[n];
        var trackers = new ExtinctionTracker[n];
        for (int k = 0; k < n; k++)
        {
            start[k] = last[k] = min[k] = max[k] = w.Creatures.Count(species[k].Id);
            trackers[k] = new ExtinctionTracker(start[k]);
        }

        var plants = w.Ecology.Plants;
        var plantStart = plants.Select(p => p.Density.Sum()).ToArray();
        var plantMin = (float[])plantStart.Clone();
        var plantLast = (float[])plantStart.Clone();
        var plantGone = new float?[plants.Count];

        var seasons = new List<SpeciesSeason>();
        var plantSeasons = new List<PlantSeason>();
        var seasonStart = (int[])start.Clone();
        var seasonMin = (int[])start.Clone();
        var seasonMax = (int[])start.Clone();
        var seasonSum = new double[n];
        var seasonEmpty = new int[n];
        var births = new Dictionary<string, int>();
        var arrived = new Dictionary<string, int>();
        var deaths = new Dictionary<(string Species, Lebewesen.DeathCause Cause), int>();
        var plantSeasonStart = (float[])plantStart.Clone();
        var grazed = new double[plants.Count];

        // Schließt eine Jahreszeit ab: Zählerstände minus Stand am Anfang der Jahreszeit
        void CloseSeason(int index)
        {
            int year = index / 4 + 1;
            var season = (Season)(index % 4);
            for (int k = 0; k < n; k++)
            {
                string id = species[k].Id;
                int b = w.Creatures.BirthCounts.GetValueOrDefault(id), a = w.Creatures.ArrivalCounts.GetValueOrDefault(id);
                var died = w.Creatures.DeathCounts.Where(d => d.Key.Species == id)
                    .ToDictionary(d => d.Key.Cause, d => d.Value - deaths.GetValueOrDefault(d.Key));
                seasons.Add(new SpeciesSeason(id, year, season, seasonStart[k], seasonMin[k], seasonMax[k], seasonSum[k] / w.Calendar.DaysPerSeason,
                    last[k], seasonEmpty[k], b - births.GetValueOrDefault(id), a - arrived.GetValueOrDefault(id), 0, died) { AnimalDays = seasonSum[k] });
                births[id] = b;
                arrived[id] = a;
                seasonStart[k] = last[k];
                seasonMin[k] = int.MaxValue;
                seasonMax[k] = seasonEmpty[k] = 0;
                seasonSum[k] = 0;
            }
            foreach (var d in w.Creatures.DeathCounts) deaths[d.Key] = d.Value;
            for (int p = 0; p < plants.Count; p++)
            {
                plantSeasons.Add(new PlantSeason(plants[p].Species.Id, year, season, plantSeasonStart[p], plantLast[p], plants[p].Grazed - grazed[p]));
                plantSeasonStart[p] = plantLast[p];
                grazed[p] = plants[p].Grazed;
            }
        }

        long ticksPerDay = w.Calendar.TicksPerDay;
        long total = (long)o.Years * w.Calendar.TicksPerYear;
        int days = 0;
        var counts = new Dictionary<string, int>(n);
        var watch = Stopwatch.StartNew();
        for (long i = 1; i <= total; i++)
        {
            sim.Step();
            if (i % ticksPerDay != 0) continue;

            // Einmal pro Tag zählen: ein Durchlauf über alle Tiere statt einer Zählung je Art
            counts.Clear();
            foreach (var c in w.Creatures.All) counts[c.Species.Id] = counts.GetValueOrDefault(c.Species.Id) + 1;
            days++;
            for (int k = 0; k < n; k++)
            {
                int c = counts.GetValueOrDefault(species[k].Id);
                min[k] = Math.Min(min[k], c);
                max[k] = Math.Max(max[k], c);
                sum[k] += c;
                seasonMin[k] = Math.Min(seasonMin[k], c);
                seasonMax[k] = Math.Max(seasonMax[k], c);
                seasonSum[k] += c;
                if (c == 0) seasonEmpty[k]++;
                trackers[k].Count(days, c);
                if (c == 0)
                {
                    daysExtinct[k]++;
                    if (last[k] > 0)
                    {
                        extinctions[k]++;
                        firstExtinct[k] ??= (float)i / w.Calendar.TicksPerYear;
                    }
                }
                last[k] = c;
            }
            for (int p = 0; p < plants.Count; p++)
            {
                float d = plants[p].Density.Sum();
                plantMin[p] = Math.Min(plantMin[p], d);
                plantLast[p] = d;
                // "Verschwunden": unter 1 % des Startbewuchses
                if (d < plantStart[p] * 0.01f) plantGone[p] ??= (float)i / w.Calendar.TicksPerYear;
            }
            if (days % w.Calendar.DaysPerSeason == 0) CloseSeason(days / w.Calendar.DaysPerSeason - 1);
            if (i % w.Calendar.TicksPerYear == 0) onYear?.Invoke((int)(i / w.Calendar.TicksPerYear));
        }
        watch.Stop();

        var records = new List<SpeciesRecord>(n);
        for (int k = 0; k < n; k++)
            records.Add(new SpeciesRecord(species[k].Id, species[k].Name, start[k], min[k], max[k],
                days == 0 ? start[k] : sum[k] / days, last[k], daysExtinct[k], extinctions[k], firstExtinct[k],
                w.Creatures.BirthCounts.GetValueOrDefault(species[k].Id),
                w.Creatures.DeathCounts.Where(d => d.Key.Species == species[k].Id)
                    .ToDictionary(d => d.Key.Cause, d => d.Value))
            {
                AnimalDays = sum[k], FirstExtinctionDay = trackers[k].FirstDay, FinalExtinctionDay = trackers[k].FinalDay,
                Reappearances = trackers[k].Reappearances,
            });

        var timings = new List<(string, double)>();
        if (sim.SystemTimings is { } t)
        {
            double msPerStopwatchTick = 1000.0 / Stopwatch.Frequency;
            for (int s = 0; s < t.Length; s++)
                timings.Add((sim.Systems[s].GetType().Name, total == 0 ? 0 : t[s] * msPerStopwatchTick / total));
        }

        var plantRecords = plants.Select((p, k) =>
            new PlantRecord(p.Species.Id, p.Species.Name, plantStart[k], plantMin[k], plantLast[k], plantGone[k])).ToList();

        int arrivals = sim.Systems.OfType<Lebewesen.MigrationSystem>().Sum(m => m.Arrivals);
        return new LongRunResult(o, records, plantRecords, arrivals, total, watch.Elapsed.TotalSeconds, timings)
            { Seasons = seasons, PlantSeasons = plantSeasons, Checksum = w.Checksum(), DaysPerYear = w.Calendar.DaysPerYear };
    }
}
