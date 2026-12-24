using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Betten in oberen Stockwerken (ADR 0027).</summary>
public class StockwerkTests
{
    private static (World W, int Field) Site(World w) => (w, Enumerable.Range(0, w.Terrain.FieldCount).Where(i => w.Building.CanPlanForms(w, i))
        .MinBy(i => w.Terrain.CoordOf(i).DistanceTo(w.Terrain.CoordOf(w.Village.StorageFields[0]))));

    private static List<CraftPart> Upstairs(bool ramp)
    {
        var parts = WalkFinderTests.Deck(1, new(0f, 1.0f, 0), new(1.2f, 1.0f, 0), width: 1.2f);
        parts.AddRange(SpotFinderTests.LeafBed(200, 0.6f, 0).Select(l => l.Moved(new Vector3(0, 1.04f, 0))));
        if (ramp) parts.AddRange(WalkFinderTests.Deck(50, new(-1.4f, 0.05f, 0), new(-0.05f, 0.97f, 0)));
        return parts;
    }

    [Fact]
    public void MitRampe_IstObenEinBett_UndErSchlaeftDort()
    {
        var sim = Lichtung.Create(1);
        var (w, field) = Site(sim.World);
        var site = w.Building.CommitCraft(w, field, new[] { field }, Upstairs(true))!;
        var bed = Assert.Single(site.Spots);
        Assert.Equal(SpotKind.Bed, bed.Kind);
        Assert.Equal(1.04f, bed.Shape.Center.Y, 0.1f);
        Assert.Equal(0f, bed.Shape.Way[0].Y);
        Assert.True(bed.Shape.Way[^1].Y > 0.9f);
        var bero = w.Village.Members.First(m => !m.IsPlayer);
        CreatureSystem.Remember(w, bero, site);
        bool slept = false;
        for (int i = 0; i < w.Calendar.TicksPerDay * 3 && !slept; i++) { sim.Step(); slept = bero.AtSpot && bero.UseSpot == bed.Id && bero.Action == ActionKind.Sleep; }
        Assert.True(slept);
    }

    [Fact]
    public void OhneWegHinauf_NurEinHinweis()
    {
        var (w, field) = Site(Lichtung.Create(1).World);
        var (spots, hints) = BuildingState.FindSpots(w, field, new[] { field }, Upstairs(false));
        Assert.DoesNotContain(spots, s => s.Kind == SpotKind.Bed);
        Assert.Contains(hints, h => h.Text.Contains("kein Weg hinauf"));
    }
}
