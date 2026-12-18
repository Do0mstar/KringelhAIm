using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>Phase 5 (ADR 0022): Überraschung, Beute unter dem Schnee, Jagdweise und Erholung.</summary>
public class HuntStyleTests
{
    internal static (Simulation Sim, Creature Hunter, Creature Prey) Pair(string hunter, string prey, int distance = 0, ulong seed = 21)
    {
        var sim = SimulationSetup.CreateStandard(48, 48, seed, migration: false);
        var w = sim.World;
        w.Creatures.All.Clear();
        foreach (var p in w.Ecology.Plants) Array.Clear(p.Density);
        Array.Clear(w.Ecology.WaterDepth);
        var t = w.Terrain;
        var hs = CreatureCatalog.DefaultAnimals().First(a => a.Id == hunter);
        var ps = CreatureCatalog.DefaultAnimals().First(a => a.Id == prey);
        int center = t.Height / 2 * t.Width + t.Width / 2;
        int field = Enumerable.Range(0, t.FieldCount)
            .Where(i => t.Layers[i] > TerrainGrid.WaterLayer && ps.LivesAt(t.Elevation(i)) && hs.LivesAt(t.Elevation(i)))
            .OrderBy(i => t.CoordOf(i).DistanceTo(t.CoordOf(center))).First();
        int hunterField = field;
        if (distance > 0)
        {
            var target = t.CoordOf(field);
            hunterField = Enumerable.Range(0, t.FieldCount)
                .Where(i => t.Layers[i] > TerrainGrid.WaterLayer && hs.LivesAt(t.Elevation(i)) && t.CoordOf(i).DistanceTo(target) == distance
                            && Math.Abs(t.Layers[i] - t.Layers[field]) == 0)
                .First();
        }
        var h = sim.Creatures!.Spawn(w, hs, hunterField, hs.Maturity + 1f);
        var m = sim.Creatures.Spawn(w, ps, field, ps.Maturity + 1f);
        w.Creatures.All.Add(h);
        w.Creatures.All.Add(m);
        w.Creatures.RebuildIndex();
        return (sim, h, m);
    }

    [Fact]
    public void Ueberraschung_SchlafendeBeute_TrifftBesser_FliehendeSchlechter()
    {
        var (sim, owl, mouse) = Pair("eule", "feldmaus");
        var w = sim.World;
        var cs = sim.Creatures!;
        mouse.Action = ActionKind.Wander;
        Assert.Equal(PreyAwareness.Unaware, cs.Awareness(w, mouse));
        float unaware = cs.HuntChance(w, owl, mouse);
        mouse.Action = ActionKind.Sleep;
        Assert.Equal(PreyAwareness.Asleep, cs.Awareness(w, mouse));
        float asleep = cs.HuntChance(w, owl, mouse);
        mouse.Action = ActionKind.Wander;
        mouse.LastThreat = new Sighting(owl.Field, owl.Field, w.Tick);
        Assert.Equal(PreyAwareness.Aware, cs.Awareness(w, mouse));
        float aware = cs.HuntChance(w, owl, mouse);
        mouse.Action = ActionKind.Flee;
        float fleeing = cs.HuntChance(w, owl, mouse);
        Assert.True(asleep > unaware && unaware > aware && aware > fleeing, $"{asleep} {unaware} {aware} {fleeing}");
        Assert.Equal(owl.Species.HuntSkill, aware, 3); // ohne Deckung und Schnee: nur das Geschick
        Assert.True(asleep <= cs.MaxHuntChance);
    }

    [Fact]
    public void Ueberraschung_AlteGefahr_IstVergessen()
    {
        var (sim, _, mouse) = Pair("eule", "feldmaus");
        var w = sim.World;
        mouse.LastThreat = new Sighting(mouse.Field, mouse.Field, w.Tick);
        w.Tick += w.Calendar.TicksPerDay; // ein Tag später
        Assert.Equal(PreyAwareness.Unaware, sim.Creatures!.Awareness(w, mouse));
    }
    [Fact]
    public void Schnee_MausDarunter_NurZuHoeren_WennSieSichBewegt()
    {
        var (sim, owl, mouse) = Pair("eule", "feldmaus", distance: 3);
        var w = sim.World;
        var cs = sim.Creatures!;
        owl.Facing = 0f;
        owl.Senses = owl.Senses with { SightAngle = 360f }; // Rundumsicht, damit nur der Schnee zählt
        Assert.NotNull(cs.Perceive(w, owl, 0f).Prey);
        w.Ecology.Snow[mouse.Field] = 1f;
        Assert.Null(cs.Perceive(w, owl, 0f).Prey); // still unter dem Schnee: weder zu sehen noch zu hören
        mouse.MoveProgress = 0.5f; // bewegt sich (geht)
        Assert.NotNull(cs.Perceive(w, owl, 0f).Prey); // Gehör 12 × 0,5 × 0,7 reicht über 3 Felder
    }

    [Fact]
    public void Schnee_GuterHoerer_TrifftBesser_AlsSchlechterHoerer()
    {
        var (sim, owl, mouse) = Pair("eule", "feldmaus");
        var w = sim.World;
        var cs = sim.Creatures!;
        var marten = cs.Spawn(w, CreatureCatalog.DefaultAnimals().First(a => a.Id == "marder"), mouse.Field, 30f);
        float owlOpen = cs.HuntChance(w, owl, mouse), martenOpen = cs.HuntChance(w, marten, mouse);
        w.Ecology.Snow[mouse.Field] = 1f;
        Assert.Equal(owlOpen * (1f - cs.SnowHideHeard), cs.HuntChance(w, owl, mouse), 3);
        Assert.Equal(martenOpen * (1f - cs.SnowHide), cs.HuntChance(w, marten, mouse), 3);
    }
}
