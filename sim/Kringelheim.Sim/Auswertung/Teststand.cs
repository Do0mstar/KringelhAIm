using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Sim.Auswertung;

/// <summary>Versuchsaufbau: ein Tier, seine Beute oder sein Futter, sonst nichts.</summary>
/// <param name="Subject">Art des beobachteten Tiers.</param>
/// <param name="Prey">Art der Beutetiere, null = keine.</param>
/// <param name="Plant">Bewuchs, gleichmäßig auf allen Feldern.</param>
/// <param name="Density">Dichte des Bewuchses zu Beginn.</param>
/// <param name="FadeDays">Futter schwindet über so viele Tage gleichmäßig auf null; 0 = es bleibt.</param>
/// <param name="TimeOfDay">Tageszeit festhalten (0..1), null = normaler Tageslauf.</param>
public sealed record TeststandScenario(string Name, string Subject, Season Season, string? Prey = null, int PreyCount = 0,
    string Plant = "wiesengras", float Density = 0.6f, float Hunger = 0.6f, int Days = 10, float FadeDays = 0f, float? TimeOfDay = null);

/// <summary>Messwerte eines Durchgangs. Zeiten in Tagen ab Beginn, null = kam nicht vor.</summary>
public sealed record TeststandRun(HunterTally Tally, bool Survived, double LifeDays, double MeanHunger, double EndHunger,
    double? FirstSighting, double? FirstPursuit, double? FirstCatch, bool HungerFellOnCatch,
    int PreyLeft, int FieldsWalked, double? HungryAt, double? DensityWhenHungry, ulong Checksum);

/// <summary>
/// Isolierter ökologischer Teststand (Phase 0 in docs/plan-jaeger.md): kleine ebene Welt unter festen Bedingungen,
/// um eine Mechanik in Sekunden zu prüfen statt in Jahren. Jahreszeit steht, Wetter aus, keine Fortpflanzung,
/// keine Zuwanderung; Bewuchs wächst nicht nach, Wasser ist überall nah. Geprüft wird, ob die Mechanik wirkt
/// (sehen → verfolgen → fangen → Hunger sinkt), nicht ob das Ökosystem stabil ist.
/// </summary>
public static class Teststand
{
    public const int Size = 48;
    /// <summary>Schicht des ebenen Geländes; liegt im Höhenband aller Arten.</summary>
    private const int Layer = 3;
    /// <summary>Alle so viele Spalten und Zeilen ein flaches Wasserloch, damit Durst keine Rolle spielt.</summary>
    private const int WaterSpacing = 8;

    /// <summary>Die festen Szenarien, jeweils im Sommer und im Winter (dünnes Gras, geschlossene Schneedecke).</summary>
    public static IReadOnlyList<TeststandScenario> Standard()
    {
        var list = new List<TeststandScenario>();
        foreach (var season in new[] { Season.Summer, Season.Winter })
        {
            float grass = season == Season.Winter ? 0.25f : 0.6f;
            list.Add(new("Waldkauz, 20 Feldmäuse, Wiese", "eule", season, "feldmaus", 20, Density: grass));
            foreach (int n in new[] { 5, 10, 20, 40 })
                list.Add(new($"Fuchs, {n} Feldhasen, Wiese", "fuchs", season, "feldhase", n, Density: grass));
            list.Add(new("Baummarder, 20 Eichhörnchen, Laubwald", "marder", season, "eichhoernchen", 20, Plant: "laubbaum"));
            foreach (float d in new[] { 0.6f, 0.3f, 0.2f, 0.1f })
                list.Add(new($"Reh, Wiesengras {d:0.0}", "reh", season, Density: d));
            list.Add(new("Reh, Wiesengras 0,6 schwindet in 5 Tagen", "reh", season, FadeDays: 5f));
        }
        return list;
    }

