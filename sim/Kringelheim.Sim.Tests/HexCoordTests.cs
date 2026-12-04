using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

public class HexCoordTests
{
    [Theory]
    [InlineData(0, 0)] [InlineData(3, 4)] [InlineData(7, 5)] [InlineData(0, 9)]
    public void Versatz_HinUndZurueck(int col, int row) =>
        Assert.Equal((col, row), HexCoord.FromOffset(col, row).ToOffset());

    [Fact]
    public void JedesFeld_HatSechsNachbarnImAbstandEins()
    {
        var c = new HexCoord(2, -1);
        var ns = HexCoord.Directions.Select(d => c + d).ToList();
        Assert.Equal(6, ns.Distinct().Count());
        Assert.All(ns, n => Assert.Equal(1, c.DistanceTo(n)));
    }

    [Fact]
    public void Nachbarn_LiegenGleichWeitEntfernt()
    {
        var c = HexCoord.FromOffset(5, 5);
        var (cx, cy) = c.Center();
        foreach (var d in HexCoord.Directions)
        {
            var (nx, ny) = (c + d).Center();
            Assert.Equal(1.0, Math.Sqrt((nx - cx) * (nx - cx) + (ny - cy) * (ny - cy)), 4);
        }
    }

    [Fact]
    public void Randfelder_HabenWenigerNachbarn()
    {
        var t = new World(10, 10, 1).Terrain;
        Assert.Equal(6, t.Neighbors(HexCoord.FromOffset(5, 5)).Count());
        Assert.True(t.Neighbors(HexCoord.FromOffset(0, 0)).Count() < 6);
    }
}
