using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Funktionstests Phase 2 (Wahrnehmung, ADR 0018) im Teststand: Sichtkegel, Deckung, Licht, Hören, Sichtbudget, Streuung.
/// Alle Tiere hier ohne Streuung (Artwerte), damit die Abstände eindeutig sind.
/// </summary>
public class SenseTests
{
    private const int Middle = Teststand.Size / 2;
    private const float Noon = 0.5f, Midnight = 0f;
    private static int Field(int col, int row) => row * Teststand.Size + col;

    /// <summary>Freie Ebene ohne Gehölz, ein Tier in der Mitte mit Blick nach Osten.</summary>
    private static (Simulation Sim, Creature Animal) Plain(string species)
    {
        var (sim, c) = Teststand.Create(new("Sinne", species, Season.Summer), 1);
        foreach (var pl in sim.World.Ecology.Plants)
            if (pl.Species.Stratum == Oekosystem.Stratum.Canopy) Array.Clear(pl.Density);
        sim.World.Creatures.All.Clear();
        sim.World.Creatures.All.Add(c);
        Reset(c);
        return (sim, c);
    }

    private static void Reset(Creature c)
    {
        c.Senses = Senses.Of(c.Species);
        c.Facing = 0f; // Osten
    }

    /// <summary>Ein ruhendes Tier (steht, kein Schritt im Gange).</summary>
    private static Creature Put(Simulation sim, string species, int field)
    {
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == species);
        var c = sim.Creatures!.Spawn(sim.World, kind, field, kind.Maturity + 1f);
        Reset(c);
        sim.World.Creatures.All.Add(c);
        sim.World.Creatures.RebuildIndex();
        return c;
    }

    private static Perception Look(Simulation sim, Creature c, float timeOfDay) => sim.Creatures!.Perceive(sim.World, c, timeOfDay);

    [Fact]
    public void Jaeger_SiehtBeuteImKegel_NichtDahinter()
    {
        var (sim, fox) = Plain("fuchs"); // Kegel 150°
        var ahead = Put(sim, "feldhase", Field(Middle + 4, Middle));
        Assert.Same(ahead, Look(sim, fox, Midnight).Prey);

        var (sim2, fox2) = Plain("fuchs");
        Put(sim2, "feldhase", Field(Middle - 4, Middle)); // genau hinter ihm, ruhend: nicht zu hören
        Assert.Null(Look(sim2, fox2, Midnight).Prey);
        fox2.Facing = MathF.PI; // umgedreht
        Assert.NotNull(Look(sim2, fox2, Midnight).Prey);
    }

    [Fact]
    public void Wald_VerkuerztDieSicht()
    {
        var (open, fox) = Plain("fuchs"); // Sicht 6
        var hare = Put(open, "feldhase", Field(Middle + 4, Middle));
        Assert.Same(hare, Look(open, fox, Midnight).Prey);

        var (wood, fox2) = Plain("fuchs");
        Put(wood, "feldhase", Field(Middle + 4, Middle));
        var tree = wood.World.Ecology.Plant("laubbaum")!;
        for (int col = Middle + 1; col <= Middle + 3; col++) tree.Density[Field(col, Middle)] = 1f; // drei Felder dichter Wald dazwischen
        Assert.Null(Look(wood, fox2, Midnight).Prey); // 4 + 3 Felder Deckung > 6
    }

    [Fact]
    public void Tagtier_SiehtNachtsWeniger_NachttierNicht()
    {
        // Eichhörnchen (Tagtier, Sicht 4) und ein ruhender Marder in 3 Feldern
        var (sim, squirrel) = Plain("eichhoernchen");
        var marten = Put(sim, "marder", Field(Middle + 3, Middle));
        Assert.Same(marten, Look(sim, squirrel, Noon).Threat);
        Assert.Null(Look(sim, squirrel, Midnight).Threat);

        // Fuchs (Nachttier, Sicht 6): Hase in 4 Feldern nachts und tags (tags 80 %)
        var (sim2, fox) = Plain("fuchs");
        var hare = Put(sim2, "feldhase", Field(Middle + 4, Middle));
        Assert.Same(hare, Look(sim2, fox, Midnight).Prey);
        Assert.Same(hare, Look(sim2, fox, Noon).Prey);
        // tags sieht er weniger weit als nachts
        var cs = sim2.Creatures!;
        Assert.True(cs.LightFactor(ActivityTime.Night, CreatureSystem.Daylight(Noon)) < 1f);
        Assert.Equal(1f, cs.LightFactor(ActivityTime.Night, CreatureSystem.Daylight(Midnight)));
        Assert.True(cs.LightFactor(ActivityTime.Day, CreatureSystem.Daylight(Midnight)) < 0.4f);
    }

    [Fact]
    public void RuhendeMaus_IstNichtHoerbar_LaufendeSchon_AuchDurchWald()
    {
        var (sim, owl) = Plain("eule"); // Kegel 120°, Gehör 12
        owl.Facing = MathF.PI; // schaut nach Westen, die Maus ist im Rücken
        var mouse = Put(sim, "feldmaus", Field(Middle + 5, Middle));
        var tree = sim.World.Ecology.Plant("laubbaum")!;
        for (int col = Middle + 1; col <= Middle + 5; col++) tree.Density[Field(col, Middle)] = 1f;
        Assert.Null(Look(sim, owl, Midnight).Prey);

        mouse.MoveProgress = 0.5f; mouse.Ran = false; // geht: halb so weit hörbar wie rennend (6 Felder)
        Assert.Same(mouse, Look(sim, owl, Midnight).Prey);

        mouse.Field = Field(Middle + 8, Middle); // zu weit für ein gehendes Tier
        sim.World.Creatures.RebuildIndex();
        Assert.Null(Look(sim, owl, Midnight).Prey);
        mouse.Ran = true; // rennt: bis 12 Felder
        Assert.Same(mouse, Look(sim, owl, Midnight).Prey);
    }

    [Fact]
    public void Beute_BemerktDenRaeuber_MitDenselbenSinnen()
    {
        var (sim, hare) = Plain("feldhase"); // fast rundum: Kegel 350°
        hare.Facing = MathF.PI; // schaut nach Westen
        var fox = Put(sim, "fuchs", Field(Middle + 4, Middle)); // genau im toten Winkel, ruhend
        Assert.Null(Look(sim, hare, Noon).Threat);
        fox.MoveProgress = 0.5f; fox.Ran = true; // der Fuchs rennt heran: zu hören
        Assert.Same(fox, Look(sim, hare, Noon).Threat);
        fox.MoveProgress = 1f;
        hare.Facing = MathF.PI / 2; // seitwärts: im Kegel
        Assert.Same(fox, Look(sim, hare, Noon).Threat);
    }

    [Fact]
    public void Sichtbudget_BreitererKegel_SiehtWenigerWeit()
    {
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == "fuchs");
        var narrow = Senses.Of(kind);
        var wide = narrow with { SightAngle = narrow.SightAngle * 2f };
        Assert.Equal(narrow.Sight, narrow.SightRange(kind), 3);
        Assert.InRange(wide.SightRange(kind) / narrow.SightRange(kind), 0.70f, 0.71f);

        var (sim, fox) = Plain("fuchs");
        var hare = Put(sim, "feldhase", Field(Middle + 5, Middle));
        Assert.Same(hare, Look(sim, fox, Midnight).Prey); // Sicht 6
        fox.Senses = wide; // 300°, Sicht 4,2
        Assert.Null(Look(sim, fox, Midnight).Prey);
    }

    [Fact]
    public void Streuung_IstJeSeedGleich_UndHoechstensZehnProzent()
    {
        Senses[] Draw(ulong seed)
        {
            var (sim, _) = Teststand.Create(new("Sinne", "fuchs", Season.Summer), seed);
            var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == "reh");
            return Enumerable.Range(0, 50).Select(_ => sim.Creatures!.Spawn(sim.World, kind, Field(Middle, Middle), 10f).Senses).ToArray();
        }
        var a = Draw(7);
        Assert.Equal(a, Draw(7));
        Assert.NotEqual(a, Draw(8));
        var reh = CreatureCatalog.DefaultAnimals().First(x => x.Id == "reh");
        Assert.All(a, s =>
        {
            Assert.InRange(s.Sight / reh.Sight, 0.9f, 1.1f);
            Assert.InRange(s.Hearing / reh.Hearing, 0.9f, 1.1f);
            Assert.InRange(s.SightAngle / reh.SightAngle, 0.9f, 1.1f);
            Assert.Equal(1f, s.Practice);
        });
        Assert.True(a.Select(s => s.Sight).Distinct().Count() > 40, "jedes Tier hat eigene Werte");
    }

    [Fact]
    public void Foermlinge_HabenEigeneSinne_UndUebung()
    {
        var sim = SimulationSetup.CreateStandard(48, 48, 5, migration: false);
        SimulationSetup.Arrive(sim);
        var members = sim.World.Village.Members;
        Assert.True(members.Select(m => m.Senses.Sight).Distinct().Count() == members.Count);
        Assert.All(members, m => Assert.Equal(1f, m.Senses.Practice));
        // Übung wirkt auf alle Reichweiten
        var f = members[0];
        float before = f.Senses.SightRange(f.Species);
        f.Senses = f.Senses with { Practice = 1.2f };
        Assert.Equal(before * 1.2f, f.Senses.SightRange(f.Species), 3);
    }
}
