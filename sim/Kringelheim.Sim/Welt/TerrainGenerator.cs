using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Welt;

/// <summary>Einfaches, deterministisches Value-Noise-Gelände (mehrere Oktaven).</summary>
public static class TerrainGenerator
{
    /// <summary>Rohhöhe, unter der ein Feld unter Wasser liegt.</summary>
    public const float SeaHeight = 0.38f;

    /// <summary>Standard: Wasser (Schicht 0) plus 12 Landschichten; flach genug zum Bauen.</summary>
    public const int DefaultLayerCount = 13;

    /// <summary>
    /// Erzeugt eine begrenzte Insel: Rauschen plus eine zur Mitte ansteigende Maske, am Rand immer Meer.
    /// </summary>
    public static TerrainGrid Generate(int width, int height, SimRandom rng, int layerCount = DefaultLayerCount)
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
                amp *= 0.4f;
                freq *= 2f;
            }
            float noise = sum / norm;

            // Inselmaske: Abstand zur Mitte, 0 in der Mitte, 1 am Rand
            float nx = (x + 0.5f) / width * 2 - 1, ny = (y + 0.5f) / height * 2 - 1;
            float r = MathF.Sqrt(nx * nx + ny * ny);
            float mask = 1 - SmoothStep(0.6f, 1.0f, r);
            grid[x, y] = Math.Clamp(noise * 0.6f + mask * 0.55f - 0.12f, 0f, 1f);
        }
        Smooth(grid, 2);
        Quantize(grid);
        return grid;
    }

    /// <summary>Glättet die Rohhöhen mit den Nachbarfeldern: weniger Einzelbuckel, breitere Ebenen.</summary>
    private static void Smooth(TerrainGrid g, int passes)
    {
        var tmp = new float[g.Heights.Length];
        for (int p = 0; p < passes; p++)
        {
            for (int i = 0; i < tmp.Length; i++)
            {
                float sum = g.Heights[i] * 2; int n = 2;
                for (int d = 0; d < 6; d++) { int j = g.NeighborIndices[i * 6 + d]; if (j >= 0) { sum += g.Heights[j]; n++; } }
                tmp[i] = sum / n;
            }
            Array.Copy(tmp, g.Heights, tmp.Length);
        }
    }

    /// <summary>Exponent der Höhenkurve: je größer, desto breiter und flacher das Tiefland, Berge bleiben steil.</summary>
    public const float Flatness = 2.2f;

    /// <summary>Rohe Höhe in Schichten: Wasser = 0, Land = 1..LayerCount-1.</summary>
    private static void Quantize(TerrainGrid g)
    {
        // Den Landanteil auf alle Schichten strecken; Exponent > 1 macht das Tiefland breiter.
        float landTop = Math.Max(SeaHeight + 0.01f, g.Heights.Max());
        int landLayers = g.LayerCount - 1;
        for (int i = 0; i < g.Heights.Length; i++)
        {
            float h = g.Heights[i];
            if (h < SeaHeight) { g.Layers[i] = TerrainGrid.WaterLayer; continue; }
            float t = MathF.Pow((h - SeaHeight) / (landTop - SeaHeight), Flatness);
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

    private static float SmoothStep(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0f, 1f); return t * t * (3 - 2 * t); }
    private static float Smooth(float t) => t * t * (3 - 2 * t);
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
