using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Sim.Tests;

/// <summary>Zielen im Baumodus: Der vorderste Block zählt, oben baut man darauf, an der Seite daneben.</summary>
public class FormPickTests
{
    private static FormPlot Plot()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        return w.Building.PlanForms(w, w.Village.StorageFields[0] + 2)!;
    }

    private static readonly BuildMaterial Stone = MaterialCatalog.Get("feldstein")!;

    [Fact]
    public void Senkrecht_AufDenBoden_TrifftDieZelle()
    {
        var hit = FormPick.Cast(Plot(), (0.5f, 20f, -1.5f), (0f, -1f, 0f))!.Value;
        Assert.Equal(FormFace.Ground, hit.Face);
        Assert.Equal((0, -2), hit.Target);
        Assert.Null(hit.Block);
    }

    [Fact]
    public void AufDieOberseite_BautDarauf()
    {
        var plot = Plot();
        var b = plot.Add(ShapeKind.Box, (0, 0), (0, 0), 2, Stone)!;
        var hit = FormPick.Cast(plot, (0.5f, 20f, 0.5f), (0f, -1f, 0f))!.Value;
        Assert.Equal(FormFace.Top, hit.Face);
        Assert.Same(b, hit.Block);
        Assert.Equal((0, 0), hit.Target);
        Assert.Equal(2f, hit.Height);
        // die neue Form landet oben drauf
        Assert.Equal(2, plot.Preview(ShapeKind.Box, hit.Target, hit.Target, 1, Stone).Shape.K0);
    }

    [Fact]
    public void AnDieSeite_BautDaneben()
    {
        var plot = Plot();
        plot.Add(ShapeKind.Box, (0, 0), (0, 0), 3, Stone);
        // schräg von -I her auf die Seitenfläche bei I = 0, in Höhe ~1,5
        var hit = FormPick.Cast(plot, (-2f, 3.5f, 0.5f), (1f, -1f, 0f))!.Value;
        Assert.Equal(FormFace.Side, hit.Face);
        Assert.Equal((-1, 0), hit.Target);
        Assert.InRange(hit.Height, 1f, 2f);
    }

    [Fact]
    public void DerVordersteBlockZaehlt()
    {
        var plot = Plot();
        var front = plot.Add(ShapeKind.Box, (-1, 0), (-1, 0), 2, Stone)!;
        plot.Add(ShapeKind.Box, (1, 0), (1, 0), 2, Stone);
        // flach von -I her: trifft erst den Block bei I = -1
        var hit = FormPick.Cast(plot, (-6f, 4f, 0.5f), (1f, -0.5f, 0f))!.Value;
        Assert.Same(front, hit.Block);
    }

    [Fact]
    public void AmBlockVorbei_TrifftDenBoden()
    {
        var plot = Plot();
        plot.Add(ShapeKind.Box, (1, 1), (1, 1), 1, Stone);
        var hit = FormPick.Cast(plot, (-1.5f, 10f, -1.5f), (0f, -1f, 0f))!.Value;
        Assert.Equal(FormFace.Ground, hit.Face);
        Assert.Equal((-2, -2), hit.Target);
    }

    [Fact]
    public void Ebene_GibtDieZelleInDieserHoehe()
    {
        Assert.Equal((2, -1), FormPick.OnPlane((0f, 5f, 0f), (1f, -2f, -0.4f), 0f) is var c ? c : default);
    }

    [Fact]
    public void Wiederherstellen_SetztGenauAnDieAlteStelle()
    {
        var plot = Plot();
        var unten = plot.Add(ShapeKind.Box, (0, 0), (0, 0), 1, Stone)!;
        plot.Add(ShapeKind.Box, (0, 0), (0, 0), 1, Stone);
        Assert.True(plot.Remove(unten.Id));
        var back = plot.Restore(unten.Kind, unten.I0, unten.J0, unten.K0, unten.I1, unten.J1, unten.K1, unten.Material)!;
        Assert.Equal(0, back.K0);
        Assert.Null(plot.Restore(unten.Kind, unten.I0, unten.J0, unten.K0, unten.I1, unten.J1, unten.K1, unten.Material)); // belegt
    }
}
