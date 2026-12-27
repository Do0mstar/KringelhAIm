using Kringelheim.Sim;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Dächer bilden sich von selbst, sobald Wände einen Raum schließen.</summary>
public class AutoRoofTests
{
    private static Simulation Arrived()
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 1337);
        for (long i = 0; i < 2L * sim.World.Calendar.TicksPerDay; i++) sim.Step();
        SimulationSetup.Arrive(sim);
        return sim;
    }

    private static void Run(Simulation sim, float days)
    {
        long n = (long)(days * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < n; i++) sim.Step();
    }

    /// <summary>Bauplatz neben dem Lager mit einer ersten Wand (0,0)–(1,0).</summary>
    private static BuildSite Site(World w)
    {
        var c = w.Terrain.CoordOf(w.Village.StorageFields[0]);
        var a = new Welt.HexCoord(c.Q + 3, c.R).Center();
        Assert.NotEmpty(w.Building.PlanWall(w, a, (a.X + 0.5f, a.Y), MaterialCatalog.Get("holz")!, 3));
        return w.Building.Sites[0];
    }

    private static IEnumerable<PartKey> Walls(int w, int d) =>
        BuildSite.RectangleRoom(0, 0, w, d, door: true, roof: false).Where(k => k.OnEdge);

    [Fact]
    public void Umschlossen_SindNurDieZellenInnerhalbDerWaende()
    {
        var site = new BuildSite(1, 0f, 0f, 0f, 3);
        foreach (var k in Walls(3, 2)) site.Build(k, "holz");
        var inside = site.EnclosedCells(false);
        Assert.Equal(6, inside.Count);
        Assert.All(inside, c => Assert.InRange(c.X, 0, 2));
        Assert.All(inside, c => Assert.InRange(c.Z, 0, 1));

        // eine Lücke in der Wand: nichts ist mehr umschlossen
        site.SetWall(new GridEdge(0, 0, true), false);
        Assert.Empty(site.EnclosedCells(false));
    }

    /// <summary>Eine Wandecke genau in der Feldmitte versperrte alle sechs Richtungen; drei Förmlinge verdursteten darin.</summary>
    [Fact]
    public void Eingemauert_FoermlingKlettertHinaus_AberNiemandHinein()
    {
        var sim = Arrived();
        var w = sim.World;
        var site = Site(w);
        foreach (var k in Walls(2, 2)) site.Build(k, "holz");
        int storage = w.Village.StorageFields[0];
        var c = w.Terrain.CoordOf(storage);
        var (col, row) = new Welt.HexCoord(c.Q + 3, c.R).ToOffset();
        int inside = row * w.Terrain.Width + col;
        var f = w.Village.Members[0];

        Assert.True(w.Building.WalledIn(inside));
        Assert.False(w.Building.WalledIn(storage));
        var path = new List<int>();
        sim.Creatures!.FindPath(w, f, inside, storage, path);
        Assert.Equal(storage, path.LastOrDefault());
        sim.Creatures.FindPath(w, f, storage, inside, path);
        Assert.DoesNotContain(inside, path);
    }

    /// <summary>Eingemauerte Tiere kommen ebenfalls hinaus; zuerst kletterten nur die Förmlinge (27.12.).</summary>
    [Fact]
    public void Eingemauert_TierKommtHinaus_AberNichtWiederRein()
    {
        var sim = Arrived();
        var w = sim.World;
        var site = Site(w);
        foreach (var k in Walls(2, 2)) site.Build(k, "holz");
        int storage = w.Village.StorageFields[0];
        var c = w.Terrain.CoordOf(storage);
        var (col, row) = new Welt.HexCoord(c.Q + 3, c.R).ToOffset();
        int inside = row * w.Terrain.Width + col;

        var s = CreatureCatalog.DefaultAnimals().First(a => a.Id == "feldhase");
        var hare = sim.Creatures!.Spawn(w, s, inside, s.Maturity + 5f);
        w.Creatures.All.Add(hare);

        Assert.True(w.Building.WalledIn(inside));
        var path = new List<int>();
        sim.Creatures.FindPath(w, hare, inside, storage, path);
        Assert.Equal(storage, path.LastOrDefault());
        sim.Creatures.FindPath(w, hare, storage, inside, path);
        Assert.DoesNotContain(inside, path);
    }

    [Fact]
    public void Trennwand_BeideHaelftenBleibenUmschlossen()
    {
        var site = new BuildSite(1, 0f, 0f, 0f, 3);
        foreach (var k in Walls(4, 2)) site.Build(k, "holz");
        site.SetWall(new GridEdge(2, 0, false), true);
        site.SetWall(new GridEdge(2, 1, false), true);
        Assert.Equal(8, site.EnclosedCells(false).Count);
    }

    [Fact]
    public void UmrissGeschlossen_DachPlantSichSelbst_UndWartetAufDieWaende()
    {
        var sim = Arrived();
        var w = sim.World;
        var site = Site(w);
        var mat = MaterialCatalog.Get("holz")!;
        foreach (var k in Walls(3, 2)) w.Building.PlanPart(w, site, k, mat, 3);

        var roofs = site.Plans.Values.Where(p => p.Key.Kind == PartKind.Roof).ToList();
        Assert.Equal(6, roofs.Count);
        Assert.All(roofs, p => Assert.True(p.Auto));
        Assert.All(roofs, p => Assert.Equal(3, p.Urgency));
        // Wände stehen noch nicht: niemand deckt ein Dach in der Luft
        Assert.All(roofs, p => Assert.False(p.NeedsWork(w.Tick)));
    }

    [Fact]
    public void RaumWiederOffen_AutomatischeDaecherVerschwinden()
    {
        var sim = Arrived();
        var w = sim.World;
        var site = Site(w);
        var mat = MaterialCatalog.Get("holz")!;
        foreach (var k in Walls(2, 2)) w.Building.PlanPart(w, site, k, mat);
        Assert.Contains(site.Plans.Keys, k => k.Kind == PartKind.Roof);

        Assert.True(w.Building.Remove(site, new PartKey(PartKind.Wall, 0, 0, false)));
        Assert.DoesNotContain(site.Plans.Keys, k => k.Kind == PartKind.Roof);
    }

    [Fact]
    public void EntfernteDecke_KommtNichtVonSelbstZurueck()
    {
        var sim = Arrived();
        var w = sim.World;
        var site = Site(w);
        var mat = MaterialCatalog.Get("holz")!;
        foreach (var k in Walls(2, 2)) w.Building.PlanPart(w, site, k, mat);
        var roof = new PartKey(PartKind.Roof, 0, 0);
        Assert.True(w.Building.Remove(site, roof));
        // eine weitere Wand auf dem Platz plant die Dächer neu, die abgelehnte Bauzelle aber nicht
        w.Building.PlanPart(w, site, new PartKey(PartKind.Wall, 1, 0, false), mat);
        Assert.DoesNotContain(roof, site.Plans.Keys);
        Assert.Equal(3, site.Plans.Keys.Count(k => k.Kind == PartKind.Roof));
    }

    /// <summary>So baut der Architekt: vier gezogene Wände, die letzte schließt den Umriss.</summary>
    [Fact]
    public void GezogeneWaende_DachKommtMitDerLetztenWand()
    {
        var sim = Arrived();
        var w = sim.World;
        var site = Site(w);
        var mat = MaterialCatalog.Get("holz")!;
        bool Roofed() => site.Plans.Keys.Any(k => k.Kind == PartKind.Roof);
        void Drag(int x0, int z0, int x1, int z1) =>
            Assert.NotEmpty(w.Building.PlanWall(w, site.ToPlane(x0, z0), site.ToPlane(x1, z1), mat));
        Drag(0, 0, 3, 0);
        Drag(3, 0, 3, 2);
        Drag(3, 2, 0, 2);
        Assert.False(Roofed());
        Drag(0, 2, 0, 0);
        Assert.Equal(6, site.Plans.Keys.Count(k => k.Kind == PartKind.Roof));
        // erkannter Raum: geplant schon da, gebaut noch nicht
        Assert.Equal(6, Assert.Single(site.FindRooms(withPlans: true)).Cells.Count);
        Assert.Empty(site.FindRooms());
        // eine Tür statt einer Wand lässt den Raum geschlossen
        Assert.NotEmpty(w.Building.PlanWall(w, site.ToPlane(1, 0), site.ToPlane(2, 0), mat, kind: PartKind.Door));
        Assert.Equal(6, site.Plans.Keys.Count(k => k.Kind == PartKind.Roof));
    }

    [Fact]
    public void Foermlinge_BauenWaende_DannDasDach_RaumEntsteht()
    {
        var sim = Arrived();
        var w = sim.World;
        var site = Site(w);
        var mat = MaterialCatalog.Get("holz")!;
        foreach (var k in Walls(2, 2)) w.Building.PlanPart(w, site, k, mat, 3);
        Run(sim, 8);
        Assert.Empty(site.Plans);
        Assert.Equal(4, site.Roofs.Count);
        Assert.Single(site.FindRooms());
    }
}
