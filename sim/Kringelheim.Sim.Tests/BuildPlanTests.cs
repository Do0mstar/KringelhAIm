using Kringelheim.Sim;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Tests;

/// <summary>Meilenstein 2, Schritt 2: Baupläne mit Dringlichkeit; Förmlinge holen Material, ebnen ein und bauen.</summary>
public class BuildPlanTests
{
    private static Simulation Arrived()
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 1337);
        Run(sim, 2);
        SimulationSetup.Arrive(sim);
        return sim;
    }

    private static void Run(Simulation sim, float days)
    {
        long n = (long)(days * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < n; i++) sim.Step();
    }

    /// <summary>Ein Punkt in der Ebene ein paar Felder neben dem Lager.</summary>
    private static (float X, float Y) NearStorage(World w, int dq = 2, int dr = 1)
    {
        var c = w.Terrain.CoordOf(w.Village.StorageFields[0]);
        return new Welt.HexCoord(c.Q + dq, c.R + dr).Center();
    }

    [Fact]
    public void ErsteWand_LegtBauplatzFest_UndErIstGedreht()
    {
        var sim = Arrived();
        var w = sim.World;
        var a = NearStorage(w);
        var b = (a.X + 1.0f, a.Y + 1.0f); // 45°
        var mat = MaterialCatalog.Get("holz")!;
        var plans = w.Building.PlanWall(w, a, b, mat, 3);
        Assert.NotEmpty(plans);
        var site = Assert.Single(w.Building.Sites);
        Assert.Equal(MathF.PI / 4, site.Angle, 3);
        Assert.All(plans, p => Assert.Equal(3, p.Urgency));
        // eine zweite Wand am selben Platz folgt dessen Raster
        var more = w.Building.PlanWall(w, b, (b.Item1 - 1.0f, b.Item2 + 1.0f), mat);
        Assert.NotEmpty(more);
        Assert.Single(w.Building.Sites);
    }

    [Fact]
    public void Bauplaene_NurImBekanntenGebiet_UndNichtAufDemLager()
    {
        var sim = Arrived();
        var w = sim.World;
        var t = w.Terrain;
        var mat = MaterialCatalog.Get("holz")!;
        int unknown = Array.FindIndex(w.Village.Known, k => !k);
        var u = t.CoordOf(unknown).Center();
        Assert.Empty(w.Building.PlanWall(w, u, (u.X + 1f, u.Y), mat));
        var s = t.CoordOf(w.Village.StorageFields[0]).Center();
        Assert.Empty(w.Building.PlanWall(w, s, (s.X + 0.5f, s.Y), mat));
        Assert.Empty(w.Building.Sites);
    }

    [Fact]
    public void Bauplaetze_HaltenAbstand()
    {
        var sim = Arrived();
        var w = sim.World;
        var mat = MaterialCatalog.Get("holz")!;
        var a = NearStorage(w);
        Assert.NotEmpty(w.Building.PlanWall(w, a, (a.X + 1.5f, a.Y), mat));
        // ein neuer Platz direkt daneben (andere Drehung) wird abgelehnt, wenn er die Bauzelle Abstand unterschreitet
        var site = w.Building.Sites[0];
        var probe = w.Building.CreateSite(a.X + 0.3f, a.Y + 0.6f, 0.7f)!;
        Assert.True(w.Building.TooCloseToOthers(probe, new PartKey(PartKind.Wall, 0, 0, true)));
        Assert.NotEqual(site, probe);
    }

    [Fact]
    public void Foermlinge_HolenMaterial_UndBauenEinenRaum()
    {
        var sim = Arrived();
        var w = sim.World;
        var mat = MaterialCatalog.Get("holz")!;
        var a = NearStorage(w, 3, 0);
        // Raum 2×2 Bauzellen: erste Wand legt den Platz fest, dann der Rest des Raums
        var first = w.Building.PlanWall(w, a, (a.X + 1f, a.Y), mat, 3);
        Assert.NotEmpty(first);
        var site = w.Building.Sites[0];
        foreach (var k in BuildSite.RectangleRoom(0, 0, 2, 2))
            w.Building.PlanPart(w, site, k, mat, 3);
        int planned = site.Plans.Count;
        Assert.True(planned >= 14, $"geplant: {planned}");

        Run(sim, 8);
        Assert.Empty(site.Plans);
        Assert.Single(site.FindRooms());
        Assert.NotEmpty(site.Doors);
        var t = w.Terrain;
        var under = BuildSite.RectangleRoom(0, 0, 2, 2).SelectMany(k => site.FieldsUnder(t, k)).ToHashSet();
        Assert.All(under, i => Assert.Equal(site.Layer, t.Layers[i]));
    }

    [Fact]
    public void OhneMaterial_WartetDerBauplan()
    {
        var sim = Arrived();
        var w = sim.World;
        // Kein Feld ist so feucht: ohne Fundort und ohne Stapel wartet der Plan (Felsstufen gäbe es je nach Startplatz)
        foreach (var s in w.Stacks.All.Where(s => s.Good.Id == "stein").ToList()) w.Stacks.Take(s.Field, s.Good, s.Amount);
        var mat = MaterialCatalog.Get("stein")! with { Source = MaterialCatalog.Get("stein")!.Source with { Kind = SourceKind.Wet, MinMoisture = 2f } };
        var a = NearStorage(w);
        var plans = w.Building.PlanWall(w, a, (a.X + 0.5f, a.Y), mat, 3);
        Assert.NotEmpty(plans);
        Run(sim, 2);
        Assert.All(plans, p => Assert.False(p.Site.IsBuilt(p.Key)));
    }
}
