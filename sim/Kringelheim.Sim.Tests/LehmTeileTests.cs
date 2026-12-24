using System.Numerics;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Sim.Tests;

/// <summary>Lehm im freien Bauen: Klumpen und gestrichene Fläche sind eigene Teilarten mit Lage, Größe und Umriss.</summary>
public class LehmTeileTests
{
    [Fact]
    public void LehmBoden_DecktVonObenAb_LehmWandNicht()
    {
        var outline = new[] { new Vector3(-0.5f, 0.6f, -0.4f), new Vector3(0.5f, 0.6f, -0.4f), new Vector3(0.5f, 0.6f, 0.4f), new Vector3(-0.5f, 0.6f, 0.4f) };
        var floor = CraftPart.ClayLayer(1, new Vector3(0, 0.6f, 0), new Vector3(0.5f, 0, 0), new Vector3(0, 0, 0.4f), 0.02f, outline);
        var wall = CraftPart.ClayLayer(2, new Vector3(0, 0.5f, 1f), new Vector3(0.5f, 0, 0), new Vector3(0, 0.5f, 0), 0.02f, outline);

        Assert.Equal(CraftKind.ClayLayer, floor.Kind);
        Assert.Equal(4, floor.Outline!.Count);
        Assert.Equal(0.6f, floor.HeightAt(0.2f, 0.1f)!.Value, 3);
        Assert.Null(floor.HeightAt(0.8f, 0f));
        Assert.Null(wall.HeightAt(0f, 1f));
        Assert.Equal(0.58f, floor.Bottom, 3);
    }

    [Fact]
    public void LehmKlumpen_IstEinKleinerKasten()
    {
        var lump = CraftPart.Clay(3, new Vector3(0.2f, 0.12f, 0), 0.12f);
        Assert.Equal(CraftKind.Clay, lump.Kind);
        Assert.Equal(0f, lump.Bottom, 3);
        Assert.Null(lump.Outline);
    }
}
