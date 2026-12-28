using System.Numerics;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Auswertung;

/// <summary>Messwerte eines Durchgangs der Lichtung: was im Lager und was noch draußen liegt.</summary>
/// <param name="Stored">Menge je Gut (Id) auf den Lagerfeldern.</param>
/// <param name="Loose">Menge je Gut (Id) in Stapeln außerhalb des Lagers.</param>
/// <param name="CanopyBefore">Summe der Gehölz-Dichte vor dem Lauf.</param>
/// <param name="CanopyAfter">Summe der Gehölz-Dichte nach dem Lauf (Äste auflesen kostet nur wenig).</param>
public sealed record LichtungRun(IReadOnlyDictionary<string, float> Stored, IReadOnlyDictionary<string, float> Loose,
    int Alive, float CanopyBefore, float CanopyAfter, ulong Checksum)
{
    public float StoredOf(string good) => Stored.GetValueOrDefault(good);
    public float LooseOf(string good) => Loose.GetValueOrDefault(good);
}

/// <summary>
/// Teststand „Lichtung“ (Meilenstein 1, Schritt 1, docs/plan-m1-lagerfeuer.md): eine kleine ebene Waldlichtung mit
/// Teich, darauf die Spielfigur und ein autonomer Förmling mit einem Lager. Ringsum Wald (Äste), Beerensträucher am
/// Rand der Lichtung, Feldsteine auf dem trockenen Boden und am Teich, Fisch im Teich. Das Dorf hat Sammelziele für
/// Äste und Feldsteine (<see cref="GatherGoal"/>). Sommer, festes Wetter, keine Tiere: Geprüft wird, ob die Förmlinge
/// sammeln und tragen, nicht das Ökosystem. Gleicher Seed, gleicher Verlauf.
/// </summary>
public static class Lichtung
{
    public const int Size = 32;
    /// <summary>Schicht des ebenen Bodens.</summary>
    private const int Layer = 3;
    /// <summary>Bis zu diesem Abstand von der Mitte ist die Lichtung offen, danach beginnt der Wald.</summary>
    public const int ClearingRadius = 6;

    /// <summary>Sammelziele, die das Dorf auf der Lichtung anlegen will.</summary>
    public const float BranchTarget = 30f, StoneTarget = 12f;

