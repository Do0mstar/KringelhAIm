using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Örtlicher Wind: wie stark der großräumige Wind auf einem Feld ankommt (0 windstill .. etwa 1,6).
/// Kuppen und offenes Wasser liegen frei, Senken geschützt; hinter höherem Gelände und hinter Wald (in
/// Windrichtung gesehen) liegt das Feld im Lee. Rechnet nur aus Gelände, Wasser und Gehölz, ohne Zufall.
/// </summary>
public static class WindField
{
    /// <summary>So weit (in Feldern) wird gegen den Wind nach Hindernissen gesucht.</summary>
    public const int Reach = 5;

    public static void Update(World world, float[] exposure)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        int n = t.FieldCount;
        var nb = t.NeighborIndices;
        float dx = MathF.Cos(eco.Weather.WindDirection), dy = MathF.Sin(eco.Weather.WindDirection);

        // Kronendach je Feld (Wald bremst den Wind)
        var canopy = new float[n];
        foreach (var p in eco.Plants)
            if (p.Species.Stratum == Stratum.Canopy)
                for (int i = 0; i < n; i++) canopy[i] += p.Density[i];

        // Jedes Feld schreibt nur seinen eigenen Wert: parallel und bitgleich
        FieldParallel.For(n, (start, end) =>
        {
            for (int i = start; i < end; i++) Exposure(t, eco, nb, canopy, dx, dy, exposure, i);
        });
    }

    private static void Exposure(TerrainGrid t, EcologyState eco, int[] nb, float[] canopy, float dx, float dy, float[] exposure, int i)
    {
        int layer = t.Layers[i];
        bool water = layer <= TerrainGrid.WaterLayer || eco.WaterDepth[i] > 0.5f;

        // Lage: höher als die Nachbarn = frei, tiefer = geschützt
        float sum = 0; int cnt = 0;
        for (int k = 0; k < 6; k++) { int j = nb[i * 6 + k]; if (j >= 0) { sum += Math.Max(t.Layers[j], TerrainGrid.WaterLayer); cnt++; } }
        float rel = cnt > 0 ? Math.Max(layer, TerrainGrid.WaterLayer) - sum / cnt : 0f;
        float e = water ? 1.3f : Math.Clamp(1f + 0.12f * rel, 0.6f, 1.4f);

        // Lee: Gelände und Wald gegen den Wind; nahe Hindernisse schützen mehr als ferne
        var (cx, cy) = t.CoordOf(i).Center();
        float shelter = 0f;
        for (int d = 1; d <= Reach; d++)
        {
            var (col, row) = HexCoord.FromPoint(cx - dx * d, cy - dy * d).ToOffset();
            if (!t.InBounds(col, row)) break;
            int j = row * t.Width + col;
            float rise = t.Layers[j] - Math.Max(layer, TerrainGrid.WaterLayer); // Schichten höher als hier
            float near = 1f / d;
            if (rise > 0) shelter = Math.Max(shelter, Math.Min(0.7f, 0.18f * rise * near * 2f));
            if (canopy[j] > 0.3f && d <= 3) shelter = Math.Max(shelter, Math.Min(0.5f, 0.45f * canopy[j] * near * 1.5f));
        }
        exposure[i] = e * (1f - shelter);
    }
}