    /// <summary>Baut die Welt des Szenarios auf. Gleicher Seed, gleicher Verlauf.</summary>
    public static (Simulation Sim, Creature Subject) Create(TeststandScenario s, ulong seed)
    {
        var full = SimulationSetup.CreateStandard(Size, Size, seed, migration: false);
        var w = full.World;
        var t = w.Terrain;
        var eco = w.Ecology;
        w.FixedSeason = s.Season;
        w.FixedTimeOfDay = s.TimeOfDay;

        w.Creatures.All.Clear();
        foreach (var p in eco.Plants) Array.Clear(p.Density);
        foreach (var f in eco.Fish) Array.Clear(f.Density);
        Array.Clear(eco.WaterDepth);
        Array.Fill(eco.Moisture, 0.5f);
        Array.Fill(eco.Snow, s.Season == Season.Winter ? 1f : 0f);
        for (int i = 0; i < t.FieldCount; i++)
        {
            t.SetLayer(i, Layer);
            if (i % Size % WaterSpacing == WaterSpacing / 2 && i / Size % WaterSpacing == WaterSpacing / 2) eco.WaterDepth[i] = 0.1f;
        }
        Array.Fill(eco.Plant(s.Plant)!.Density, s.Density);

        var weather = full.Systems.OfType<WeatherSystem>().First();
        weather.Fixed = true;
        weather.Tick(w);
        var temperature = full.Systems.OfType<TemperatureSystem>().First();
        temperature.Initialize(w);
        var creatures = full.Creatures!;
        creatures.BreedingEnabled = false;
        creatures.Hunters = new HunterStats();

        // Nur Wetter, Temperatur, Geruch und Tiere laufen: Boden, Wasser und Bewuchs bleiben, wie sie gesetzt sind
        var scent = full.Systems.OfType<ScentSystem>().First();
        w.Scent.Clear();
        var sim = new Simulation(w).Add(weather).Add(temperature).Add(scent).Add(creatures);
        sim.Creatures = creatures;

        var species = CreatureCatalog.DefaultAnimals();
        var place = new SimRandom(seed ^ 0x7E57_57A2UL);
        Creature Put(string id, int field, float hunger, float reserve)
        {
            var kind = species.First(a => a.Id == id);
            var c = creatures.Spawn(w, kind, field, kind.Maturity + 1f);
            c.Hunger = hunger; c.Reserve = reserve; c.Thirst = 0f; c.Tiredness = 0.2f;
            w.Creatures.All.Add(c);
            return c;
        }
        var subject = Put(s.Subject, Size / 2 * Size + Size / 2, s.Hunger, 0f); // ohne Reserve, sonst verdeckt sie den Verlauf
        for (int k = 0; k < s.PreyCount; k++) Put(s.Prey!, place.Range(0, t.FieldCount), 0.2f, 0.5f);
        return (sim, subject);
    }

    /// <summary>So viele Ticks nach dem Fang muss der Hunger gesunken sein (Hinlaufen zum Kadaver und erste Bissen).</summary>
    public const int MealTicks = 50;

    public static TeststandRun Run(TeststandScenario s, ulong seed)
    {
        var (sim, c) = Create(s, seed);
        var w = sim.World;
        var stats = sim.Creatures!.Hunters!;
        double perDay = w.Calendar.TicksPerDay;
        var density = w.Ecology.Plant(s.Plant)!.Density;
        double? sighting = null, pursuit = null, firstCatch = null, hungryAt = null, densityThen = null;
        bool fell = false;
        int caughtAt = -1;
        float hungerAtCatch = 0f;
        double hungerSum = 0;
        int lived = 0, walked = 0;
        for (int i = 1; i <= s.Days * w.Calendar.TicksPerDay && c.Alive; i++)
        {
            float fade = s.FadeDays > 0f ? s.Density * Math.Max(0f, 1f - (float)(i / perDay) / s.FadeDays) : s.Density;
            if (s.FadeDays > 0f) for (int f = 0; f < density.Length; f++) density[f] = Math.Min(density[f], fade);
            float hunger = c.Hunger;
            int field = c.Field;
            sim.Step();
            lived++;
            hungerSum += c.Hunger;
            if (c.Field != field) walked++;
            double day = i / perDay;
            if (hungryAt == null && c.Hunger >= 0.9f) { hungryAt = day; densityThen = fade; }
            // Die Beute bleibt als Kadaver liegen: gefressen wird in den Ticks danach
            if (caughtAt > 0 && i == caughtAt + MealTicks) fell = c.Hunger < hungerAtCatch;
            if (firstCatch != null || !stats.Tallies.TryGetValue((s.Subject, s.Season), out var tally)) continue;
            if (tally.Sightings > 0) sighting ??= day;
            if (tally.Pursuits > 0) pursuit ??= day;
            if (tally.Catches > 0) { firstCatch = day; caughtAt = i; hungerAtCatch = hunger; }
        }
        return new TeststandRun(stats.Total(s.Subject), c.Alive, lived / perDay, hungerSum / lived, c.Hunger, sighting, pursuit, firstCatch,
            fell, s.Prey == null ? 0 : w.Creatures.Count(s.Prey), walked, hungryAt, densityThen, w.Checksum());
    }

    /// <summary>Mehrere Durchgänge mit den Seeds 1..n; die Reihenfolge der Ergebnisse ist fest.</summary>
    public static TeststandRun[] RunMany(TeststandScenario s, int repeats)
    {
        var runs = new TeststandRun[repeats];
        Parallel.For(0, repeats, i => runs[i] = Run(s, (ulong)i + 1));
        return runs;
    }
}
