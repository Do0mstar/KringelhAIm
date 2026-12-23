using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Förmlinge, denen alle Trinkstellen ausgetrocknet sind, fragen die anderen und gehen dafür zum Lager zurück.</summary>
public class WasserwissenTests
{
    /// <summary>Lichtung ohne Wasser. Einer kennt keine Trinkstelle und ist durstig, einer steht am Lager.</summary>
    private static (Simulation Sim, Foermling Asker, Foermling Teller) Dry()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        Array.Clear(w.Ecology.WaterDepth);
        Array.Clear(w.Ecology.Moisture);
        w.FixedTimeOfDay = 0.5f;
        var asker = w.Village.Members.First(m => !m.IsPlayer);
        foreach (var m in w.Village.Members) { m.Places.RemoveAll(p => p.Kind == PlaceKind.Water); m.KnownWater = -1; m.Thirst = 0f; m.Hunger = 0f; m.Tiredness = 0f; }
        asker.Thirst = 0.6f;
        return (sim, asker, w.Village.Player!);
    }

    private static void Know(World w, Foermling f, int field)
    {
        f.Places.Add(new Place(PlaceKind.Water, field, w.Tick, 1f, 1f));
        f.KnownWater = field;
    }

    private static bool Learns(Simulation sim, Foermling f, int field, int ticks)
    {
        for (int i = 0; i < ticks; i++) { sim.Step(); if (f.KnownWater == field) return true; }
        return false;
    }

    /// <summary>Eine Stelle außer Sicht des Lagers.</summary>
    private static int Far(World w) => 2 * w.Terrain.Width + 2;

    [Fact]
    public void WerKeinWasserKennt_ErfaehrtEsVomNachbarn()
    {
        var (sim, asker, teller) = Dry();
        Know(sim.World, teller, Far(sim.World));
        Assert.True(Learns(sim, asker, Far(sim.World), 30));
    }

    [Fact]
    public void SelbstTrockenGeseheneStelle_WirdNichtGeglaubt()
    {
        var (sim, asker, teller) = Dry();
        Know(sim.World, teller, Far(sim.World));
        asker.DryWater[Far(sim.World)] = sim.World.Tick;
        Assert.False(Learns(sim, asker, Far(sim.World), 30));
    }

    [Fact]
    public void OhneBekanntesWasser_GehtErZumLagerZurueck()
    {
        var (sim, asker, _) = Dry();
        var w = sim.World;
        var t = w.Terrain;
        int storage = w.Village.StorageFields[0];
        asker.Field = asker.PreviousField = storage + 12;
        w.Creatures.RebuildIndex();
        int start = t.CoordOf(asker.Field).DistanceTo(t.CoordOf(storage)), nearest = start;
        for (int i = 0; i < 250 && nearest > 2; i++) { sim.Step(); nearest = Math.Min(nearest, t.CoordOf(asker.Field).DistanceTo(t.CoordOf(storage))); }
        Assert.True(start > 8 && nearest <= 2, $"kam nur bis auf {nearest} Felder ans Lager");
    }
}
