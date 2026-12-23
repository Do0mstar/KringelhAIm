using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Sim.Tests;

/// <summary>Förmlinge benutzen frei Gebautes (ADR 0026), wenn sie es kennen und es sich lohnt.</summary>
public class PlaetzeTests
{
    private static int Near(World w, int distance = 2) => Enumerable.Range(0, w.Terrain.FieldCount)
        .Where(i => w.Terrain.CoordOf(i).DistanceTo(w.Terrain.CoordOf(w.Village.StorageFields[0])) == distance && w.Building.CanPlanForms(w, i)).First();

    private static CraftSite Build(World w, int field, List<CraftPart> parts) => w.Building.CommitCraft(w, field, new[] { field }, parts)!;

    private static bool RunUntil(Simulation sim, float maxHours, Func<bool> done)
    {
        long ticks = (long)(maxHours / 24f * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++) { sim.Step(); if (done()) return true; }
        return false;
    }

    private static Foermling Bero(World w) => w.Village.Members.First(m => !m.IsPlayer);

    private static bool ToHour(Simulation sim, float hour) => RunUntil(sim, 25f, () => MathF.Abs(sim.World.TimeOfDay * 24f - hour) < 0.1f);

    [Fact]
    public void Abends_MachtErFeuerImSteinkreis_UndHoltHolzDafuer()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        var site = Build(w, Near(w), SpotFinderTests.Ring(1, 0, 0));
        w.Stacks.Put(w.Village.StorageFields[0], GoodsCatalog.Get("aeste"), 30);
        var spot = Assert.Single(site.Spots);
        ToHour(sim, 14f);
        Assert.False(sim.Creatures!.Fires!.FireOfSpot(spot.Id)!.Warm, "mittags im Sommer braucht niemand Feuer");
        Assert.True(RunUntil(sim, 8f, () => sim.Creatures.Fires.FireOfSpot(spot.Id)!.Lit), "abends macht niemand Feuer");
        Bero(w).Thirst = Bero(w).Tiredness = 0f;
        Assert.True(RunUntil(sim, 3f, () => Bero(w).Action == ActionKind.Warm && Bero(w).Joy > 0.1f), "niemand setzt sich dazu");
    }

    [Fact]
    public void Feuermachen_UndFischAufhaengen_MachenSpass_UndErGehtGernWiederHin()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        w.Stacks.Put(w.Village.StorageFields[0], GoodsCatalog.Get("fisch"), 6);
        var rack = Build(w, Near(w), SpotFinderTests.Rack(1, 0, 0)).Spots[0];
        Assert.True(RunUntil(sim, 24f, () => rack.HangingAmount > 0f));
        Assert.Equal(FunKind.Rack, Bero(w).LastFun);
        Assert.True(Bero(w).Joy > 0.1f);
        Assert.True(Bero(w).KnownSpots.Single(k => k.SpotId == rack.Id).Fun > 0.3f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GutesBett_MachtFreude_NassesVerdirbtSie(bool wet)
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        var bed = Build(w, Near(w), SpotFinderTests.LeafBed(1, 0, 0)).Spots[0];
        var f = Bero(w);
        ToHour(sim, 21f);
        f.Tiredness = 0.9f;
        f.Hunger = f.Thirst = 0f;
        Assert.True(RunUntil(sim, 6f, () => f.AtSpot && f.UseSpot == bed.Id && f.Action == ActionKind.Sleep));
        f.Joy = 0.3f;
        // erst im Schlaf fängt es an zu regnen
        if (wet) sim.InsertBefore(sim.Creatures!, new Hook(() => Rain(w)));
        RunUntil(sim, 1.5f, () => false);
        if (wet) Assert.True(f.Joy < 0.29f, $"{f.Joy}"); else Assert.True(f.Joy > 0.3f, $"{f.Joy}");
        // nach dem Aufstehen weiß er, wie es dort war
        Assert.True(RunUntil(sim, 20f, () => f.LastFun == (wet ? FunKind.BadBed : FunKind.Bed)), $"{f.LastFun}");
        Assert.Equal(!wet, f.KnownSpots.Single(k => k.SpotId == bed.Id).Fun > 0f);
    }

    [Fact]
    public void Freude_LaesstSchnellerSammeln_UndLangsamerErmueden()
    {
        (float Tired, float Got) Run(float joy)
        {
            var sim = Lichtung.Create(1);
            var w = sim.World;
            var f = Bero(w);
            ToHour(sim, 10f);
            f.Tiredness = 0.1f;
            float best = 0f;
            for (int i = 0; i < w.Calendar.TicksPerDay / 6; i++) { f.Joy = joy; f.Thirst = f.Hunger = 0f; sim.Step(); best = MathF.Max(best, f.Tiredness); }
            return (best, w.Stacks.All.Where(s => w.Village.Storage[s.Field] && s.Good.Id is "aeste" or "feldstein").Sum(s => s.Amount));
        }
        var (tired0, got0) = Run(0f);
        var (tired1, got1) = Run(1f);
        Assert.InRange((tired1 - 0.1f) / (tired0 - 0.1f), 0.7f, 0.8f);
        Assert.True(got1 >= got0, $"{got0} → {got1}");
    }

    [Fact]
    public void StoeckeImRing_ReichenOhneLager()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        foreach (var g in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, g.Good.Id, 0);
        var parts = SpotFinderTests.Ring(1, 0, 0);
        for (int i = 0; i < 3; i++) parts.Add(CraftPart.Stick(20 + i, new Vector3(-0.3f, 0.05f + 0.08f * i, 0), new Vector3(0.3f, 0.05f + 0.08f * i, 0)));
        var site = Build(w, Near(w), parts);
        ToHour(sim, 16f);
        Assert.True(RunUntil(sim, 6f, () => sim.Creatures!.Fires!.FireOfSpot(site.Spots[0].Id)!.Lit));
        Assert.Equal(3, site.Burnt.Count);
    }

    [Fact]
    public void OhneHolz_OderMitLaubAmFeuer_OderUngesehen_BleibtEsAus()
    {
        void Never(Action<World> change, List<CraftPart> parts, int distance)
        {
            var sim = Lichtung.Create(1);
            var w = sim.World;
            foreach (var g in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, g.Good.Id, 0);
            change(w);
            Build(w, Near(w, distance), parts);
            Assert.False(RunUntil(sim, 23.9f, () => Bero(w).Action == ActionKind.Kindle));
        }
        void Wood(World w) => w.Stacks.Put(w.Village.StorageFields[0], GoodsCatalog.Get("aeste"), 30);
        Never(w => { foreach (var s in w.Stacks.All.Where(s => s.Good.Id == "aeste").ToList()) w.Stacks.Take(s.Field, s.Good, 99); }, SpotFinderTests.Ring(1, 0, 0), 2);
        Never(Wood, SpotFinderTests.Ring(1, 0, 0).Append(CraftPart.Leaves(50, new Vector3(0, 0.9f, 0))).ToList(), 2);
        var far = Lichtung.Create(1);
        var fw = far.World;
        Wood(fw);
        var hidden = Build(fw, Near(fw, 13), SpotFinderTests.Ring(1, 0, 0));
        Assert.False(RunUntil(far, 23.9f, () => Bero(fw).Action == ActionKind.Kindle && Bero(fw).KnownSpots.Count == 0));
        Assert.Single(hidden.Spots);
    }

    [Fact]
    public void ErSchlaeftImBett_UndErholtSichSchneller()
    {
        float Slept(bool withBed)
        {
            var sim = Lichtung.Create(1);
            var w = sim.World;
            var f = Bero(w);
            if (withBed) Build(w, Near(w), SpotFinderTests.LeafBed(1, 0, 0));
            ToHour(sim, 22f);
            f.Tiredness = 0.95f;
            Assert.True(RunUntil(sim, 4f, () => f.Action == ActionKind.Sleep && (!withBed || f.AtSpot)), "schläft nicht" + (withBed ? " im Bett" : ""));
            if (withBed) Assert.Equal(w.Building.Crafts[0].Spots[0].Field, f.Field);
            f.Tiredness = 0.8f;
            RunUntil(sim, 2f, () => false);
            return 0.8f - f.Tiredness;
        }
        float ground = Slept(false), bed = Slept(true);
        Assert.True(bed > ground * 1.2f, $"Bett {bed}, Boden {ground}");
    }

    [Fact]
    public void ImRegen_NurMitDach()
    {
        bool Uses(bool roof)
        {
            var sim = Lichtung.Create(1);
            var w = sim.World;
            var parts = SpotFinderTests.LeafBed(1, 0, 0);
            if (roof) for (int i = 0; i < 16; i++) parts.Add(CraftPart.Leaves(100 + i, new Vector3((i % 4 - 1.5f) * 0.35f, 1.1f, (i / 4 - 1.5f) * 0.25f)));
            Build(w, Near(w), parts);
            sim.InsertBefore(sim.Creatures!, new Hook(() => Rain(w)));
            ToHour(sim, 21f);
            Bero(w).Tiredness = 0.95f;
            return RunUntil(sim, 6f, () => Bero(w).Action == ActionKind.Sleep && Bero(w).AtSpot);
        }
        Assert.True(Uses(true), "unter dem Dach ist es trocken");
        Assert.False(Uses(false), "im nassen Bett schläft niemand");
    }

    private static void Rain(World w) { w.Ecology.Weather.Kind = WeatherKind.Rain; w.Ecology.Weather.Precipitation = 1f; }

    private sealed class Hook(Action a) : ISimSystem { public void Tick(World world) => a(); }

    [Fact]
    public void ZweiMuede_EinBett_NurEinerLiegtDarin()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        var third = sim.Creatures!.SpawnFoermling(w, Bero(w).Field, "Cilla");
        Build(w, Near(w), SpotFinderTests.LeafBed(1, 0, 0));
        ToHour(sim, 22f);
        Bero(w).Tiredness = third.Tiredness = 0.95f;
        bool one = false;
        RunUntil(sim, 5f, () =>
        {
            int n = w.Village.Members.Count(m => m.Action == ActionKind.Sleep && m.AtSpot);
            Assert.True(n <= 1, "zwei in einem Bett");
            one |= n == 1 && w.Village.Members.Count(m => !m.IsPlayer && m.Action == ActionKind.Sleep) == 2;
            return false;
        });
        Assert.True(one);
    }

    [Fact]
    public void ErHaengtFischAuf_UndErWirdTrocken()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        w.Stacks.Put(w.Village.StorageFields[0], GoodsCatalog.Get("fisch"), 6);
        var site = Build(w, Near(w), SpotFinderTests.Rack(1, 0, 0));
        ToHour(sim, 8f);
        Assert.True(RunUntil(sim, 8f, () => site.Spots[0].HangingAmount >= 3f), "hängt nichts auf");
        float Dried() => w.Stacks.All.Where(s => s.Good.Id == "fisch_getrocknet").Sum(s => s.Amount)
            + w.Village.Members.Where(m => m.Carried?.Id == "fisch_getrocknet").Sum(m => m.CarriedAmount);
        Assert.True(RunUntil(sim, 30f, () => Dried() >= 2f), "wird nicht trocken");
        Assert.True(RunUntil(sim, 24f, () => w.Stacks.Total(w.Village.StorageFields, g => g.Id == "fisch_getrocknet") > 0f), "bringt niemand ins Lager");
    }

    [Fact]
    public void Umbauen_BehaeltDenPlatz_Abreissen_LaesstFischLiegen_UndErVergisst()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int field = Near(w);
        var parts = SpotFinderTests.Rack(1, 0, 0);
        var site = Build(w, field, parts);
        var spot = site.Spots[0];
        CraftSystem.Hang(spot, 4f);
        CreatureSystem.Remember(w, Bero(w), site);
        parts.AddRange(SpotFinderTests.LeafBed(20, 0, -0.9f));
        Assert.Same(site, Build(w, field, parts));
        Assert.Same(spot, site.Spots.First(s => s.Kind == SpotKind.DryingRack));
        Assert.Equal(4f, spot.HangingAmount);
        Assert.False(w.Building.CanPlanForms(w, field));

        Assert.Null(w.Building.CommitCraft(w, field, new[] { field }, Array.Empty<CraftPart>()));
        Assert.Empty(w.Building.Crafts);
        Assert.Equal(4f, w.Stacks.On(field).Where(s => s.Good.Id == "fisch").Sum(s => s.Amount));
        Assert.True(w.Building.CanPlanForms(w, field));
        Assert.Single(Bero(w).KnownSpots); // er glaubt noch daran …
        Assert.True(RunUntil(sim, 72f, () => Bero(w).KnownSpots.Count == 0), "… bis er dort vorbeikommt");
    }

    [Fact]
    public void MehrereFelder_JederPlatzAufSeinemFeld()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        int a = Near(w), b = Enumerable.Range(0, 6).Select(d => w.Terrain.NeighborIndices[a * 6 + d]).First(j => j >= 0 && w.Building.CanPlanForms(w, j));
        var off = BuildingState.OffsetOf(w.Terrain, a, b);
        Assert.Equal(3f, off.Length(), 2);
        var site = w.Building.CommitCraft(w, a, new[] { a, b }, SpotFinderTests.LeafBed(1, 0, 0).Concat(SpotFinderTests.Ring(20, off.X, off.Z)).ToList())!;
        Assert.Equal(b, site.Spots.Single(s => s.Kind == SpotKind.Fireplace).Field);
        Assert.Equal(a, site.Spots.Single(s => s.Kind == SpotKind.Bed).Field);
    }

    [Fact]
    public void Nutzung_IstDeterministisch()
    {
        ulong Run()
        {
            var sim = Lichtung.Create(3);
            var w = sim.World;
            w.Stacks.Put(w.Village.StorageFields[0], GoodsCatalog.Get("fisch"), 6);
            Build(w, Near(w), SpotFinderTests.Ring(1, -0.7f, 0, 6, 0.4f).Concat(SpotFinderTests.LeafBed(20, 0.7f, 0.5f)).Concat(SpotFinderTests.Rack(40, 0.7f, -0.7f)).ToList());
            RunUntil(sim, 48f, () => false);
            return Lichtung.Checksum(w);
        }
        Assert.Equal(Run(), Run());
    }
}
