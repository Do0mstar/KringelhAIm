using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Auswertung;

/// <summary>Trinkwasser in der Landschaft, Tagesmittel einer Jahreszeit.</summary>
/// <param name="Drinkable">Anteil der Landfelder, an denen ein Tier trinken kann.</param>
/// <param name="Far">Anteil der Landfelder, von denen die nächste Trinkstelle mehr als zehn Felder entfernt ist.</param>
/// <param name="MeanDistance">Mittlerer Abstand der Landfelder zur nächsten Trinkstelle in Feldern (Luftlinie).</param>
public sealed record WaterSeason(int Year, Season Season, double Drinkable, double Far, double MeanDistance);

public sealed record ThirstSurveyResult(ulong Seed, ThirstStats Stats, IReadOnlyList<WaterSeason> Water);

/// <summary>Lässt die Standardwelt ohne Zuwanderung laufen und zählt beim Trinken mit (Runner-Modus durst).</summary>
public static class ThirstSurvey
{
    public static ThirstSurveyResult Run(int width, int height, ulong seed, int years)
    {
        var sim = SimulationSetup.CreateStandard(width, height, seed, migration: false);
        var w = sim.World;
        var stats = sim.Creatures!.Thirst = new ThirstStats();
        var water = new List<WaterSeason>();
        double drinkable = 0, far = 0, distance = 0;
        int perSeason = w.Calendar.DaysPerSeason;
        for (int day = 0; day < years * w.Calendar.DaysPerYear; day++)
        {
            var date = w.Date;
            for (int i = 0; i < w.Calendar.TicksPerDay; i++) sim.Step();
            var (d, f, m) = Landscape(w, sim.Creatures);
            drinkable += d; far += f; distance += m;
            if ((day + 1) % perSeason != 0) continue;
            water.Add(new WaterSeason(date.Year + 1, date.Season, drinkable / perSeason, far / perSeason, distance / perSeason));
            drinkable = far = distance = 0;
        }
        return new ThirstSurveyResult(seed, stats, water);
    }

    /// <summary>Breitensuche von allen Trinkstellen aus, auch übers Meer (reiner Abstand, kein Weg).</summary>
    private static (double Drinkable, double Far, double Mean) Landscape(World w, CreatureSystem creatures)
    {
        var t = w.Terrain;
        var dist = new int[t.FieldCount];
        Array.Fill(dist, -1);
        var queue = new Queue<int>();
        for (int i = 0; i < t.FieldCount; i++) if (creatures.CanDrinkAt(w, i)) { dist[i] = 0; queue.Enqueue(i); }
        int wet = queue.Count;
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            for (int d = 0; d < 6; d++)
            {
                int j = t.NeighborIndices[i * 6 + d];
                if (j >= 0 && dist[j] < 0) { dist[j] = dist[i] + 1; queue.Enqueue(j); }
            }
        }
        int land = 0, far = 0; long sum = 0;
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer) continue;
            land++;
            int d = dist[i] < 0 ? t.Width : dist[i];
            sum += d;
            if (d > 10) far++;
        }
        return ((double)wet / land, (double)far / land, (double)sum / land);
    }
}
