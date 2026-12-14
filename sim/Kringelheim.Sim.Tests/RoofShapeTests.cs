using Kringelheim.Sim.Bauen;

namespace Kringelheim.Sim.Tests;

public class RoofShapeTests
{
    private static HashSet<GridCell> Cells(params string[] rows)
    {
        var s = new HashSet<GridCell>();
        for (int z = 0; z < rows.Length; z++)
            for (int x = 0; x < rows[z].Length; x++)
                if (rows[z][x] == '#') s.Add(new GridCell(x, z));
        return s;
    }

    [Fact]
    public void Rechteck_HatWalmdachMitFirstInDerMitte()
    {
        var c = Cells("####", "####");
        Assert.Equal(0f, RoofShape.Height(c, 0, 1));          // Traufe
        Assert.Equal(1f, RoofShape.Height(c, 2, 1));          // First
        Assert.Equal(1f, RoofShape.Height(c, 1, 1));          // First reicht bis zum Walm
        Assert.Equal(0.5f, RoofShape.Height(c, 0.5f, 1));     // Walmfläche
        Assert.Equal(0.5f, RoofShape.Height(c, 2, 0.5f));     // Dachfläche
    }

    [Fact]
    public void LForm_HatKehleAnDerInnenecke()
    {
        // ##
        // #.
        var c = Cells("##", "#.");
        // an der Innenecke (1, 1) liegt die Traufe, entlang der Diagonale steigt die Kehle
        Assert.Equal(0f, RoofShape.Height(c, 1, 1));
        Assert.Equal(0.25f, RoofShape.Height(c, 0.75f, 0.75f));
        Assert.Equal(0.5f, RoofShape.Height(c, 0.5f, 0.5f));
        // über dem Schenkel bleibt der First auf halber Breite
        Assert.Equal(0.5f, RoofShape.Height(c, 0.5f, 1.5f));
    }

    [Fact]
    public void Dreiecke_SindVonObenImUhrzeigersinnUndDeckenDenRaum()
    {
        var c = Cells("###", "#..", "###");
        var tris = RoofShape.Triangles(c, overhang: 0);
        Assert.Equal(0, tris.Count % 3);
        double area = 0;
        for (int i = 0; i < tris.Count; i += 3)
        {
            var (a, b, d) = (tris[i], tris[i + 1], tris[i + 2]);
            float ny = (b.Z - a.Z) * (d.X - a.X) - (b.X - a.X) * (d.Z - a.Z);
            Assert.True(ny < 0);
            area += -ny / 2;
            // jeder Punkt liegt auf der Dachfläche
            foreach (var p in new[] { a, b, d }) Assert.Equal(RoofShape.Height(c, p.X, p.Z), p.H, 4);
        }
        Assert.Equal(c.Count, area, 4); // Grundfläche von oben: genau die Bauzellen
    }

    [Fact]
    public void Ueberstand_SetztDieDachflaecheNachAussenFort()
    {
        var c = Cells("##", "##");
        var tris = RoofShape.Triangles(c, overhang: 0.2f);
        Assert.Contains(tris, p => Math.Abs(p.X + 0.2f) < 1e-5 && Math.Abs(p.Z + 0.2f) < 1e-5 && Math.Abs(p.H + 0.2f) < 1e-5);
        Assert.All(tris, p => Assert.InRange(p.X, -0.2f, 2.2f));
    }
}
