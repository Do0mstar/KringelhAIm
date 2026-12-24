using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Sim.Tests;

/// <summary>Der eigene Schlafplatz (ADR 0028).</summary>
public class EigenesBettTests
{
    private static List<int> Free(World w) => Enumerable.Range(0, w.Terrain.FieldCount).Where(i => w.Building.CanPlanForms(w, i))
        .OrderBy(i => w.Terrain.CoordOf(i).DistanceTo(w.Terrain.CoordOf(w.Village.StorageFields[0]))).ToList();

    private static (Simulation Sim, World W, Foermling Bero, Spot Bed) WithBed()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        var site = w.Building.CommitCraft(w, Free(w)[0], new[] { Free(w)[0] }, SpotFinderTests.LeafBed(1, 0, 0))!;
        var bero = w.Village.Members.First(m => !m.IsPlayer);
        CreatureSystem.Remember(w, bero, site);
        return (sim, w, bero, site.Spots.Single(s => s.Kind == SpotKind.Bed));
    }

    private static bool Until(Simulation sim, float days, Func<bool> done)
    {
        for (int i = 0; i < sim.World.Calendar.TicksPerDay * days; i++)
        {
            if (done()) return true;
            sim.World.Ecology.Weather.Kind = WeatherKind.Clear;
            sim.World.Ecology.Weather.WindStrength = 0f;
            sim.Step();
        }
        return done();
    }

    [Fact]
    public void NachGuterNacht_NimmtErSichDasBett_UndSchmuecktEs()
    {
        var (sim, w, bero, bed) = WithBed();
        Assert.True(Until(sim, 3, () => bed.Owner == bero.Id));
        Assert.Equal(bed.Id, bero.OwnBed);
        Assert.True(Until(sim, 2, () => bed.Decor.Count > 0));
        Assert.Equal(Decor.Pillow, bed.Decor[0]);
        Assert.True(Until(sim, 8, () => bed.Decor.Count == 4), $"nur {bed.Decor.Count} Stück, {bero.GoodNights} Nächte");
        Assert.Equal(CreatureSystem.TasteOf(bero), bed.Decor);
    }

    [Fact]
    public void ErSchlaeftImEigenen_AuchWennEinAnderesNaeherIst()
    {
        var (sim, w, bero, bed) = WithBed();
        Assert.True(Until(sim, 3, () => bed.Owner == bero.Id));
        var here = w.Terrain.CoordOf(w.Village.StorageFields[0]);
        foreach (int f in Free(w).Take(3))
            CreatureSystem.Remember(w, bero, w.Building.CommitCraft(w, f, new[] { f }, SpotFinderTests.LeafBed(1, 0, 0))!);
        for (int night = 0; night < 3; night++)
        {
            Assert.True(Until(sim, 1.5f, () => bero.Action != ActionKind.Sleep));
            Assert.True(Until(sim, 1.5f, () => bero.Action == ActionKind.Sleep && bero.AtSpot));
            Assert.Equal(bed.Id, bero.UseSpot);
        }
    }

    [Fact]
    public void AndereNehmenEinGeschmuecktesBettNicht()
    {
        var (sim, w, bero, bed) = WithBed();
        var ada = w.Village.Player!;
        Assert.True(Until(sim, 5, () => bed.Decor.Count > 0));
        var other = bed.Owner == bero.Id ? ada : bero;
        CreatureSystem.Remember(w, other, bed.Site);
        Until(sim, 3, () => { Assert.False(other.Action == ActionKind.Sleep && other.UseSpot == bed.Id); return false; });
    }

    [Fact]
    public void Spielfigur_NimmtSichKeinBett()
    {
        var (sim, w, bero, bed) = WithBed();
        var ada = w.Village.Player!;
        CreatureSystem.Remember(w, ada, bed.Site);
        bool slept = false;
        Until(sim, 4, () => { bero.Tiredness = 0f; slept |= ada.AtSpot && ada.UseSpot == bed.Id && ada.Action == ActionKind.Sleep; return false; });
        Assert.True(slept);
        Assert.Equal((-1, -1), (bed.Owner, ada.OwnBed));
    }

    [Fact]
    public void AbgerissenesBett_VermisstEr_UndNimmtSpaeterEinNeues()
    {
        var (sim, w, bero, bed) = WithBed();
        Assert.True(Until(sim, 3, () => bed.Owner == bero.Id));
        int field = bed.Site.Origin;
        w.Building.CommitCraft(w, field, new[] { field }, Array.Empty<CraftPart>());
        Assert.True(Until(sim, 2, () => bero.OwnBed < 0));
        var next = w.Building.CommitCraft(w, field, new[] { field }, SpotFinderTests.LeafBed(1, 0, 0))!;
        CreatureSystem.Remember(w, bero, next);
        // Ada bleibt wach, sonst nimmt sie es sich zuerst
        Assert.True(Until(sim, 4, () => { w.Village.Player!.Tiredness = 0f; return next.Spots[0].Owner == bero.Id; }));
    }
}
