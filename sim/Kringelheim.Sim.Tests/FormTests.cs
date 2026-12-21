using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Formen ziehen im 0,5-m-Raster (ADR 0025): Raster, Formen, Stapeln und einfache Statik.</summary>
public class FormTests
{
    private static BuildMaterial Stone => MaterialCatalog.Get("feldstein")!;
    private static BuildMaterial Wood => MaterialCatalog.Get("holz")!;

    private static FormPlot NewPlot()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        // ein freies Feld der Lichtung neben dem Lager
        int field = w.Village.StorageFields[0] + 2;
        return w.Building.PlanForms(w, field) ?? throw new InvalidOperationException("Feld taugt nicht");
    }

    [Fact]
    public void Raster_HatZweiunddreissigZellenJeFeld_UndNachbarfelderTeilenKeine()
    {
        Assert.Equal(32, FormGrid.FieldCells.Count);
        // Zellmitten eines Felds liegen in keinem Nachbarfeld
        foreach (var d in HexCoord.Directions)
        {
            var (nx, ny) = d.Center();
            foreach (var (i, j) in FormGrid.FieldCells)
            {
                var (x, y) = FormGrid.Center(i, j);
                Assert.False(FormGrid.InHex(x - nx, y - ny), $"Zelle ({i},{j}) liegt auch im Nachbarfeld {d}");
            }
        }
    }

    [Fact]
    public void Formen_FuellenIhreZellen_UndHabenIhrEchtesVolumen()
    {
        var box = FormBlock.Fill(ShapeKind.Box, 0, 0, 0, 1, 1, 1);
        var cylinder = FormBlock.Fill(ShapeKind.Cylinder, -1, -1, 0, 1, 1, 1);
        var sphere = FormBlock.Fill(ShapeKind.Sphere, -1, -1, 0, 1, 1, 2);
        Assert.Equal(8, box.Count);
        Assert.Equal(9 * 2, cylinder.Count);           // 3×3: auch die Eckzellen haben ihre Mitte im Kreis
        Assert.Equal(5 + 9 + 5, sphere.Count);          // oben und unten ein Kreuz, die Mitte voll
        var plot = NewPlot();
        var s = plot.Add(ShapeKind.Cylinder, (-1, -1), (0, 0), 2, Wood)!;
        Assert.Equal(MathF.PI / 4f * 2 * 2 * 2 * FormGrid.CellVolume, s.Volume, 4);
        Assert.Equal(2 * 2 * 2 * 0.125f * MathF.PI / 4f, plot.Volume, 4);
    }

    [Fact]
    public void NeueForm_SetztSichAufDasVorhandene()
    {
        var plot = NewPlot();
        var a = plot.Add(ShapeKind.Box, (-1, -1), (0, 0), 2, Stone)!;
        var b = plot.Add(ShapeKind.Box, (0, 0), (1, 1), 1, Stone)!;
        Assert.Equal(0, a.K0);
        Assert.Equal(2, b.K0); // auf a, weil der Grundriss es berührt
        Assert.Equal(b, plot.ShapeAt(new FormCell(1, 1, 2)));
        Assert.Null(plot.ShapeAt(new FormCell(1, 1, 0)));
    }

    [Fact]
    public void FormenAusserhalbDesFelds_ZuHoch_GehenNicht()
    {
        var plot = NewPlot();
        Assert.Equal(FormProblem.OutsideField, plot.Preview(ShapeKind.Box, (-3, -4), (2, 3), 1, Stone).Problem);
        Assert.Null(plot.Add(ShapeKind.Box, (2, 2), (4, 4), 1, Stone));
        Assert.Equal(FormProblem.TooHigh, plot.Preview(ShapeKind.Box, (0, 0), (0, 0), FormGrid.MaxHeight + 1, Stone).Problem);
        Assert.Empty(plot.Shapes);
    }

    [Fact]
    public void Steinring_Steht()
    {
        var plot = NewPlot();
        foreach (var (i, j) in new[] { (-2, -1), (-2, 0), (-1, 1), (0, 1), (1, 0), (1, -1), (0, -2), (-1, -2) })
            Assert.NotNull(plot.Add(ShapeKind.Box, (i, j), (i, j), 1, Stone));
        Assert.Equal(8, plot.Shapes.Count);
        Assert.True(plot.AllStand);
    }

    [Fact]
    public void Statik_ErkenntKippendeFormen_SamtAllemDarauf()
    {
        var plot = NewPlot();
        // Säule am linken Rand, darauf ein langer Balken, der nach rechts übersteht
        var column = plot.Add(ShapeKind.Box, (-2, 0), (-2, 0), 2, Stone)!;
        var beam = plot.Add(ShapeKind.Box, (-2, 0), (1, 0), 1, Stone)!;
        Assert.Equal(2, beam.K0);
        Assert.False(plot.StaticsOf(beam).Stands);   // Schwerpunkt des Balkens neben der Säule
        Assert.False(plot.StaticsOf(column).Stands); // Säule samt Balken kippt
        Assert.False(plot.AllStand);

        // Eine zweite Säule unter dem freien Ende trägt
        plot.Remove(beam.Id);
        plot.Add(ShapeKind.Box, (1, 0), (1, 0), 2, Stone);
        var beam2 = plot.Add(ShapeKind.Box, (-2, 0), (1, 0), 1, Stone)!;
        Assert.True(plot.StaticsOf(beam2).Ok);
        Assert.True(plot.AllStand);
    }

    [Fact]
    public void Statik_WasAufEinerKippendenFormLiegt_KipptMit()
    {
        var plot = NewPlot();
        plot.Add(ShapeKind.Box, (-2, 0), (-2, 0), 1, Stone);
        var beam = plot.Add(ShapeKind.Box, (-2, 0), (1, 0), 1, Stone)!; // kippt
        var top = plot.Add(ShapeKind.Box, (-2, 0), (-2, 0), 1, Wood)!;   // liegt darauf über der Säule
        Assert.False(plot.StaticsOf(beam).Stands);
        Assert.True(plot.StaticsOf(top).Stands);
        Assert.True(plot.StaticsOf(top).Carried);
        Assert.False(plot.StaticsOf(top).Ok);
    }

    [Fact]
    public void Vorschau_SagtVorher_ObDieNeueFormSteht_UndAendertNichts()
    {
        var plot = NewPlot();
        plot.Add(ShapeKind.Box, (-2, 0), (-2, 0), 2, Stone);
        plot.Add(ShapeKind.Box, (-2, 0), (1, 0), 1, Stone); // kippt schon
        int version = plot.Version;
        Assert.True(plot.WouldStand(ShapeKind.Cylinder, (-1, -2), (0, -1), 2, Wood)); // daneben auf dem Boden: zählt nur sich selbst
        var pillar = plot.Add(ShapeKind.Box, (1, 2), (1, 2), 1, Stone)!;
        Assert.Equal(FormProblem.None, plot.Preview(ShapeKind.Box, (-1, 2), (1, 2), 1, Stone).Problem);
        Assert.False(plot.WouldStand(ShapeKind.Box, (-1, 2), (1, 2), 1, Stone)); // Balken, der weit über die Säule hinausragt
        Assert.True(plot.WouldStand(ShapeKind.Box, (1, 2), (1, 2), 1, Stone));   // Stein auf die Säule
        Assert.Equal(version + 1, plot.Version);
        Assert.Equal(3, plot.Shapes.Count);
        Assert.True(plot.StaticsOf(pillar).Ok);
    }

    [Fact]
    public void Bauraum_NurAufTauglichenFeldern()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int storage = w.Village.StorageFields[0];
        Assert.Null(w.Building.PlanForms(w, storage));
        var plot = w.Building.PlanForms(w, storage + 2);
        Assert.NotNull(plot);
        Assert.Same(plot, w.Building.PlanForms(w, storage + 2));
        Assert.True(w.Building.RemoveFormPlot(w, storage + 2));
        Assert.Empty(w.Building.FormPlots);
    }
}
