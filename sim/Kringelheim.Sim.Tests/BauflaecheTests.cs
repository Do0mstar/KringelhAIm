using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>Freies Basteln über Stufen und in flachem Wasser (ADR 0026).</summary>
public class BauflaecheTests
{
    /// <summary>Ein Landfeld am Teich der Lichtung und das Wasserfeld daneben (eine Schicht tiefer).</summary>
    private static (World W, int Land, int Pond) Shore()
    {
        var w = Lichtung.Create(1).World;
        for (int i = 0; i < w.Terrain.FieldCount; i++)
        {
            if (!w.Building.CanPlanForms(w, i)) continue;
            for (int d = 0; d < 6; d++)
                if (w.Terrain.NeighborIndices[i * 6 + d] is >= 0 and var j && w.Ecology.WaterDepth[j] > 0.1f) return (w, i, j);
        }
        throw new InvalidOperationException("kein Ufer");
    }

    [Fact]
    public void ImFlachenWasser_DarfManBauen_ImTiefenNicht()
    {
        var (w, land, pond) = Shore();
        Assert.False(w.Building.CanPlanForms(w, pond));
        Assert.True(w.Building.CanCraftOn(w, pond));
        var post = new List<CraftPart> { CraftPart.Stick(1, new Vector3(0, -0.3f, 0), new Vector3(0, 1, 0), buried: true) };
        Assert.NotNull(w.Building.CommitCraft(w, land, new[] { land, pond }, post));
        w.Building.CommitCraft(w, land, new[] { land, pond }, Array.Empty<CraftPart>());
        w.Ecology.WaterDepth[pond] = BuildingState.MaxWaterDepth + 0.1f;
        Assert.Null(w.Building.CommitCraft(w, land, new[] { land, pond }, post));
    }

    [Fact]
    public void ZweiSchichtenUnterschied_IstZuViel()
    {
        var (w, land, pond) = Shore();
        Assert.True(BuildingState.StepFits(w, new[] { land }, pond));
        w.Terrain.SetLayer(land, w.Terrain.Layers[pond] + 2);
        Assert.False(BuildingState.StepFits(w, new[] { land }, pond));
    }

    [Fact]
    public void AufDemTieferenFeld_WirdErkannt_WasDortAufDemBodenLiegt()
    {
        var (w, land, pond) = Shore();
        w.Ecology.WaterDepth[pond] = 0f;
        var at = BuildingState.OffsetOf(w.Terrain, land, pond);
        float ground = BuildingState.GroundAt(w, land, at.X, at.Z);
        Assert.Equal(-1f, ground);
        var ring = SpotFinderTests.Ring(1, at.X, at.Z).Select(p => p.Moved(new Vector3(0, ground, 0))).ToList();
        var site = w.Building.CommitCraft(w, land, new[] { land, pond }, ring)!;
        var spot = Assert.Single(site.Spots);
        Assert.Equal((SpotKind.Fireplace, pond), (spot.Kind, spot.Field));
        Assert.Equal(ground, spot.Shape.Center.Y, 0.3f);
        // derselbe Kreis in der Luft oder unter Wasser ist keine Feuerstelle
        Assert.Empty(BuildingState.FindSpots(w, land, new[] { land, pond }, SpotFinderTests.Ring(1, at.X, at.Z)).Spots);
        w.Ecology.WaterDepth[pond] = 0.5f;
        Assert.Empty(BuildingState.FindSpots(w, land, new[] { land, pond }, ring).Spots);
    }
}
