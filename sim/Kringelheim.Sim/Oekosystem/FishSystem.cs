using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Wenige allgemeine Regeln für alle Fischarten (ADR 0015), Bestand je Feld wie der Bewuchs:
/// 1. Lebensraum = passende Gewässerart (Bach, stehendes Wasser, Meer) × Mindesttiefe × Höhenband.
/// 2. Logistisches Wachstum nach Wärme, Zuwanderung aus Nachbarfeldern (Fische schwimmen).
/// 3. Räuber (Hecht) fressen andere Fischarten im selben Feld und wachsen davon.
/// 4. Wird das Wasser zu flach, schwimmt der größte Teil ins tiefste passende Nachbarfeld, der Rest stirbt.
/// 5. Zuzug: leere Gewässer an Mündungen und am Kartenrand bekommen ab und zu neue Fische, abseits davon selten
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
            float free = Math.Max(0f, 1f - here);
            float grow = s.Growth * warmth * here * free;
            if (s.Spread > 0f)
            {
                float sum = 0f;
                for (int k = 0; k < 6; k++) { int j = nb[i * 6 + k]; if (j >= 0) sum += d[j]; }
                grow += s.Spread * warmth * (sum / 6f) * free;
            }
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
                if (d[i] > 0f || !Habitat(t, eco, s, i)) continue;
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
