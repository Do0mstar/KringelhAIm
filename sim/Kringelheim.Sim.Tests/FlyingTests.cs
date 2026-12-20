using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Fliegen (ADR 0022): über Wasser, Steilstufen und Häuser, keine Duftspur, kein Schlaf über Wasser.</summary>
public class FlyingTests
{
    [Fact]
    public void Flieger_UeberquertWasser_GaengerNicht()
    {
        var (sim, owl, mouse) = HuntStyleTests.Pair("eule", "feldmaus");
        var w = sim.World;
        var nb = w.Terrain.NeighborIndices;
        int j = nb[owl.Field * 6];
        w.Ecology.WaterDepth[j] = 3f; // tiefes Wasser nebenan
        Assert.True(sim.Creatures!.CanEnter(w, owl, owl.Field, j));
        Assert.False(sim.Creatures.CanEnter(w, mouse, mouse.Field, j));
    }

    [Fact]
    public void Flieger_UeberquertSteilstufe()
    {
        var (sim, owl, mouse) = HuntStyleTests.Pair("eule", "feldmaus");
        var w = sim.World;
        var t = w.Terrain;
        int j = t.NeighborIndices[owl.Field * 6 + 1];
        t.Layers[j] = (byte)(t.Layers[owl.Field] + sim.Creatures!.MaxClimb + 2);
        Assert.False(sim.Creatures.CanEnter(w, mouse, mouse.Field, j));
        Assert.True(sim.Creatures.CanEnter(w, owl, owl.Field, j)); // Waldkauz lebt in jeder Höhe (0 bis 1)
    }

    [Fact]
    public void Flieger_HinterlaesstKeineDuftspur()
    {
        var (sim, owl, mouse) = HuntStyleTests.Pair("eule", "feldmaus", distance: 3);
        var w = sim.World;
        int owlStart = owl.Field, mouseStart = mouse.Field;
        int ch = w.Scent!.ChannelOf(owl.Species), mch = w.Scent.ChannelOf(mouse.Species);
        for (int i = 0; i < 200 && (owl.Field == owlStart || mouse.Field == mouseStart); i++)
        {
            owl.Tiredness = mouse.Tiredness = 0f; owl.Hunger = mouse.Hunger = 0.1f;
            sim.Creatures!.Tick(w); w.Tick++;
        }
        Assert.NotEqual(owlStart, owl.Field);
        Assert.NotEqual(mouseStart, mouse.Field);
        Assert.Equal(0f, w.Scent.Ground[owlStart * w.Scent.Channels + ch]);
        Assert.True(w.Scent.Ground[mouseStart * w.Scent.Channels + mch] > 0f);
    }

    [Fact]
    public void Flieger_UeberWasser_FliegtZumSchlafenAnLand()
    {
        var (sim, owl, _) = HuntStyleTests.Pair("eule", "feldmaus");
        var w = sim.World;
        int start = owl.Field;
        w.Ecology.WaterDepth[start] = 3f; // steht über tiefem Wasser
        owl.Tiredness = 0.9f; owl.Hunger = 0.1f; owl.Thirst = 0.1f;
        for (int i = 0; i < 40 && owl.Field == start; i++) { sim.Creatures!.Tick(w); w.Tick++; }
        Assert.NotEqual(start, owl.Field);
        Assert.False(sim.Creatures!.OverWater(w, owl));
    }
}
