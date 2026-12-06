using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Wenige allgemeine Regeln für alle Pflanzenarten (Bewuchs je Feld, Dichte 0..1 je Art):
/// 1. Eignung = Lebensraum (relative Höhe) × Boden × Feuchte × Licht; Wärme nach örtlicher Temperatur.
/// 2. Logistisches Wachstum, begrenzt durch den freien Platz in der eigenen Wuchsschicht (Boden/Gehölz).
/// 3. Ausbreitung: Diffuse wächst von Nachbarn herein, Seed: reife Bestände säen täglich zufällig aus.
/// 4. Absterben: Grundsterblichkeit, Trockenheit, Überflutung, Frost.
/// </summary>
public sealed class VegetationSystem : ISimSystem
{
    private readonly SimRandom _rng;
    private float[] _groundTotal = Array.Empty<float>(), _canopyTotal = Array.Empty<float>(), _shade = Array.Empty<float>();

    public VegetationSystem(SimRandom rng) => _rng = rng;

    /// <summary>Sterberate pro Tag bei völliger Trockenheit.</summary>
    public float DroughtRate { get; set; } = 0.2f;

    /// <summary>Gewicht fremder Arten beim Platzbedarf (1 = gleich stark wie die eigene Art).</summary>
    public float Competition { get; set; } = 0.6f;

    /// <summary>Startbewuchs gemäß "initial" und "initialChance" der Arten.</summary>
    public static void Seed(World world, IEnumerable<PlantSpecies> species, SimRandom rng)
    {
        var t = world.Terrain;
        foreach (var s in species)
        {
            var pop = new PlantPopulation(s, t.FieldCount);
            for (int i = 0; i < t.FieldCount; i++)
            {
                if (!s.LivesAt(t.Layers[i], t.Elevation(i))) continue;
                float d = s.Initial * (float)rng.NextDouble();
                if (s.InitialChance > 0 && rng.NextDouble() < s.InitialChance)
                    d = Math.Max(d, 0.4f + 0.4f * (float)rng.NextDouble());
                pop.Density[i] = d;
            }
            world.Ecology.Plants.Add(pop);
        }
    }

    /// <summary>Läuft nur jeden n-ten Tick (mit n-fachem Zeitschritt): Boden und Pflanzen ändern sich langsam.</summary>
    public int Interval { get; set; } = 5;
    /// <summary>Versatz innerhalb des Intervalls, damit sich teure Systeme auf verschiedene Ticks verteilen.</summary>
    public int Phase { get; set; }

    public void Tick(World world)
    {
        if (world.Tick % Interval != Phase) return;
        var t = world.Terrain;
        var eco = world.Ecology;
        int n = t.FieldCount;
        float dt = world.Calendar.LifeFraction * Interval; // Lebensuhr: Wachstum und Absterben im Jahreszeiten-Takt
        float temp = eco.Weather.Temperature;
        bool newDay = world.Date.IsNewDay;
        var nb = t.NeighborIndices;
        var occupied = world.Building.Occupied;

        if (_groundTotal.Length != n) { _groundTotal = new float[n]; _canopyTotal = new float[n]; _shade = new float[n]; }
        var plants = eco.Plants;
        // Summen je Feld; die Arten in fester Reihenfolge, damit es bitgleich bleibt
        FieldParallel.For(n, (start, end) => Totals(plants, start, end));

        // Wachstum und Absterben: jede Art liest nur die Summen von oben und schreibt nur ihre eigene Dichte,
        // darum rechnen die Arten parallel. Innerhalb einer Art bleibt die Reihenfolge der Felder, denn
        // die Zuwanderung liest die schon aktualisierten Nachbarn.
        FieldParallel.ForEach(plants.Count, k => Grow(t, eco, plants[k], occupied, dt));

        // Aussaat einmal am Tag, mit Zufall: nacheinander in fester Reihenfolge
        if (!newDay) return;
        foreach (var p in plants)
        {
            var s = p.Species;
            var d = p.Density;
            if (s.Spread.Mode != SpreadMode.Seed) continue;
            for (int i = 0; i < n; i++)
            {
                if (d[i] < s.Spread.Maturity) continue;
                if (eco.MeanTemperature[i] < s.MinTemp) continue;
                if (_rng.NextDouble() >= s.Spread.Chance * world.Calendar.LifeScale * d[i]) continue;
                int j = nb[i * 6 + _rng.Range(0, 6)];
                if (j < 0 || !s.LivesAt(t.Layers[j], t.Elevation(j)) || _canopyTotal[j] > 0.8f) continue;
                if (s.MoistureFit(eco.Moisture[j]) <= 0f) continue;
                if (d[j] < 0.05f) d[j] = 0.05f;
            }
        }
    }

