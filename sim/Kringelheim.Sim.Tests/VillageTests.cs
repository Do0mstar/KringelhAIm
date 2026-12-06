using Kringelheim.Sim;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Meilenstein 2, Schritt 1: Ankunft, Stapel und Lager, Tragen, Spielfigur, bekanntes Gebiet, Chronik.</summary>
public class VillageTests
{
    private static Simulation Arrived(int days = 2, bool houses = false)
    {
        var sim = SimulationSetup.CreateStandard(64, 64, 1337, demoBuildings: houses);
        Run(sim, days);
        SimulationSetup.Arrive(sim);
        return sim;
    }

    private static void Run(Simulation sim, float days)
    {
        long n = (long)(days * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < n; i++) sim.Step();
    }

    [Fact]
    public void Ankunft_BringtFoermlingeStapelUndLager()
    {
        var sim = Arrived();
        var v = sim.World.Village;
        Assert.True(v.HasArrived);
        Assert.Equal(6, v.Members.Count);
        Assert.NotNull(v.Player);
        Assert.Single(v.Members, m => m.IsPlayer);
        Assert.Single(v.StorageFields);
        int storage = v.StorageFields[0];
        Assert.True(sim.World.Stacks.Total(new[] { storage }, g => g.Id == "beeren") >= 100f);
        Assert.True(v.Known[storage]);
        Assert.False(v.Known.All(k => k)); // der Rest liegt im Nebel
        Assert.Contains(v.Chronicle, e => e.Text.StartsWith("Ankunft"));
        Assert.Equal(v.Members.Select(m => m.Name).Distinct().Count(), v.Members.Count);
    }

    [Fact]
    public void Foermlinge_UeberlebenDieErstenTage_UndEssenAusDemLager()
    {
        var sim = Arrived();
        var v = sim.World.Village;
        float before = v.StorageFood;
        Run(sim, 8);
        Assert.Equal(6, v.Members.Count(m => m.Alive));
        Assert.All(v.Members, m => Assert.True(m.Hunger < 0.9f && m.Thirst < 0.9f));
        Assert.NotEqual(before, v.StorageFood); // gegessen oder gesammelt
    }

    [Fact]
    public void Herumliegende_Stapel_WerdenInsLagerGetragen()
    {
        var sim = Arrived();
        var w = sim.World;
        var v = w.Village;
        int storage = v.StorageFields[0];
        // ein Stapel Holz drei Felder weiter, auf begehbarem Land
        var t = w.Terrain;
        int spot = HexCoord.SpiralOffsets(4).Select(o => t.CoordOf(storage) + o.Offset)
            .Where(h => t.InBounds(h.ToOffset().Col, h.ToOffset().Row) && h.DistanceTo(t.CoordOf(storage)) >= 3)
            .Select(h => h.ToOffset().Row * t.Width + h.ToOffset().Col)
            .First(j => t.Layers[j] > 0 && w.Ecology.WaterDepth[j] < 0.05f && !w.Building.IsBlocked(t, j));
        var holz = GoodsCatalog.Get("holz");
        float inStorage = w.Stacks.Total(new[] { storage }, g => g == holz);
        w.Stacks.Put(spot, holz, 6);
        Run(sim, 4);
        Assert.Equal(0f, w.Stacks.Total(new[] { spot }, g => g == holz));
        Assert.True(w.Stacks.Total(new[] { storage }, g => g == holz) + v.Members.Where(m => m.Carried == holz).Sum(m => m.CarriedAmount) >= inStorage + 5.9f);
    }

    [Fact]
    public void Spielfigur_LaeuftZumAngeklicktenFeld_UndDecktGebietAuf()
    {
        var sim = Arrived();
        var w = sim.World;
        var t = w.Terrain;
        var p = w.Village.Player!;
        int knownBefore = w.Village.Known.Count(k => k);
        // ein Ziel etwa zwölf Felder entfernt, das erreichbar ist
        var path = new List<int>();
        int goal = Enumerable.Range(0, t.FieldCount).First(j =>
        {
            if (t.CoordOf(j).DistanceTo(t.CoordOf(p.Field)) != 12 || t.Layers[j] <= 0 || w.Ecology.WaterDepth[j] > 0.05f) return false;
            sim.Creatures!.FindPath(w, p, p.Field, j, path);
            return path.Count > 0 && path[^1] == j;
        });
        CreatureSystem.OrderMove(w, goal);
        for (int i = 0; i < 2000 && p.Field != goal; i++) sim.Step();
        Assert.Equal(goal, p.Field);
        Assert.True(w.Village.Known.Count(k => k) > knownBefore);
        Assert.True(w.Village.Known[goal]);
    }

    [Fact]
    public void Wegsuche_FuehrtUmHaeuserHerum()
    {
        var sim = Arrived(houses: true);
        var w = sim.World;
        var t = w.Terrain;
        var site = w.Building.Sites[0];
        var p = w.Village.Player!;
        // von einer Seite eines Hauses zur anderen
        var under = Enumerable.Range(0, t.FieldCount).Where(j => w.Building.IsBlocked(t, j)).ToHashSet();
        var path = new List<int>();
        var (cx, cy) = site.Center();
        var center = HexCoord.FromPoint(cx, cy);
        int a = -1, b = -1;
        foreach (var (o, d) in HexCoord.SpiralOffsets(4))
        {
            if (d != 3) continue;
            var h = center + o;
            var (col, row) = h.ToOffset();
            if (!t.InBounds(col, row)) continue;
            int j = row * t.Width + col;
            if (under.Contains(j) || t.Layers[j] <= 0) continue;
            if (a < 0) a = j; else if (t.CoordOf(j).DistanceTo(t.CoordOf(a)) >= 5) { b = j; break; }
        }
        Assert.True(a >= 0 && b >= 0);
        sim.Creatures!.FindPath(w, p, a, b, path);
        Assert.NotEmpty(path);
        // Förmlinge dürfen ins Haus, aber nur durch Türen, nie durch Wände
        int prev = a;
        foreach (int step in path)
        {
            int dir = Enumerable.Range(0, 6).First(d => t.NeighborIndices[prev * 6 + d] == step);
            byte cross = w.Building.Crossing(prev, dir);
            Assert.True(cross == 0 || (cross & BuildingState.DoorBit) != 0);
            prev = step;
        }
    }

    [Fact]
    public void Lager_NurImBekanntenGebiet()
    {
        var sim = Arrived();
        var w = sim.World;
        var t = w.Terrain;
        int unknown = Enumerable.Range(0, t.FieldCount).First(i => t.Layers[i] > 0 && !w.Village.Known[i]);
        Assert.False(w.Village.SetStorage(t, unknown, true));
        int known = Enumerable.Range(0, t.FieldCount).First(i => t.Layers[i] > 0 && w.Village.Known[i] && !w.Village.Storage[i]);
        Assert.True(w.Village.SetStorage(t, known, true));
        Assert.Equal(2, w.Village.StorageFields.Count);
    }
}
