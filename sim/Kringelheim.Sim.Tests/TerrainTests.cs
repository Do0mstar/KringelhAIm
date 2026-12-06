using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

public class TerrainTests
{
    [Fact]
    public void Sammelreihenfolge_EnthaeltFeldUndNachbarnAufsteigend()
    {
        var t = new TerrainGrid(9, 7, 25);
        var order = t.GatherOrder;
        var nb = t.NeighborIndices;
        for (int i = 0; i < t.FieldCount; i++)
        {
            var fields = new List<int>();
            for (int k = 0; k < 7; k++)
            {
                int code = order[i * 7 + k];
                if (code == -1) { Assert.All(Enumerable.Range(k, 7 - k), r => Assert.Equal(-1, order[i * 7 + r])); break; }
                if (code == -2) { fields.Add(i); continue; }
                Assert.Equal(i, nb[code]); // Richtung des Nachbarn zeigt auf das Feld
                fields.Add(code / 6);
            }
            var expected = Enumerable.Range(0, 6).Select(d => nb[i * 6 + d]).Where(j => j >= 0).Append(i).OrderBy(j => j);
            Assert.Equal(expected, fields);
        }
    }

    [Fact]
    public void Schichten_LiegenImGueltigenBereich_UndEnthaltenWasserUndLand()
    {
        var t = new World(64, 64, 1337).Terrain;
        Assert.All(t.Layers, l => Assert.InRange(l, 0, t.LayerCount - 1));
        Assert.Contains(t.Layers, l => l == TerrainGrid.WaterLayer);
        Assert.Contains(t.Layers, l => l >= 2);
    }

    [Fact]
    public void Wasser_EntsprichtNiedrigerRohhoehe()
    {
        var t = new World(32, 32, 7).Terrain;
        for (int y = 0; y < t.Height; y++)
        for (int x = 0; x < t.Width; x++)
            Assert.Equal(t[x, y] < TerrainGenerator.SeaHeight, t.IsWater(x, y));
    }

    [Fact]
    public void Kueste_LiegtImSueden_GebirgeImNorden_SeitenSindOffen()
    {
        var t = new World(96, 64, 5).Terrain;
        Assert.Equal(t.LayerCount - 1, t.Layers.Max());
        for (int c = 0; c < t.Width; c++) { Assert.True(t.IsWater(c, t.Height - 1)); Assert.False(t.IsWater(c, 0)); }
        Assert.True(MeanLayer(t, 0, 8) > MeanLayer(t, t.Height / 2 - 4, t.Height / 2 + 4) + 3, "Gebirge deutlich höher als die Mitte");
        // Ost- und Westrand: Land geht über den Rand weiter
        int landWest = 0, landEast = 0;
        for (int r = 0; r < t.Height; r++) { if (!t.IsWater(0, r)) landWest++; if (!t.IsWater(t.Width - 1, r)) landEast++; }
        Assert.True(landWest > t.Height / 2 && landEast > t.Height / 2);
    }

    [Fact]
    public void Meer_HaengtImmerMitDemMeeresrandZusammen()
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3, 1337 })
        {
            var t = new World(96, 64, seed).Terrain;
            var seen = new bool[t.FieldCount];
            var queue = new Queue<int>();
            for (int c = 0; c < t.Width; c++) { int i = (t.Height - 1) * t.Width + c; seen[i] = true; queue.Enqueue(i); }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                for (int d = 0; d < 6; d++)
                {
                    int j = t.NeighborIndices[i * 6 + d];
                    if (j >= 0 && !seen[j] && t.Layers[j] == TerrainGrid.WaterLayer) { seen[j] = true; queue.Enqueue(j); }
                }
            }
            for (int i = 0; i < t.FieldCount; i++)
                if (t.Layers[i] == TerrainGrid.WaterLayer) Assert.True(seen[i], $"Seed {seed}: Binnenmeer auf Feld {i}");
        }
    }

    [Fact]
    public void Ausrichtung_LaesstSichDrehen()
    {
        var profile = LandscapeProfile.CoastAndMountains();
        var t = TerrainGenerator.Generate(64, 48, new SimRandom(3), profile: new LandscapeProfile { SeaSide = Side.West, Landforms = profile.Landforms });
        for (int r = 0; r < t.Height; r++) { Assert.True(t.IsWater(0, r)); Assert.False(t.IsWater(t.Width - 1, r)); }
    }

    private static float MeanLayer(TerrainGrid t, int fromRow, int toRow)
    {
        float sum = 0; int n = 0;
        for (int r = fromRow; r < toRow; r++) for (int c = 0; c < t.Width; c++) { sum += t.LayerAt(c, r); n++; }
        return sum / n;
    }
}