    /// <summary>Baut die Lichtung auf. Uhrzeit: Mitternacht des ersten Sommertags.</summary>
    public static Simulation Create(ulong seed, double ticksPerSecond = 10)
    {
        var full = SimulationSetup.CreateStandard(Size, Size, seed, ticksPerSecond, migration: false);
        var w = full.World;
        var t = w.Terrain;
        var eco = w.Ecology;
        w.Kind = WorldKind.Clearing;
        w.FixedSeason = Season.Summer;

        w.Creatures.All.Clear();
        foreach (var p in eco.Plants) Array.Clear(p.Density);
        foreach (var f in eco.Fish) Array.Clear(f.Density);
        Array.Clear(eco.WaterDepth);
        Array.Clear(eco.Snow);
        Array.Clear(t.RiverBed);

        var rng = new SimRandom(seed ^ 0x11C7_7A06UL);
        var center = t.CoordOf(Size / 2 * Size + Size / 2);
        var pond = new HexCoord(center.Q + 5, center.R - 3);
        var tree = eco.Plant("laubbaum")!.Density;
        var grass = eco.Plant("wiesengras")!.Density;
        var bush = eco.Plant("beerenstrauch")!.Density;
        var trout = eco.Fish.First(f => f.Species.Id == "bachforelle").Density;
        for (int i = 0; i < t.FieldCount; i++)
        {
            var c = t.CoordOf(i);
            int d = c.DistanceTo(center);
            int dp = c.DistanceTo(pond);
            t.SetLayer(i, dp <= 1 ? Layer - 1 : Layer);
            if (dp <= 1)
            {
                // Teich: Süßwasser zum Trinken, Forellen zum Angeln
                eco.WaterDepth[i] = 0.5f;
                eco.Moisture[i] = 1f;
                trout[i] = 0.5f;
                continue;
            }
            eco.Moisture[i] = dp == 2 ? 0.8f : d <= ClearingRadius ? 0.35f : 0.55f;
            if (d <= ClearingRadius)
            {
                grass[i] = 0.5f;
                if (d >= 4 && rng.NextDouble() < 0.3) bush[i] = 0.6f; // Beerensträucher am Rand der Lichtung
            }
            else
                tree[i] = d == ClearingRadius + 1 ? 0.3f : 0.55f + 0.3f * (float)rng.NextDouble(); // lichter Waldrand, dann dichter Wald
        }

        var weather = full.Systems.OfType<WeatherSystem>().First();
        weather.Fixed = true;
        weather.Tick(w);
        var temperature = full.Systems.OfType<TemperatureSystem>().First();
        temperature.Initialize(w);
        var creatures = full.Creatures!;
        creatures.BreedingEnabled = false;
        var scent = full.Systems.OfType<ScentSystem>().First();
        w.Scent.Clear();

        // Nur Wetter, Feuer, Temperatur, Geruch, Lebewesen und Dorf laufen: Gelände, Wasser und Bewuchs bleiben, wie sie gesetzt sind
        var stats = new Statistics();
        stats.Track("Förmlinge", "Dorf", x => x.Village.Members.Count);
        stats.Track("Äste im Lager", "Dorf", x => x.Stacks.Total(x.Village.StorageFields, g => g.Id == "aeste"));
        stats.Track("Feldsteine im Lager", "Dorf", x => x.Stacks.Total(x.Village.StorageFields, g => g.Id == "feldstein"));
        var fires = creatures.Fires = new Bauen.FireSystem();
        var pottery = creatures.Pottery = new Bauen.PotterySystem(seed);
        var sim = new Simulation(w, ticksPerSecond).Add(weather).Add(fires).Add(temperature).Add(scent).Add(creatures).Add(new SocialSystem(creatures))
            .Add(new VillageSystem()).Add(new CampSystem(creatures)).Add(new Bauen.CraftSystem()).Add(pottery).Add(stats).Add(new LogSystem());
        sim.Creatures = creatures;
        sim.Statistics = stats;

        // Dorf: Lager in der Mitte, Spielfigur daneben, ein Förmling, der von selbst handelt
        var v = w.Village;
        int home = Index(t, center);
        v.HasArrived = true;
        v.Reveal(t, home, Size);
        v.SetStorage(t, home, true);
        w.Stacks.Put(home, GoodsCatalog.Get("beeren"), 250); // genug zu essen: gesammelt wird für die Sammelziele, nicht aus Hunger
        var player = creatures.SpawnFoermling(w, Index(t, center.Neighbor(3)), "Ada", player: true);
        var other = creatures.SpawnFoermling(w, Index(t, center.Neighbor(0)), "Bero");
        foreach (var f in new[] { player, other }) { f.Hunger = 0.1f; f.Thirst = 0.1f; f.Tiredness = 0.1f; }
        v.StorageFood = w.Stacks.Total(v.StorageFields, g => g.IsFood);

        // ein paar Äste und Feldsteine liegen schon herum
        w.Stacks.Put(Index(t, new HexCoord(center.Q - ClearingRadius, center.R + 2)), GoodsCatalog.Get("aeste"), 6);
        w.Stacks.Put(Index(t, new HexCoord(pond.Q - 2, pond.R + 1)), GoodsCatalog.Get("feldstein"), 3);

        v.SetGatherGoal(w, "aeste", BranchTarget);
        v.SetGatherGoal(w, "feldstein", StoneTarget);
        v.Record(w.Tick, $"Lichtung: {player.Name} und {other.Name} wollen {BranchTarget:0} Äste und {StoneTarget:0} Feldsteine im Lager.");
        return sim;
    }

    /// <summary>Zum Spielen: ein paar Tiere, die sich fangen und im Gehege halten lassen (ADR 0026).</summary>
    public static void AddAnimals(Simulation sim, ulong seed)
    {
        var w = sim.World;
        var t = w.Terrain;
        var rng = SimRandom.Derive(seed, 0x6E4E6E);
        var center = t.CoordOf(Size / 2 * Size + Size / 2);
        var fields = Enumerable.Range(0, t.FieldCount).Where(i => t.Layers[i] == Layer && t.CoordOf(i).DistanceTo(center) is >= 5 and <= 9).ToList();
        foreach (var (id, count) in new[] { ("wildschwein", 3), ("feldhase", 4), ("ente", 3) })
        {
            var s = CreatureCatalog.DefaultAnimals().First(a => a.Id == id);
            for (int k = 0; k < count; k++) w.Creatures.All.Add(sim.Creatures!.Spawn(w, s, fields[rng.Range(0, fields.Count)], s.Maturity + 1f + 3f * k));
        }
        sim.Creatures!.BreedingEnabled = true;
    }

