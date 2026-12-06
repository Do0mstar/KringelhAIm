using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Fließendes Oberflächenwasser: Regen, Quellen und Schneeschmelze geben Wasser auf die Felder,
/// es fließt zum Nachbarn mit niedrigerer Wasseroberfläche (Boden + Wasser), staut sich in Senken,
/// überflutet und verdunstet. Das Meer nimmt alles auf. Über einen Landrand der Karte fließt Wasser ab,
/// als ginge das Land dahinter auf gleicher Höhe weiter (Bäche verlassen die Karte, Gebirgsränder laufen nicht leer).
/// Alles in Schichthöhen gemessen, damit Terraforming später einfach die Schichten ändert.
/// </summary>
public sealed class HydrologySystem : ISimSystem
{
    public float FlowPerTick { get; set; } = 0.12f;   // Anteil des Höhenunterschieds je Tick und Nachbar
    public float RainDepth { get; set; } = 0.2f;      // Schichthöhen pro Tag bei vollem Regen
    public float SpringRate { get; set; } = 0.8f;     // Schichthöhen pro Tag je Quelle
    public float Evaporation { get; set; } = 0.04f;   // Schichthöhen pro Tag bei Temperatur 1
    public float SnowFall { get; set; } = 0.25f;      // Schneedecke pro Tag bei vollem Schneefall
    public float MeltRate { get; set; } = 3f;         // pro Tag, voll über dem Gefrierpunkt

    private float[] _delta = Array.Empty<float>();
    private readonly float[] _out = new float[6];

    public void Tick(World world)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        var w = eco.WaterDepth;
        var weather = eco.Weather;
        float dt = world.Calendar.DayFraction;
        int n = t.FieldCount;
        if (_delta.Length != n) _delta = new float[n];

        // 1. Zufluss und Verdunstung
        for (int i = 0; i < n; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer) continue;
            float temp = eco.Temperature[i];

            if (weather.Precipitation > 0)
            {
                if (temp < Calendar.FreezingPoint) eco.Snow[i] = Math.Min(1f, eco.Snow[i] + weather.Precipitation * SnowFall * dt);
                else w[i] += weather.Precipitation * RainDepth * dt;
            }

            if (eco.Snow[i] > 0 && temp > Calendar.FreezingPoint)
            {
                float melt = Math.Min(eco.Snow[i], MeltRate * (temp - Calendar.FreezingPoint) * dt);
                eco.Snow[i] -= melt;
                w[i] += melt * 0.3f;
            }

            w[i] = Math.Max(0f, w[i] - Evaporation * temp * dt);
        }
        foreach (int s in eco.Springs) w[s] += SpringRate * dt;

        // 2. Fließen: jedes Feld gibt an tiefere Wasseroberflächen ab, höchstens sein eigenes Wasser
        Array.Clear(_delta);
        Array.Clear(eco.Outflow);
        var nb = t.NeighborIndices;
        for (int i = 0; i < n; i++)
        {
            if (w[i] <= 1e-5f || t.Layers[i] <= TerrainGrid.WaterLayer) continue;
            float si = t.Layers[i] + w[i];
            float total = 0;
            for (int d = 0; d < 6; d++)
            {
                int j = nb[i * 6 + d];
                float sj = j < 0 ? t.Layers[i] : SurfaceOf(t, w, j); // Landrand: Land gleicher Höhe ohne Wasser
                float f = si > sj ? (si - sj) * FlowPerTick : 0f;
                _out[d] = f;
                total += f;
            }
            if (total <= 0) continue;
            float scale = Math.Min(1f, w[i] / total);
            float best = 0; eco.FlowTarget[i] = -1;
            for (int d = 0; d < 6; d++)
            {
                if (_out[d] <= 0) continue;
                float f = _out[d] * scale;
                eco.Outflow[i] += f;
                if (f > best) { best = f; eco.FlowTarget[i] = nb[i * 6 + d]; }
                _delta[i] -= f;
                int j = nb[i * 6 + d];
                if (j >= 0 && t.Layers[j] > TerrainGrid.WaterLayer) _delta[j] += f; // ins Meer oder über den Rand: verschwindet
            }
        }
        for (int i = 0; i < n; i++)
            w[i] = t.Layers[i] <= TerrainGrid.WaterLayer ? EcologyState.SeaLevel : Math.Max(0f, w[i] + _delta[i]);
    }

    private static float SurfaceOf(TerrainGrid t, float[] w, int j) =>
        t.Layers[j] <= TerrainGrid.WaterLayer ? EcologyState.SeaLevel : t.Layers[j] + w[j];

    /// <summary>
    /// Gräbt Mulden ins Tief- und Hügelland, in denen sich Wasser zu Teichen sammelt, und füllt sie
    /// zu Beginn bis zum Rand. Teiche überdauern Trockenzeiten länger als Rinnsale.
    /// </summary>
    public static List<int> DigPonds(World world, SimRandom rng, int count)
    {
        var t = world.Terrain;
        var ponds = new List<int>();
        var candidates = Enumerable.Range(0, t.FieldCount)
            .Where(i => t.Elevation(i) is > 0.1f and < 0.6f && t.CoordOf(i).Spiral(3).All(h => IsLand(t, h))).ToList();
        while (ponds.Count < count && candidates.Count > 0)
        {
            int center = candidates[rng.Range(0, candidates.Count)];
            var c = t.CoordOf(center);
            int rim = c.Spiral(3).Where(h => c.DistanceTo(h) == 3).Min(h => t.Layers[Index(t, h)]);
            if (rim < 2) { candidates.Remove(center); continue; } // Rand zu niedrig: Mulde hielte kein Wasser
            candidates.RemoveAll(i => t.CoordOf(i).DistanceTo(c) < 12);

            foreach (var h in c.Spiral(2))
            {
                int i = Index(t, h);
                int target = Math.Max(1, rim - (c.DistanceTo(h) <= 1 ? 2 : 1));
                if (t.Layers[i] > target) t.ChangeLayer(i, target - t.Layers[i]);
                world.Ecology.WaterDepth[i] = Math.Max(0f, rim - t.Layers[i]);
            }
            ponds.Add(center);
        }
        return ponds;
    }

    private static bool IsLand(TerrainGrid t, HexCoord h)
    {
        var (col, row) = h.ToOffset();
        return t.InBounds(col, row) && t.Layers[row * t.Width + col] > TerrainGrid.WaterLayer;
    }

    private static int Index(TerrainGrid t, HexCoord h)
    {
        var (col, row) = h.ToOffset();
        return row * t.Width + col;
    }

    /// <summary>Wählt Quellen im Bergland: hohe Felder, die nicht direkt nebeneinander liegen.</summary>
    public static void PlaceSprings(World world, SimRandom rng, int count)
    {
        var t = world.Terrain;
        var candidates = Enumerable.Range(0, t.FieldCount)
            .Where(i => t.Elevation(i) is > 0.45f and < 0.85f).ToList();
        for (int k = 0; k < count && candidates.Count > 0; k++)
        {
            int pick = candidates[rng.Range(0, candidates.Count)];
            world.Ecology.Springs.Add(pick);
            var c = t.CoordOf(pick);
            candidates.RemoveAll(i => t.CoordOf(i).DistanceTo(c) < 8);
        }
    }
}
