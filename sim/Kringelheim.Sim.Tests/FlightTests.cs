using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Phase 6 (ADR 0024): zwischendurch wirklich wahrnehmen (Punkt 1) und Flucht mit Ausdauer, Deckung und Ausgang (Punkt 2).
/// </summary>
public class FlightTests
{
    private const int Middle = Teststand.Size / 2;
    private static int Field(int col, int row) => row * Teststand.Size + col;

    private static (Simulation Sim, Creature Animal) Plain(string species, float hunger, ulong seed = 1)
    {
        var (sim, c) = Teststand.Create(new("Flucht", species, Season.Summer, Density: 0f, Hunger: hunger), seed);
        Array.Fill(sim.World.Ecology.Moisture, 0.9f);
        foreach (var pl in sim.World.Ecology.Plants) Array.Clear(pl.Density);
        sim.World.FixedTimeOfDay = 0.5f;
        Array.Clear(sim.World.Ecology.WaterDepth);
        c.Senses = Senses.Of(c.Species);
        c.Facing = 0f;
        return (sim, c);
    }

    private static Creature Add(Simulation sim, string species, int field)
    {
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == species);
        var o = sim.Creatures!.Spawn(sim.World, kind, field, kind.Maturity + 1f);
        o.Senses = Senses.Of(kind);
        sim.World.Creatures.All.Add(o);
        return o;
    }

    private static void Facing(Creature c, Creature to, World w)
    {
        var t = w.Terrain;
        var (cx, cy) = t.CoordOf(to.Field).Center();
        var (hx, hy) = t.CoordOf(c.Field).Center();
        c.Facing = MathF.Atan2(cy - hy, cx - hx);
    }

    // ---------- Punkt 1: zwischen zwei Entscheidungen wirklich wahrnehmen ----------

    [Fact]
    public void BeuteZwischenEntscheidungenAusserSicht_JaegerFolgtNichtDemEchtenStandort_SondernDerVermutung()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        var w = sim.World;
        w.FixedTimeOfDay = 0f; // Nacht: der Fuchs sieht voll
        fox.Foraging = true; fox.Thirst = 0f; fox.Tiredness = 0f;
        var hare = Add(sim, "feldhase", Field(Middle + 4, Middle));
        hare.PreviousField = Field(Middle + 3, Middle); // lief nach Osten
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000;
        Facing(fox, hare, w);
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(hare, fox.TargetCreature);
        int foxAt = fox.Field;

        // Zwischen zwei Entscheidungen: der Hase ist weg (weit westlich), der Fuchs entscheidet nicht neu
        hare.Field = hare.PreviousField = Field(Middle - 20, Middle);
        w.Scent.Clear();
        fox.StepCooldown = 0;
        sim.Step();
        int predicted = Field(Middle + 5, Middle); // ein Feld weiter nach Osten
        Assert.Null(fox.TargetCreature);
        Assert.Equal(predicted, fox.TargetField);
        Assert.True(fox.Field > foxAt, "der Fuchs geht zur vermuteten Stelle, nicht zum echten Standort");
    }

    [Fact]
    public void BeuteStirbtZwischenEntscheidungen_JaegerMerktEsErstAnDerVermutetenStelle()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        var w = sim.World;
        w.FixedTimeOfDay = 0f;
        fox.Foraging = true; fox.Thirst = 0f; fox.Tiredness = 0f;
        var hare = Add(sim, "feldhase", Field(Middle + 4, Middle));
        hare.PreviousField = Field(Middle + 3, Middle);
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000;
        Facing(fox, hare, w);
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(hare, fox.TargetCreature);

        hare.Field = hare.PreviousField = Field(Middle - 20, Middle); // außer Sicht
        hare.Cause = DeathCause.Age;                                  // und tot
        w.Scent.Clear();
        fox.StepCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Hunt, fox.Action);
        Assert.Null(fox.TargetCreature);
        Assert.Equal(Field(Middle + 5, Middle), fox.TargetField); // geht zur vermuteten Stelle
    }

    [Fact]
    public void RaeuberZwischenEntscheidungenAusserSicht_BeuteWeichtNichtMehrSeinemEchtenStandortAus()
    {
        var (sim, hare) = Plain("feldhase", 0f);
        var w = sim.World;
        hare.Thirst = 0f; hare.Tiredness = 0f;
        var fox = Add(sim, "fuchs", Field(Middle + 3, Middle));
        fox.PreviousField = Field(Middle + 4, Middle); // kam von Osten
        fox.Action = ActionKind.Sleep; fox.DecisionCooldown = 100000;
        Facing(hare, fox, w);
        hare.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(fox, hare.TargetCreature);
        var t = w.Terrain;
        int foxField = fox.Field;
        Assert.Equal(4, t.CoordOf(hare.Field).DistanceTo(t.CoordOf(foxField))); // weicht aus, ein Feld weiter weg

        // Zwischen zwei Entscheidungen: der Fuchs ist weit westlich (hinter dem Hasen), außer Sicht
        fox.Field = fox.PreviousField = Field(Middle - 15, Middle);
        w.Scent.Clear();
        hare.StepCooldown = 0;
        int before = hare.Field;
        sim.Step();
        Assert.Null(hare.TargetCreature);
        int predicted = Field(Middle + 2, Middle); // ein Feld weiter nach Westen, wo der Fuchs hinlief
        Assert.Equal(predicted, hare.TargetField);
        // weiter weg von der vermuteten Stelle (wo der Fuchs hinlief), also hin zum echten Fuchs im Westen
        Assert.True(t.CoordOf(hare.Field).DistanceTo(t.CoordOf(predicted)) >
                    t.CoordOf(before).DistanceTo(t.CoordOf(predicted)));
        Assert.True(t.CoordOf(hare.Field).DistanceTo(t.CoordOf(fox.Field)) <=
                    t.CoordOf(before).DistanceTo(t.CoordOf(fox.Field)),
                    $"vorher {before} ({t.CoordOf(before)}), nachher {hare.Field} ({t.CoordOf(hare.Field)}), Fuchs {fox.Field} ({t.CoordOf(fox.Field)}), vermutet {predicted} ({t.CoordOf(predicted)})");
    }

    [Fact]
    public void WahrgenommenesZiel_WirdWeiterVerfolgt()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        var w = sim.World;
        w.FixedTimeOfDay = 0f;
        fox.Foraging = true; fox.Thirst = 0f; fox.Tiredness = 0f;
        var hare = Add(sim, "feldhase", Field(Middle + 4, Middle));
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000;
        Facing(fox, hare, w);
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(hare, fox.TargetCreature);
        Assert.False(fox.Ran, "Pirsch: geht heran");
        fox.StepCooldown = 0;
        sim.Step(); // kein neuer Entscheid, der Hase ist noch in Sicht
        Assert.Same(hare, fox.TargetCreature);
        Assert.True(w.Terrain.CoordOf(fox.Field).DistanceTo(w.Terrain.CoordOf(hare.Field)) < 4);
    }

    [Fact]
    public void GeruchAnDerNase_HaeltDasZiel_AuchWennEsNichtMehrZuSehenIst()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        var w = sim.World;
        var hare = Add(sim, "feldhase", Field(Middle + 2, Middle));
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000;
        fox.Facing = MathF.PI; // schaut nach Westen, der Hase steht östlich hinter ihm; still, ohne Deckung
        w.Creatures.RebuildIndex();
        Assert.False(sim.Creatures!.PerceivesCreature(w, fox, hare, w.TimeOfDay));
        w.Scent.EmitAir(fox.Field, w.Scent.ChannelOf(hare.Species), 1f);
        Assert.True(sim.Creatures.PerceivesCreature(w, fox, hare, w.TimeOfDay));
        w.Scent.Clear();
        Assert.False(sim.Creatures.PerceivesCreature(w, fox, hare, w.TimeOfDay));
    }
}
