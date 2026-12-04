using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Welt;

/// <summary>Einfaches, deterministisches Value-Noise-Gelände (mehrere Oktaven).</summary>
public static class TerrainGenerator
{
    /// <summary>Rohhöhe, unter der eine Kachel unter Wasser liegt.</summary>
    public const float SeaHeight = 0.38f;

    public static TerrainGrid Generate(int width, int height, SimRandom rng, int layerCount = 6)
    {
        var grid = new TerrainGrid(width, height, layerCount);
        const int lattice = 33;
        var octaves = new float[4][];
        for (int o = 0; o < octaves.Length; o++)
        {
            octaves[o] = new float[lattice * lattice];
            for (int i = 0; i < octaves[o].Length; i++) octaves[o][i] = (float)rng.NextDouble();
        }

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            // Rauschen an der echten Feldmitte abtasten, damit das Sechseck-Raster nicht verzerrt.
            var (px, py) = HexCoord.FromOffset(x, y).Center();
            float sum = 0, amp = 1, norm = 0, freq = 4f / Math.Max(width, height);
            for (int o = 0; o < octaves.Length; o++)
            {
                sum += amp * Sample(octaves[o], lattice, px * freq, py * freq);
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            grid[x, y] = sum / norm;
        }
        Quantize(grid);
        return grid;
    }

    /// <summary>Rohe Höhe in Schichten: Wasser = 0, Land = 1..LayerCount-1.</summary>
    private static void Quantize(TerrainGrid g)
    {
        // Das Rauschen liegt meist in [0.25, 0.75]; den Landanteil darauf strecken.
        const float landTop = 0.72f;
        int landLayers = g.LayerCount - 1;
        for (int i = 0; i < g.Heights.Length; i++)
        {
            float h = g.Heights[i];
            if (h < SeaHeight) { g.Layers[i] = TerrainGrid.WaterLayer; continue; }
            float t = (h - SeaHeight) / (landTop - SeaHeight);
            g.Layers[i] = 1 + Math.Clamp((int)(t * landLayers), 0, landLayers - 1);
        }
    }

    private static float Sample(float[] lat, int n, float fx, float fy)
    {
        int x0 = (int)MathF.Floor(fx), y0 = (int)MathF.Floor(fy);
        float tx = Smooth(fx - x0), ty = Smooth(fy - y0);
        float V(int x, int y) => lat[((y % n + n) % n) * n + ((x % n + n) % n)];
        float a = Lerp(V(x0, y0), V(x0 + 1, y0), tx);
        float b = Lerp(V(x0, y0 + 1), V(x0 + 1, y0 + 1), tx);
        return Lerp(a, b, ty);
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
