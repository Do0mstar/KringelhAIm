using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Wenige allgemeine Regeln für alle Fischarten (ADR 0015), Bestand je Feld wie der Bewuchs:
/// 1. Lebensraum = passende Gewässerart (Bach, stehendes Wasser, Meer) × Mindesttiefe × Höhenband.
/// 2. Logistisches Wachstum nach Wärme, Zuwanderung aus Nachbarfeldern (Fische schwimmen).
/// 3. Räuber (Hecht) fressen andere Fischarten im selben Feld und wachsen davon.
/// 4. Wird das Wasser zu flach, schwimmt der größte Teil ins tiefste passende Nachbarfeld, der Rest stirbt.
/// 5. Fischgründe: Nicht jedes Gewässer trägt gleich viel. Ein Rauschen aus dem Seed legt je Art fest, wo viel Fisch
///    leben kann; bei Meeresfischen zieht es mit den Jahreszeiten weiter (Schwärme).
/// 6. Zuzug: leere Gewässer an Mündungen und am Kartenrand bekommen ab und zu neue Fische, abseits davon selten
///    (Laich, den Wasservögel verschleppen).
/// </summary>
public sealed class FishSystem : ISimSystem
{
    private readonly SimRandom _rng;

    public FishSystem(SimRandom rng) => _rng = rng;

    /// <summary>Läuft nur jeden n-ten Tick (mit n-fachem Zeitschritt): Fischbestände ändern sich langsam.</summary>
    public int Interval { get; set; } = 5;
    /// <summary>Versatz innerhalb des Intervalls (Bewuchs 0, Feuchte 2).</summary>
    public int Phase { get; set; } = 4;
    /// <summary>Anteil des Bestands, der bei zu flachem Wasser ins tiefste passende Nachbarfeld schwimmt.</summary>
    public float FleeShare { get; set; } = 0.8f;
    /// <summary>Chance je Tag, dass ein leeres Gewässerfeld an Mündung oder Kartenrand Fische bekommt.</summary>
    public float ArrivalChance { get; set; } = 0.05f;
    /// <summary>Chance je Tag für ein leeres Gewässerfeld abseits davon (verschleppter Laich).</summary>
    public float StrayChance { get; set; } = 0.002f;
    /// <summary>Dichte, mit der zugezogene Fische beginnen.</summary>
    public float ArrivalDensity { get; set; } = 0.05f;

    /// <summary>Gewässerart eines Felds, oder None ohne offenes Wasser.</summary>
    public static WaterKind KindAt(TerrainGrid t, EcologyState eco, int i)
    {
        if (t.Layers[i] <= TerrainGrid.WaterLayer) return WaterKind.Sea;
        if (eco.WaterDepth[i] <= 0f) return WaterKind.None;
        return eco.IsStream(i) ? WaterKind.Stream : WaterKind.Still;
    }

    /// <summary>Kann die Art auf diesem Feld leben?</summary>
    public static bool Habitat(TerrainGrid t, EcologyState eco, FishSpecies s, int i)
    {
        var kind = KindAt(t, eco, i);
        if ((kind & s.Kinds) == 0) return false;
        if (kind != WaterKind.Sea && eco.WaterDepth[i] < s.MinDepth) return false;
        return s.LivesAtElevation(t.Elevation(i));
    }

