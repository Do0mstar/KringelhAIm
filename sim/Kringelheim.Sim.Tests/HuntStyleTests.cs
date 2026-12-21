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
    [Fact]
    public void Jagdweise_Artdaten_WieInAdr0022()
    {
        var a = CreatureCatalog.DefaultAnimals().ToDictionary(x => x.Id);
        Assert.Equal((HuntStyle.Ambush, 0.04f), (a["eule"].HuntStyle, a["eule"].HuntRecovery!.Value));
        Assert.Equal(HuntStyle.Stalk, a["fuchs"].HuntStyle);
        Assert.Equal(HuntStyle.Stalk, a["marder"].HuntStyle);
        Assert.Equal(HuntStyle.Stalk, a["dachs"].HuntStyle);
        Assert.Equal((HuntStyle.Chase, 0.25f), (a["wolf"].HuntStyle, a["wolf"].HuntRecovery!.Value));
    }

    [Fact]
    public void Erholung_AusserhalbDerGrenzen_KlareFehlermeldung()
    {
        string json = Kringelheim.Sim.Oekosystem.SpeciesCatalog.ReadEmbedded("tiere.json")
            .Replace("\"huntRecovery\": 0.04", "\"huntRecovery\": 2");
        var e = Assert.Throws<InvalidDataException>(() => CreatureCatalog.LoadAnimals(json));
        Assert.Contains("eule: huntRecovery", e.Message);
    }

    /// <summary>Blick zum Beutetier: Seit ADR 0024 folgt ein Jäger nur, was er wahrnimmt, sonst der vermuteten Stelle.</summary>
    private static void LookAt(Creature c, Creature to, World w)
    {
        var t = w.Terrain;
        var (cx, cy) = t.CoordOf(to.Field).Center();
        var (hx, hy) = t.CoordOf(c.Field).Center();
        c.Facing = MathF.Atan2(cy - hy, cx - hx);
    }

    [Theory]
    [InlineData("fuchs", 3, false)] // Pirsch: geht heran
    [InlineData("fuchs", 2, true)]  // nah genug: rennt
    [InlineData("wolf", 4, true)]   // Hetze: rennt schon von weiter her
    [InlineData("wolf", 5, false)]
    public void Anschleichen_RenntErstNah(string hunter, int distance, bool runs)
    {
        var (sim, h, prey) = Pair(hunter, "feldhase", distance);
        sim.World.FixedTimeOfDay = 0.5f; // mittags: Fuchs und Wolf sehen weit genug
        LookAt(h, prey, sim.World);
        h.Hunger = 0.9f; h.Foraging = true;
        h.TargetCreature = prey;
        h.Action = ActionKind.Hunt;
        h.StepCooldown = 0;
        sim.Creatures!.ActHunt(sim.World, h);
        Assert.Equal(runs, h.Ran);
    }

    [Fact]
    public void Anschleichen_BeuteRennt_JaegerRenntMit()
    {
        var (sim, h, prey) = Pair("fuchs", "feldhase", 4);
        sim.World.FixedTimeOfDay = 0.5f;
        LookAt(h, prey, sim.World);
        h.TargetCreature = prey; h.Action = ActionKind.Hunt; h.StepCooldown = 0;
        prey.Ran = true;
        sim.Creatures!.ActHunt(sim.World, h);
        Assert.True(h.Ran);
    }

    [Fact]
    public void Ansitz_Waldkauz_IstNichtZuHoeren()
    {
        var (sim, owl, mouse) = Pair("eule", "feldmaus", distance: 2);
        var w = sim.World;
        owl.MoveProgress = 0.5f; owl.Ran = true;
        mouse.Facing = owl.Facing = 0f;
        mouse.Senses = mouse.Senses with { SightAngle = 10f }; // schaut weg: nur das Gehör zählt
        var t = w.Terrain;
        float toOwl = MathF.Atan2(t.CoordOf(owl.Field).Center().Y - t.CoordOf(mouse.Field).Center().Y,
                                  t.CoordOf(owl.Field).Center().X - t.CoordOf(mouse.Field).Center().X);
        mouse.Facing = toOwl + MathF.PI;
        Assert.Null(sim.Creatures!.Perceive(w, mouse, 0f).Threat);
        var fox = sim.Creatures.Spawn(w, CreatureCatalog.DefaultAnimals().First(a => a.Id == "fuchs"), owl.Field, 30f);
        fox.MoveProgress = 0.5f; fox.Ran = true;
        w.Creatures.All.Add(fox); w.Creatures.RebuildIndex();
        Assert.Same(fox, sim.Creatures.Perceive(w, mouse, 0f).Threat); // ein rennender Fuchs ist zu hören
    }
}