    /// <summary>Lässt die Lichtung <paramref name="days"/> Tage laufen.</summary>
    public static LichtungRun Run(ulong seed, float days = 3f)
    {
        var sim = Create(seed);
        var w = sim.World;
        float before = Canopy(w);
        long ticks = (long)(days * w.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++) sim.Step();
        return Measure(w, before);
    }

    /// <summary>
    /// Baut eine Feuerstelle, wie sie ein Spieler basteln würde (ADR 0026): sieben Feldsteine im Kreis, drei Stöcke darin,
    /// zwei Felder neben dem Lager oder auf <paramref name="field"/>. Brennen muss sie noch jemand
    /// (<see cref="Bauen.FireSystem.Kindle"/>). Null, wenn das Feld nicht taugt.
    /// </summary>
    public static Bauen.Spot? BuildFireplace(World w, int? field = null)
    {
        int at = field ?? w.Village.StorageFields[0] + 2;
        return w.Building.CommitCraft(w, at, new[] { at }, FireplaceParts())?.Spots.FirstOrDefault(s => s.Kind == Bauen.SpotKind.Fireplace);
    }

    /// <summary>Teile der Feuerstelle um die Feldmitte: Steine 1–7, Stöcke 11–13.</summary>
    public static List<Bauen.CraftPart> FireplaceParts()
    {
        var parts = new List<Bauen.CraftPart>();
        for (int k = 0; k < 7; k++)
        {
            float a = k * MathF.Tau / 7f;
            parts.Add(Bauen.CraftPart.Stone(1 + k, new Vector3(0.6f * MathF.Cos(a), 0.09f, 0.6f * MathF.Sin(a))));
        }
        for (int k = 0; k < 3; k++)
            parts.Add(Bauen.CraftPart.Stick(11 + k, new Vector3(-0.15f, 0.04f, -0.15f + 0.15f * k), new Vector3(0.15f, 0.04f, -0.1f + 0.1f * k)));
        return parts;
    }

    private static int Index(TerrainGrid t, HexCoord c)
    {
        var (col, row) = c.ToOffset();
        return row * t.Width + col;
    }

    public static LichtungRun Measure(World w, float canopyBefore)
    {
        var stored = new SortedDictionary<string, float>();
        var loose = new SortedDictionary<string, float>();
        foreach (var s in w.Stacks.All)
        {
            var into = w.Village.Storage[s.Field] ? stored : loose;
            into[s.Good.Id] = into.GetValueOrDefault(s.Good.Id) + s.Amount;
        }
        return new LichtungRun(stored, loose, w.Village.Members.Count(m => m.Alive), canopyBefore, Canopy(w), Checksum(w));
    }

    /// <summary>Summe aller Gehölz-Dichten (Bäume und Sträucher).</summary>
    public static float Canopy(World w)
    {
        float sum = 0f;
        foreach (var p in w.Ecology.Plants)
            if (p.Species.Stratum == Stratum.Canopy) sum += p.Density.Sum();
        return sum;
    }

    /// <summary>Prüfsumme der Welt, dazu Stapel und was die Förmlinge tragen (die Welt-Prüfsumme kennt beides nicht).</summary>
    public static ulong Checksum(World w)
    {
        ulong h = w.Checksum();
        void Mix(ulong x) { h ^= x; h *= 1099511628211UL; }
        foreach (var s in w.Stacks.All.OrderBy(s => s.Field).ThenBy(s => s.Good.Id, StringComparer.Ordinal))
        {
            Mix((ulong)s.Field);
            foreach (char ch in s.Good.Id) Mix(ch);
            Mix((ulong)BitConverter.SingleToInt32Bits(s.Amount));
        }
        foreach (var f in w.Village.Members)
        {
            Mix((ulong)f.Id);
            Mix((ulong)BitConverter.SingleToInt32Bits(f.CarriedAmount));
        }
        return h;
    }
}