    /// <summary>Startbestand gemäß "initial" und "initialChance" der Arten, dort, wo schon tiefes Wasser ist.</summary>
    public static void Seed(World world, IEnumerable<FishSpecies> species, SimRandom rng)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        foreach (var s in species)
        {
            var pop = new FishPopulation(s, t.FieldCount);
            for (int i = 0; i < t.FieldCount; i++)
            {
                if (!Habitat(t, eco, s, i)) continue;
                if (rng.NextDouble() >= s.InitialChance) continue;
                pop.Density[i] = s.Initial * (0.5f + 0.5f * (float)rng.NextDouble());
            }
            eco.Fish.Add(pop);
            UpdateCapacity(world, pop, eco.Fish.Count);
            for (int i = 0; i < t.FieldCount; i++) pop.Density[i] = Math.Min(pop.Density[i], pop.Capacity[i]);
        }
    }

    public void Tick(World world)
    {
        if (world.Tick % Interval != Phase) return;
        var t = world.Terrain;
        var eco = world.Ecology;
        var fish = eco.Fish;
        if (fish.Count == 0) return;
        float dt = world.Calendar.LifeFraction * Interval; // Lebensuhr wie der Bewuchs
        if (world.Date.IsNewDay || fish.Exists(f => f.Capacity.Length != t.FieldCount))
            for (int k = 0; k < fish.Count; k++) UpdateCapacity(world, fish[k], k + 1);

        // Jede Art schreibt nur ihre eigene Dichte; innerhalb einer Art in fester Feldreihenfolge
        FieldParallel.ForEach(fish.Count, k => Grow(t, eco, fish[k], dt));
        // Räuber und Beute im selben Feld: jedes Feld für sich, die Arten in fester Reihenfolge
        if (fish.Exists(f => f.Species.Hunts))
            FieldParallel.For(t.FieldCount, (start, end) => Predation(eco, fish, dt, start, end));

        if (world.Date.IsNewDay) Arrive(t, eco, fish);
    }

    private void Grow(TerrainGrid t, EcologyState eco, FishPopulation pop, float dt)
    {
        var s = pop.Species;
        var d = pop.Density;
        var nb = t.NeighborIndices;
        var depth = eco.WaterDepth;
        int n = t.FieldCount;
        float strand = Math.Min(1f, s.StrandRate * dt);

        for (int i = 0; i < n; i++)
        {
            float here = d[i];
            if (!Habitat(t, eco, s, i))
            {
                if (here <= 0f) continue;
                // zu flach oder falsches Gewässer: ins tiefste passende Nachbarfeld ausweichen
                int best = -1;
                float bestDepth = -1f;
                for (int k = 0; k < 6; k++)
                {
                    int j = nb[i * 6 + k];
                    if (j < 0 || !Habitat(t, eco, s, j)) continue;
                    float dj = t.Layers[j] <= TerrainGrid.WaterLayer ? 10f : depth[j];
                    if (dj > bestDepth) { bestDepth = dj; best = j; }
                }
                if (best >= 0)
                {
                    float move = Math.Min(here * FleeShare, 1f - d[best]);
                    d[best] += move;
                    here -= move;
                }
                here -= here * strand;
                d[i] = here < 0.001f ? 0f : here;
                continue;
            }

            float warmth = Math.Clamp((eco.MeanTemperature[i] - s.MinTemp) / 0.3f, 0f, 1f);
            float cap = pop.Capacity[i];
            // über der Tragfähigkeit (Fischgrund zieht weiter): der Überschuss wandert ab oder stirbt
            float free = cap > 0.001f ? Math.Max(-1f, 1f - here / cap) : -1f;
            float grow = s.Growth * warmth * here * free;
            if (s.Spread > 0f)
            {
                float sum = 0f;
                for (int k = 0; k < 6; k++) { int j = nb[i * 6 + k]; if (j >= 0) sum += d[j]; }
                grow += s.Spread * warmth * (sum / 6f) * free;
            }
            if (free < 0f) grow = s.Growth * here * free; // schrumpft zur Tragfähigkeit hin
            float death = s.Mortality * here;
            d[i] = Math.Clamp(here + (grow - death) * dt, 0f, 1f);
        }
    }

    private static void Predation(EcologyState eco, List<FishPopulation> fish, float dt, int start, int end)
    {
        foreach (var hunter in fish)
        {
            var hs = hunter.Species;
            if (!hs.Hunts) continue;
            var hd = hunter.Density;
            foreach (var prey in fish)
            {
                if (!hs.Prey!.TryGetValue(prey.Species.Id, out float pref) || pref <= 0f) continue;
                var pd = prey.Density;
                for (int i = start; i < end; i++)
                {
                    if (hd[i] <= 0f || pd[i] <= 0f) continue;
                    float eaten = Math.Min(pd[i], hs.PreyRate * pref * hd[i] * pd[i] * dt);
                    pd[i] -= eaten;
                    hd[i] = Math.Min(1f, hd[i] + eaten * hs.Conversion * (1f - hd[i]));
                }
            }
        }
    }

    /// <summary>Größe eines Fischgrunds in Feldern (Rasterweite des Rauschens).</summary>
    public const float GroundSize = 9f;

    /// <summary>
    /// Tragfähigkeit je Feld aus einem glatten Rauschen über die Welt (fest aus Seed und Art), bei Drift mit der Zeit
    /// verschoben. Patchiness 0 = überall 1; 1 = nur etwa ein Viertel der Gewässer trägt Fisch.
    /// </summary>
    internal static void UpdateCapacity(World world, FishPopulation pop, int salt)
    {
        var t = world.Terrain;
        int n = t.FieldCount;
        if (pop.Capacity.Length != n) pop.Capacity = new float[n];
        var cap = pop.Capacity;
        var s = pop.Species;
        if (s.Patchiness <= 0f) { Array.Fill(cap, 1f); return; }
        float seasons = (float)world.Tick / (world.Calendar.TicksPerDay * world.Calendar.DaysPerSeason);
        float shift = s.Drift * seasons;
        ulong seed = world.Seed * 0x9E3779B97F4A7C15UL + (ulong)salt * 0xBF58476D1CE4E5B9UL;
        float p = s.Patchiness;
        for (int i = 0; i < n; i++)
        {
            var (x, y) = t.CoordOf(i).Center();
            float v = Noise((x + shift) / GroundSize, (y + 0.4f * shift) / GroundSize, seed);
            // je fleckiger, desto höher die Schwelle; weicher Rand, in der Mitte eines Fischgrunds am dichtesten
            float lo = 0.6f * p;
            cap[i] = Math.Clamp((v - lo) / 0.25f, 0f, 1f) * (0.4f + 0.6f * v);
        }
    }

    /// <summary>Glattes Wertrauschen 0..1 auf einem Quadratgitter, deterministisch aus dem Seed.</summary>
    private static float Noise(float x, float y, ulong seed)
    {
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        float a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed), c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
        return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
    }

    private static float Hash(int x, int y, ulong seed)
    {
        ulong h = seed ^ ((ulong)(uint)x * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)y * 0xC2B2AE3D27D4EB4FUL);
        h ^= h >> 31; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 29; h *= 0x94D049BB133111EBUL; h ^= h >> 32;
        return (h & 0xFFFFFF) / (float)0xFFFFFF;
    }

    /// <summary>Zuzug in leere Gewässer: an Mündungen und am Kartenrand öfter, sonst selten.</summary>
    private void Arrive(TerrainGrid t, EcologyState eco, List<FishPopulation> fish)
    {
        var nb = t.NeighborIndices;
        int n = t.FieldCount;
        foreach (var pop in fish)
        {
            var s = pop.Species;
            var d = pop.Density;
            for (int i = 0; i < n; i++)
            {
                if (d[i] > 0f || pop.Capacity[i] < 0.2f || !Habitat(t, eco, s, i)) continue;
                bool gate = false;
                for (int k = 0; k < 6 && !gate; k++)
                {
                    int j = nb[i * 6 + k];
                    gate = j < 0 || (t.Layers[j] <= TerrainGrid.WaterLayer && t.Layers[i] > TerrainGrid.WaterLayer);
                }
                if (_rng.NextDouble() < (gate ? ArrivalChance : StrayChance)) d[i] = ArrivalDensity;
            }
        }
    }
}