    private void Totals(List<PlantPopulation> plants, int start, int end)
    {
        var ground = _groundTotal;
        var canopyTotal = _canopyTotal;
        var shade = _shade;
        for (int i = start; i < end; i++) { ground[i] = 0f; canopyTotal[i] = 0f; shade[i] = 0f; }
        foreach (var p in plants)
        {
            bool canopy = p.Species.Stratum == Stratum.Canopy;
            var total = canopy ? canopyTotal : ground;
            var density = p.Density;
            float factor = p.Species.Shade;
            for (int i = start; i < end; i++)
            {
                total[i] += density[i];
                if (canopy) shade[i] += density[i] * factor;
            }
        }
    }

    private void Grow(Welt.TerrainGrid t, EcologyState eco, PlantPopulation p, bool[] occupied, float dt)
    {
        var s = p.Species;
        var d = p.Density;
        var total = s.Stratum == Stratum.Ground ? _groundTotal : _canopyTotal;
        var nb = t.NeighborIndices;
        int n = t.FieldCount;

        for (int i = 0; i < n; i++)
        {
            int layer = t.Layers[i];
            float elev = t.Elevation(i);
            if (!s.LivesAt(layer, elev)) { d[i] = 0; continue; }
            if (s.Stratum == Stratum.Canopy && occupied[i]) { d[i] = 0; continue; } // bebaut

            float localTemp = eco.MeanTemperature[i];
            float warmth = Math.Clamp((localTemp - s.MinTemp) / 0.3f, 0f, 1f);
            float frost = localTemp < Calendar.FreezingPoint + 0.05f ? s.FrostDieback : 0f;
            float light = s.Stratum == Stratum.Ground
                ? 1f - Math.Clamp(_shade[i], 0f, 1f) * (1f - s.ShadeTolerance)
                : 1f;
            float moistureFit = s.MoistureFit(eco.Moisture[i]);
            float suit = EcologyState.Fertility(elev) * moistureFit * light;
            // Konkurrenz: die eigene Art zählt voll, andere Arten derselben Wuchsschicht nur anteilig.
            // So können mehrere Arten nebeneinander bestehen, statt dass die stärkste alles verdrängt.
            float free = Math.Max(0f, 1f - d[i] - Competition * (total[i] - d[i]));

            // Wachstum und Zuwanderung von Nachbarn
            float grow = s.Growth * warmth * suit * d[i] * free;
            if (s.Spread.Mode == SpreadMode.Diffuse && s.Spread.Rate > 0)
            {
                float sum = 0;
                for (int k = 0; k < 6; k++) { int j = nb[i * 6 + k]; if (j >= 0) sum += d[j]; }
                grow += s.Spread.Rate * warmth * suit * (sum / 6f) * free;
            }

            // Absterben
            // Trockenstress wächst, je weiter die Feuchte unter dem Minimum liegt; Gehölze wurzeln tiefer.
            float lo = s.Moisture[0];
            float drought = eco.Moisture[i] < lo ? DroughtRate * (1f - eco.Moisture[i] / lo) : 0f;
            if (s.Stratum == Stratum.Canopy) drought *= 0.3f;
            float flood = eco.WaterDepth[i] > s.FloodTolerance ? 0.5f : 0f;
            float death = (s.Mortality + drought + flood + frost) * d[i];

            d[i] = Math.Clamp(d[i] + (grow - death) * dt, 0f, 1f);
        }
    }
}
