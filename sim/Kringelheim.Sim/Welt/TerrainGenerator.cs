using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Welt;

/// <summary>Einfaches, deterministisches Value-Noise-Gelände (mehrere Oktaven).</summary>
public static class TerrainGenerator
{
    public static TerrainGrid Generate(int width, int height, SimRandom rng)
    {
        var grid = new TerrainGrid(width, height);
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
            float sum = 0, amp = 1, norm = 0, freq = 4f / Math.Max(width, height);
            for (int o = 0; o < octaves.Length; o++)
            {
                sum += amp * Sample(octaves[o], lattice, x * freq, y * freq);
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            grid[x, y] = sum / norm;
        }
        return grid;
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
