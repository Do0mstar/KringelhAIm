using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

public class TerrainTests
{
    [Fact]
    public void Schichten_LiegenImGueltigenBereich_UndEnthaltenWasserUndLand()
    {
        var t = new World(64, 64, 1337).Terrain;
        Assert.All(t.Levels, l => Assert.InRange(l, 0, t.LevelCount - 1));
        Assert.Contains(t.Levels, l => l == TerrainGrid.WaterLevel);
        Assert.Contains(t.Levels, l => l >= 2);
    }

    [Fact]
    public void Wasser_EntsprichtNiedrigerRohhoehe()
    {
        var t = new World(32, 32, 7).Terrain;
        for (int y = 0; y < t.Height; y++)
        for (int x = 0; x < t.Width; x++)
            Assert.Equal(t[x, y] < TerrainGenerator.SeaHeight, t.IsWater(x, y));
    }
}
