using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Phase 4: Geruchsfeld und Riechen (ADR 0021). Teststand-Welt (eben, 48×48), Wind von Hand gesetzt.
/// </summary>
public class ScentTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int Middle = Teststand.Size / 2;
    private static int Field(int col, int row) => row * Teststand.Size + col;

    /// <summary>Teststand ohne Wasserlöcher (sie schlucken Geruch), ohne Bewuchs, mit Wind in eine Richtung.</summary>
    private static (Simulation Sim, Creature Animal) Plain(string species, float hunger, float windMs = 0f, float windDir = 0f,
        string? plant = null, float plantDensity = 0f, ulong seed = 1)
    {
        var (sim, c) = Teststand.Create(new("Geruch", species, Season.Summer, Density: 0f, Hunger: hunger), seed);
        var w = sim.World;
        Array.Clear(w.Ecology.WaterDepth);
        Array.Fill(w.Ecology.Moisture, 0.9f); // überall feucht genug zum Trinken
        foreach (var pl in w.Ecology.Plants) Array.Clear(pl.Density);
        if (plant != null) Array.Fill(w.Ecology.Plant(plant)!.Density, plantDensity);
        Array.Fill(w.Ecology.Wind, windMs);
        w.Ecology.Weather.WindDirection = windDir;
        w.FixedTimeOfDay = 0.5f;
        w.Scent.Clear();
        c.Senses = Senses.Of(c.Species);
        c.Facing = 0f;
        c.Thirst = 0f; c.Tiredness = 0f;
        return (sim, c);
    }

    private static Creature Add(Simulation sim, string species, int field)
    {
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == species);
        var o = sim.Creatures!.Spawn(sim.World, kind, field, kind.Maturity + 1f);
        o.Senses = Senses.Of(kind);
        sim.World.Creatures.All.Add(o);
        sim.World.Creatures.RebuildIndex();
        return o;
    }

    private static void Asleep(Creature c) { c.Action = ActionKind.Sleep; c.DecisionCooldown = 1_000_000; c.Tiredness = 1f; }

    private static ScentSystem System(Simulation sim) => sim.Systems.OfType<ScentSystem>().First();

    private static void Warm(Simulation sim, int updates = 40)
    {
        var sys = System(sim);
        for (int k = 0; k < updates; k++) sys.Update(sim.World, sys.Interval);
    }

    private static float Total(World w, int channel)
    {
        float sum = 0f;
        for (int i = 0; i < w.Terrain.FieldCount; i++) sum += w.Scent.At(i, channel);
        return sum;
    }

    [Fact]
    public void Geruch_TreibtMitDemWind_ImLeeStaerkerAlsImLuv()
    {
        var (sim, fox) = Plain("fuchs", 0f, windMs: 4f, windDir: 0f); // weht nach Osten
        Asleep(fox);
        Warm(sim);
        int ch = sim.World.Scent.ChannelOf(fox.Species);
        float lee = sim.World.Scent.At(Field(Middle + 5, Middle), ch);
        float luv = sim.World.Scent.At(Field(Middle - 5, Middle), ch);
        Assert.True(lee > 0.01f, $"Lee {lee}");
        Assert.True(lee > 100f * luv, $"Lee {lee}, Luv {luv}");
    }

    [Fact]
    public void Geruch_Zerfaellt_MitDerHalbwertszeit()
    {
        var (sim, fox) = Plain("fuchs", 0f);
        sim.World.Creatures.All.Clear();
        var w = sim.World;
        int ch = w.Scent.ChannelOf(fox.Species);
        w.Scent.EmitAir(Field(Middle, Middle), ch, 1f);
        var sys = System(sim);
        int ticksPerHour = w.Calendar.TicksPerDay / 24; // gut 20
        sys.AirHalfLife = 1f;
        sys.Update(w, ticksPerHour);
        Assert.InRange(Total(w, ch), 0.47f, 0.53f); // halb weg, der Rest nur verteilt
        Assert.True(w.Scent.At(Field(Middle + 1, Middle), ch) > 0f, "breitet sich zu den Nachbarn aus");
    }

    [Fact]
    public void Regen_WaeschtGeruchAus()
    {
        float After(float rain)
        {
            var (sim, fox) = Plain("fuchs", 0f);
            sim.World.Creatures.All.Clear();
            var w = sim.World;
            int ch = w.Scent.ChannelOf(fox.Species);
            w.Scent.EmitAir(Field(Middle, Middle), ch, 1f);
            w.Ecology.Weather.Precipitation = rain;
            System(sim).Update(w, 20);
            return Total(w, ch);
        }
        float dry = After(0f), wet = After(1f);
        Assert.True(wet < 0.5f * dry, $"trocken {dry}, Regen {wet}");
    }

    [Fact]
    public void Wasser_LoeschtDieBodenspur_LuftgeruchZiehtDarueber()
    {
        var (sim, fox) = Plain("fuchs", 0f, windMs: 4f, windDir: 0f);
        Asleep(fox);
        var w = sim.World;
        int creek = Field(Middle + 3, Middle);
        w.Ecology.WaterDepth[creek] = 0.5f; // überflutet
        int ch = w.Scent.ChannelOf(fox.Species);
        w.Scent.EmitGround(creek, ch, 1f);
        w.Scent.EmitGround(Field(Middle - 3, Middle), ch, 1f);
        Warm(sim);
        Assert.Equal(0f, w.Scent.Ground[creek * w.Scent.Channels + ch]);
        Assert.True(w.Scent.Ground[Field(Middle - 3, Middle) * w.Scent.Channels + ch] > 0f);
        Assert.True(w.Scent.At(Field(Middle + 5, Middle), ch) > 0.01f, "Fahne zieht über den Bach");
    }

    [Fact]
    public void Hase_RiechtFuchsImLuv_NichtImLee()
    {
        bool Smells(float windDir)
        {
            var (sim, hare) = Plain("feldhase", 0f, windMs: 4f, windDir: windDir);
            hare.Senses = hare.Senses with { Sight = 0.5f, Hearing = 0f }; // sieht und hört ihn nicht, nur Nase
            var fox = Add(sim, "fuchs", Field(Middle - 2, Middle));
            Asleep(fox);
            Warm(sim);
            var p = sim.Creatures!.Perceive(sim.World, hare, 0.5f);
            Assert.Null(p.Threat);
            return p.ThreatScentField >= 0;
        }
        Assert.True(Smells(0f), "Wind vom Fuchs zum Hasen (Fuchs im Luv)");
        Assert.False(Smells(MathF.PI), "Wind vom Hasen zum Fuchs (Fuchs im Lee)");
    }

    [Fact]
    public void Gerochene_Gefahr_ZeigtGegenDenWindUndLoestFluchtAus()
    {
        var (sim, hare) = Plain("feldhase", 0f, windMs: 4f, windDir: 0f);
        hare.Senses = hare.Senses with { Sight = 0.5f, Hearing = 0f };
        var fox = Add(sim, "fuchs", Field(Middle - 2, Middle));
        Asleep(fox);
        Warm(sim);
        hare.DecisionCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        var t = sim.World.Terrain;
        Assert.True(t.CoordOf(hare.TargetField).Q < t.CoordOf(Field(Middle, Middle)).Q, "vermutet den Fuchs im Westen (Luv)");
    }

    /// <summary>
    /// Ein hungriger Fuchs im dichten Wald sieht den schlafenden Hasen nicht. Mit Nase findet er ihn gegen den Wind,
    /// ohne Nase (Riechweite 0) nur durch Zufall.
    /// </summary>
    [Fact]
    public void Fuchs_FindetHaseImWald_UeberGeruchGegenDenWind_SchnellerAlsOhneNase()
    {
        int Find(bool nose)
        {
            // Hase im Osten, Wind weht nach Westen zum Fuchs
            var (sim, fox) = Plain("fuchs", 0.8f, windMs: 2f, windDir: MathF.PI, plant: "laubbaum", plantDensity: 1f);
            if (!nose) fox.Senses = fox.Senses with { Smell = 0f };
            sim.World.FixedTimeOfDay = 0f; // Nacht: der Fuchs ist wach und jagt
            fox.Foraging = true;
            var hare = Add(sim, "feldhase", Field(Middle + 6, Middle));
            Asleep(hare);
            Asleep(fox);
            Warm(sim);
            fox.Action = ActionKind.Idle; fox.DecisionCooldown = 0; fox.Tiredness = 0f;
            var t = sim.World.Terrain;
            for (int tick = 0; tick < 1500; tick++)
            {
                sim.Step();
                if (!hare.Alive || t.CoordOf(fox.Field).DistanceTo(t.CoordOf(hare.Field)) <= 1) return tick;
                hare.Tiredness = 1f; // schläft weiter
                fox.Thirst = 0f; fox.Tiredness = 0f;
            }
            return int.MaxValue;
        }
        int with = Find(true), without = Find(false);
        output.WriteLine($"Fuchs am Hasen nach {with} Ticks mit Nase, {(without == int.MaxValue ? "nie (1500)" : without.ToString())} ohne");
        Assert.True(with < 400, $"mit Nase: {with} Ticks");
        Assert.True(with < without, $"mit Nase {with}, ohne {without}");
    }

    [Fact]
    public void Kadaver_WirdUeberGeruchGefunden()
    {
        var (sim, fox) = Plain("fuchs", 0.8f, windMs: 2f, windDir: MathF.PI);
        fox.Senses = fox.Senses with { Sight = 0.5f }; // findet ihn nur mit der Nase
        sim.World.FixedTimeOfDay = 0f;
        fox.Foraging = true;
        int field = Field(Middle + 5, Middle);
        sim.World.Creatures.Carcasses.Add(field, 1f);
        Asleep(fox);
        Warm(sim, 20);
        fox.Action = ActionKind.Idle; fox.DecisionCooldown = 0;
        float before = sim.World.Creatures.Carcasses.Food[field];
        for (int tick = 0; tick < 400 && sim.World.Creatures.Carcasses.Food[field] >= before * 0.9f; tick++)
        {
            sim.Step();
            fox.Thirst = 0f; fox.Tiredness = 0f;
        }
        Assert.True(sim.World.Creatures.Carcasses.Food[field] < before * 0.9f, $"Fuchs auf Feld {fox.Field}, tut {fox.Action}");
    }

    // Grundregel 1 (ADR 0020): Geruch zählt nur an der eigenen Nase (eigenes Feld und Nachbarn) und über der eigenen Schwelle
    [Fact]
    public void Riechen_NurAnDerEigenenNase_UndUeberDerSchwelle()
    {
        var (sim, hare) = Plain("feldhase", 0f);
        var w = sim.World;
        int fox = w.Scent.ChannelOf("fuchs");
        float threshold = sim.Creatures!.SmellThreshold(hare);
        w.Scent.EmitAir(Field(Middle + 2, Middle), fox, 100f); // stark, aber zwei Felder weg
        w.Scent.EmitAir(Field(Middle, Middle), fox, threshold * 0.5f); // an der Nase, aber unter der Schwelle
        var p = sim.Creatures.Perceive(w, hare, 0.5f);
        Assert.Equal(-1, p.ThreatScentField);

        w.Scent.EmitAir(Field(Middle + 1, Middle), fox, threshold * 2f); // Nachbarfeld, über der Schwelle
        p = sim.Creatures.Perceive(w, hare, 0.5f);
        Assert.True(p.ThreatScentField >= 0);
    }

    [Fact]
    public void Geruch_IstBitgleichWiederholbar()
    {
        float[] Run()
        {
            var sim = SimulationSetup.CreateStandard(64, 48, 7, migration: false);
            for (int i = 0; i < 400; i++) sim.Step();
            return (float[])sim.World.Scent.Air.Clone();
        }
        var a = Run();
        Assert.Contains(a, v => v > 0f);
        Assert.Equal(a, Run());
    }
}
