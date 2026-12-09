using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Welt;

/// <summary>
/// Erzeugt das Gelände aus einem <see cref="LandscapeProfile"/>: Die Landformen (Hügelland, Gebirge, Küste …)
/// tragen je Feld eine Rohhöhe bei, danach wird geglättet und in Schichten gestuft.
/// </summary>
public static class TerrainGenerator
{
    /// <summary>Rohhöhe, unter der ein Feld unter Wasser liegt.</summary>
    public const float SeaHeight = 0.38f;

    /// <summary>Standard: Wasser (Schicht 0) plus 12 Landschichten; flach genug zum Bauen.</summary>
    public const int DefaultLayerCount = 13;

    /// <summary>Erzeugt die Welt nach <paramref name="profile"/> (Standard: Küste im Süden, Gebirge im Norden).</summary>
    public static TerrainGrid Generate(int width, int height, SimRandom rng, int layerCount = DefaultLayerCount,
        LandscapeProfile? profile = null)
    {
        profile ??= LandscapeProfile.CoastAndMountains();
        var grid = new TerrainGrid(width, height, layerCount);
        var (worldW, worldD) = (width + 0.5f, (height - 1) * 0.8660254f + 1f);
        // Jede Landform bekommt einen eigenen Strom: neue Landformen verschieben die alten nicht.
        for (int k = 0; k < profile.Landforms.Count; k++) profile.Landforms[k].Prepare(rng.Fork((ulong)k + 1), worldW, worldD);

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            // An der echten Feldmitte abtasten, damit das Sechseck-Raster nicht verzerrt.
            var (px, py) = HexCoord.FromOffset(x, y).Center();
            var p = profile.Locate(px + 0.5f, py + 0.5f, worldW, worldD);
            float h = 0;
            foreach (var form in profile.Landforms) h += form.Height(p);
            grid[x, y] = Math.Max(0f, h);
        }
        Smooth(grid, 2);
        Quantize(grid);
        RaiseInlandSea(grid, profile.SeaSide);
        grid.DrainageSalt = rng.Fork(100).NextULong();
        RiverCarver.Carve(grid);
        return grid;
    }

    /// <summary>
    /// Meer gibt es nur, wo es mit dem Meeresrand verbunden ist. Abgeschlossene Senken im Landesinneren werden
    /// zu Land auf Schicht 1: Dort sammelt sich Regenwasser von selbst zu Seen, statt als Meer alles zu schlucken.
    /// </summary>
    private static void RaiseInlandSea(TerrainGrid g, Side seaSide)
    {
        var sea = new bool[g.FieldCount];
        var queue = new Queue<int>();
        for (int i = 0; i < g.FieldCount; i++)
        {
            int col = i % g.Width, row = i / g.Width;
            bool edge = seaSide switch
            {
                Side.South => row == g.Height - 1,
                Side.North => row == 0,
                Side.West => col == 0,
                _ => col == g.Width - 1,
            };
            if (edge && g.Layers[i] == TerrainGrid.WaterLayer) { sea[i] = true; queue.Enqueue(i); }
        }
        var nb = g.NeighborIndices;
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            for (int d = 0; d < 6; d++)
            {
                int j = nb[i * 6 + d];
                if (j >= 0 && !sea[j] && g.Layers[j] == TerrainGrid.WaterLayer) { sea[j] = true; queue.Enqueue(j); }
            }
        }
        for (int i = 0; i < g.FieldCount; i++)
            if (g.Layers[i] == TerrainGrid.WaterLayer && !sea[i])
            {
                g.Layers[i] = 1;
                g.Heights[i] = SeaHeight; // Rohhöhe passend zur Schicht (Land)
                g.Relief[i] = 0f;
            }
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
    public const float Flatness = 1.15f;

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
            g.Relief[i] = Math.Clamp(t * landLayers - (g.Layers[i] - 1), 0f, 0.999f); // Rest innerhalb der Schicht
        }
    }
}
