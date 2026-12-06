using Kringelheim.Sim;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Bauraster über dem Sechseck-Gelände (ADR 0010).</summary>
public class BuildingTests
{
    [Fact]
    public void FromPoint_IstDieUmkehrungVonCenter()
    {
        foreach (var h in new HexCoord(3, 4).Spiral(4))
        {
            var (x, y) = h.Center();
            Assert.Equal(h, HexCoord.FromPoint(x + 0.2f, y - 0.2f));
        }
    }

    [Fact]
    public void Geschlossener_Raum_WirdErkannt_AuchMitTuer()
    {
        var site = new BuildSite(1, 0, 0, 0.3f, 3);
        site.AddRectangleRoom(1, 1, 6, 4);
        var rooms = site.FindRooms();
        Assert.Single(rooms);
        Assert.Equal(24, rooms[0].Cells.Count);
    }

    [Fact]
    public void Fehlende_Wand_OeffnetDenRaum()
    {
        var site = new BuildSite(1, 0, 0, 0, 3);
        site.AddRectangleRoom(1, 1, 6, 4);
        site.SetWall(new GridEdge(1, 2, false), false); // Loch in der Westwand
        Assert.Empty(site.FindRooms());
    }

    [Fact]
    public void Zwei_Raeume_MitGemeinsamerWand()
    {
        var site = new BuildSite(1, 0, 0, 0, 3);
        site.AddRectangleRoom(1, 1, 4, 4);
        site.AddRectangleRoom(5, 1, 4, 4);
        Assert.Equal(2, site.FindRooms().Count);
    }

    [Fact]
    public void Bauplatz_WaechstInAlleRichtungen()
    {
        var site = new BuildSite(1, 0, 0, 0.4f, 3);
        site.AddRectangleRoom(-3, -2, 3, 2);
        Assert.Single(site.FindRooms());
        Assert.Contains(new GridCell(-3, -2), site.Footprint);
    }

    [Fact]
    public void Demo_SetztHaeuser_UndGehoelzeWeichen()
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 1337, demoBuildings: true);
        var b = sim.World.Building;
        Assert.True(b.Sites.Count >= 3);
        Assert.All(b.Sites, s => Assert.NotEmpty(s.FindRooms()));
        var t = sim.World.Terrain;
        Assert.All(b.Sites, s => Assert.All(s.FieldsUnder(t), i => Assert.Equal(s.Layer, t.Layers[i])));
        for (int i = 0; i < 20; i++) sim.Step();
        var trees = sim.World.Ecology.Plant("laubbaum")!.Density;
        for (int i = 0; i < trees.Length; i++) if (b.Occupied[i]) Assert.Equal(0f, trees[i]);
    }

    [Fact]
    public void Tiere_BetretenKeineHaeuser()
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 1337, demoBuildings: true);
        var w = sim.World;
        var t = w.Terrain;
        int blocked = Enumerable.Range(0, t.FieldCount).Count(i => w.Building.IsBlocked(t, i));
        Assert.True(blocked > 0);
        for (int day = 0; day < 4; day++)
        {
            for (int i = 0; i < w.Calendar.TicksPerDay; i++) sim.Step();
            Assert.All(w.Creatures.All, c => Assert.False(w.Building.IsBlocked(t, c.Field)));
        }
    }

    [Fact]
    public void Waende_VersperrenWege_TuerenNurFuerFoermlinge()
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 1337, demoBuildings: true);
        var w = sim.World;
        var t = w.Terrain;
        int walls = 0, doors = 0;
        for (int i = 0; i < t.FieldCount; i++)
        for (int d = 0; d < 6; d++)
        {
            byte c = w.Building.Crossing(i, d);
            if (c == BuildingState.WallBit) walls++;
            if ((c & BuildingState.DoorBit) != 0) doors++;
        }
        Assert.True(walls > 0);
        Assert.True(doors > 0);
    }

    [Fact]
    public void Advance_HaeltSichAnDasZeitbudget()
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 1337);
        sim.Speed = 100;
        int n = sim.Advance(1.0, maxTicksPerCall: 1000, budgetMs: 0);
        Assert.Equal(1, n); // Budget 0: genau ein Tick, der Rest verfällt
        Assert.True(sim.Advance(0.0) <= 1);
    }
}
