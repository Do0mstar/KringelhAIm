using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Abflussrichtung, Bäche und Erosion (ADR 0014).</summary>
public class RiverTests
{
    /// <summary>Welt ohne Gefälle: unterste Zeile Meer, alles andere Land auf <paramref name="layer"/>, ohne Feinhöhe.</summary>
    private static World FlatWorld(int size, int layer)
    {
        var world = new World(size, size, 7);
        var t = world.Terrain;
        for (int i = 0; i < t.FieldCount; i++)
        {
            t.SetLayer(i, i / t.Width == t.Height - 1 ? TerrainGrid.WaterLayer : layer);
            t.Relief[i] = 0f;
            world.Ecology.WaterDepth[i] = t.Layers[i] == 0 ? EcologyState.SeaLevel : 0f;
        }
        return world;
    }

    [Fact]
    public void Abflussrichtung_FuehrtAufEbenenZumAusgang()
    {
        var world = FlatWorld(24, 2);
        var t = world.Terrain;
        var dr = t.Drainage;
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.Layers[i] == TerrainGrid.WaterLayer) continue;
            // Dem Abfluss folgen: jeder Schritt fällt (Feinhöhe), der Weg endet am Ausgang
            int k = i, steps = 0;
            while (dr.Downstream[k] >= 0)
            {
                int j = dr.Downstream[k];
                if (t.Layers[j] > 0) Assert.True(dr.Tilt[j] < dr.Tilt[k], $"Feld {k} → {j} steigt an");
                k = j;
                Assert.True(++steps < t.FieldCount, "Abfluss läuft im Kreis");
            }
            Assert.False(dr.IsPit(t, i));
        }
        Assert.True(dr.Tilt.Max() > 0f);
    }

    [Fact]
    public void Senke_BleibtTeich_OhneFeinhoehe()
    {
        var world = FlatWorld(24, 3);
        var t = world.Terrain;
        int pit = 10 * t.Width + 10;
        t.SetLayer(pit, 2);
        var dr = t.Drainage;
        Assert.True(dr.IsPit(t, pit));
        Assert.Equal(3, dr.Spill[pit]);
        Assert.Equal(0f, dr.Tilt[pit]);
    }

    [Fact]
    public void Abflussrichtung_WirdNachGelaendeaenderungNeuGerechnet()
    {
        var world = FlatWorld(16, 2);
        var t = world.Terrain;
        int field = 5 * t.Width + 5;
        Assert.False(t.Drainage.IsPit(t, field));
        t.SetLayer(field, 1);
        Assert.True(t.Drainage.IsPit(t, field));
    }

    [Fact]
    public void Regen_FliesstAufEbenenAb()
    {
        // Ohne Feinhöhe bliebe Regen auf einer Ebene stehen, bis er verdunstet
        var world = FlatWorld(24, 2);
        var w = world.Ecology.WaterDepth;
        var t = world.Terrain;
        for (int i = 0; i < t.FieldCount; i++) if (t.Layers[i] > 0) w[i] = 0.05f;
        float before = Enumerable.Range(0, t.FieldCount).Where(i => t.Layers[i] > 0).Sum(i => w[i]);
        var hydro = new HydrologySystem { Evaporation = 0 };
        for (int k = 0; k < world.Calendar.TicksPerDay * 5; k++) hydro.Tick(world);
        float after = Enumerable.Range(0, t.FieldCount).Where(i => t.Layers[i] > 0).Sum(i => w[i]);
        Assert.True(after < before * 0.5f, $"Wasser auf der Ebene: vorher {before:0.00}, nachher {after:0.00}");
    }

    [Fact]
    public void Weltbau_SchneidetBachbetten_DieNurBergabFuehren()
    {
        var world = new World(96, 64, 3);
        var t = world.Terrain;
        Assert.NotEmpty(t.RiverSources);
        var dr = t.Drainage;
        foreach (int src in t.RiverSources)
        {
            int k = src, steps = 0;
            while (dr.Downstream[k] >= 0 && t.Layers[dr.Downstream[k]] > 0)
            {
                int j = dr.Downstream[k];
                Assert.True(t.Layers[j] <= t.Layers[k], $"Bachbett steigt von {k} nach {j} an");
                k = j;
                Assert.True(++steps < t.FieldCount);
            }
        }
    }

    [Fact]
    public void Bach_FuehrtWasser_UndGiltAlsBach()
    {
        var sim = SimulationSetup.CreateStandard(96, 64, 3, migration: false);
        var world = sim.World;
        for (int k = 0; k < world.Calendar.TicksPerDay * 10; k++) sim.Step();
        int streams = Enumerable.Range(0, world.Terrain.FieldCount).Count(world.Ecology.IsStream);
        Assert.True(streams > 20, $"Bachfelder: {streams}");
        // Jede Quelle liegt an einem Bach
        Assert.All(world.Ecology.Springs, s => Assert.True(world.Ecology.IsStream(s), $"Quelle {s} ohne Abfluss"));
    }

    [Fact]
    public void Grundwasser_TrittImTalWiederAus()
    {
        var world = FlatWorld(16, 2);
        var t = world.Terrain;
        var system = new MoistureSystem { Interval = 1, Diffusion = 0, Evaporation = 0, PlantUse = 0 };
        // Grundwasser überall voll: Was von oben nachströmt, findet keinen Platz und tritt aus,
        // am meisten dort, wo viel Land oberhalb abfließt
        var area = t.Drainage.Accumulate(i => t.Layers[i] > 0 ? 1f : 0f);
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.Layers[i] == 0) continue;
            world.Ecology.Groundwater[i] = Math.Min(system.GroundwaterCapacity, t.Layers[i] - EcologyState.SeaLevel);
            world.Ecology.Moisture[i] = 1f;
        }
        for (int k = 0; k < world.Calendar.TicksPerDay * 2; k++) { system.Tick(world); world.Tick++; }
        int valley = Enumerable.Range(0, t.FieldCount).Where(i => t.Layers[i] > 0).MaxBy(i => area[i]);
        int ridge = Enumerable.Range(0, t.FieldCount).First(i => t.Layers[i] > 0 && area[i] == 1f);
        Assert.True(world.Ecology.WaterDepth[valley] > 0.02f, $"Kein Wasser im Tal ausgetreten: {world.Ecology.WaterDepth[valley]}");
        Assert.True(world.Ecology.WaterDepth[ridge] < world.Ecology.WaterDepth[valley]);
    }

    [Fact]
    public void Erosion_LagertAb_WoDasGefaelleEndet()
    {
        // Steiler Hang auf eine Ebene: am Hang Abtrag, auf der Ebene darunter Anlandung
        var world = FlatWorld(24, 2);
        var t = world.Terrain;
        int high = 8 * t.Width + 12;
        t.SetLayer(high, 4);
        var hydro = new HydrologySystem { Evaporation = 0 };
        var erosion = new ErosionSystem();
        for (int k = 0; k < 2000; k++)
        {
            world.Ecology.WaterDepth[high] += 0.05f;
            hydro.Tick(world);
            erosion.Tick(world);
        }
        Assert.True(world.Ecology.SoilChange[high] < 0f || t.Layers[high] < 4, "Kein Abtrag am Hang");
        float deposited = Enumerable.Range(0, t.FieldCount).Where(i => i != high).Max(i => world.Ecology.SoilChange[i]);
        Assert.True(deposited > 0f, "Nirgends abgelagert");
    }

    [Fact]
    public void Bach_HaeltSeinWasser_ImFlachenTiefland()
    {
        // Ebene auf Schicht 1: das Bett kann nicht tiefer liegen, die Uferkante hält das Wasser im Bach
        var world = FlatWorld(24, 1);
        var t = world.Terrain;
        var dr = t.Drainage;
        int src = 4 * t.Width + 12;
        for (int k = src; k >= 0 && t.Layers[k] > 0; k = dr.Downstream[k]) t.RiverBed[k] = true;
        var hydro = new HydrologySystem { Evaporation = 0 };
        for (int k = 0; k < world.Calendar.TicksPerDay * 2; k++) { world.Ecology.WaterDepth[src] += 0.01f; hydro.Tick(world); }
        var w = world.Ecology.WaterDepth;
        float inBed = Enumerable.Range(0, t.FieldCount).Where(i => t.RiverBed[i]).Sum(i => w[i]);
        float outside = Enumerable.Range(0, t.FieldCount).Where(i => !t.RiverBed[i] && t.Layers[i] > 0).Sum(i => w[i]);
        Assert.True(outside < inBed * 0.05f, $"Wasser im Bach {inBed:0.00}, daneben {outside:0.00}");
    }
}
