using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Funktionstests zum Trinken im Teststand: erkennen, hingehen, trinken, suchen, sich erinnern. Wie viele Tiere den
/// Sommer überleben, ist Balancing und wird hier nicht geprüft (docs/messungen/2026-12-15-durst-sommer.md).
/// </summary>
public class ThirstTests
{
    private const int Middle = Teststand.Size / 2;

    /// <summary>Ebene ohne Wasser und ohne Futter, ein durstiges, sattes Tier in der Mitte.</summary>
    private static (Simulation Sim, Creature Animal) Dry(string species, ulong seed = 1, float thirst = 0.6f)
    {
        var (sim, c) = Teststand.Create(new("Durst", species, Season.Summer, Density: 0f, Hunger: 0f), seed);
        Array.Clear(sim.World.Ecology.WaterDepth);
        c.Thirst = thirst;
        Array.Fill(sim.World.Terrain.Heights, 0.5f); // eben auch für die Suche talwärts
        return (sim, c);
    }

    private static int Field(int col, int row) => row * Teststand.Size + col;

    /// <summary>Läuft, bis die Bedingung gilt; gibt die Tage zurück, null = kam in der Zeit nicht vor.</summary>
    private static double? Until(Simulation sim, double days, Func<bool> done)
    {
        int perDay = sim.World.Calendar.TicksPerDay;
        for (int i = 1; i <= days * perDay; i++) { sim.Step(); if (done()) return (double)i / perDay; }
        return null;
    }

    /// <summary>Wahr in jedem Tick, in dem der Durst sinkt. Ohne Futter in der Welt geht das nur durch Trinken.</summary>
    private static Func<bool> Drinks(Creature c)
    {
        float before = c.Thirst;
        return () => { bool less = c.Thirst < before; before = c.Thirst; return less; };
    }

    public static TheoryData<string> Animals()
    {
        var data = new TheoryData<string>();
        foreach (var a in CreatureCatalog.DefaultAnimals()) data.Add(a.Id);
        return data;
    }

    [Theory, MemberData(nameof(Animals))]
    public void WasserInSicht_WirdErkanntUndGetrunken(string species)
    {
        var (sim, c) = Dry(species);
        sim.World.FixedTimeOfDay = 0.5f; // mittags: Tagtiere sehen nachts nur ein Drittel so weit (Phase 2), das Wasser läge nicht in Sicht
        sim.World.Ecology.WaterDepth[Field(Middle + 3, Middle)] = 0.1f;
        Assert.NotNull(Until(sim, 1.5, Drinks(c)));
    }

    [Fact]
    public void AmUfer_TrinktVomNachbarfeldAus()
    {
        var (sim, c) = Dry("reh");
        int pond = Field(Middle + 1, Middle);
        sim.World.Ecology.WaterDepth[pond] = 2f; // zu tief zum Waten
        bool entered = false;
        Assert.NotNull(Until(sim, 1.5, () => { entered |= c.Field == pond; return c.Thirst < 0.3f; }));
        Assert.False(entered);
    }

    [Theory]
    [InlineData("ente")]
    [InlineData("fischotter")]
    public void Schwimmer_TrinkenAufTiefemWasser(string species)
    {
        var (sim, c) = Dry(species);
        Array.Fill(sim.World.Ecology.WaterDepth, 2f);
        Assert.NotNull(Until(sim, 1, Drinks(c)));
    }

    [Theory, MemberData(nameof(Animals))]
    public void GrosserDurst_GehtVorFressenUndSchlafen(string species)
    {
        // Alles zugleich am Anschlag, Wasser am Feld: Trinken geht schnell, und Durst tötet schneller als Hunger
        var (sim, c) = Dry(species, thirst: 1f);
        c.Hunger = 1f; c.Tiredness = 1f; c.Reserve = 0f;
        sim.World.Ecology.WaterDepth[c.Field] = 0.1f;
        foreach (var p in sim.World.Ecology.Plants) Array.Fill(p.Density, 0.8f); // Futter steht daneben
        Assert.NotNull(Until(sim, 0.3, () => c.Thirst < 0.8f));
    }

    [Fact]
    public void Gefahr_GehtVorDurst()
    {
        var evaluator = new UtilityEvaluator();
        var (sim, c) = Dry("feldhase", thirst: 1f);
        var fox = CreatureCatalog.DefaultAnimals().First(a => a.Id == "fuchs");
        var p = sim.Creatures!.Perceive(sim.World, c, 0.5f);
        p.WaterField = c.Field; p.WaterDistance = 0;
        p.Threat = sim.Creatures.Spawn(sim.World, fox, c.Field, 10f); p.ThreatDistance = 0;
        p.ThreatApproaching = true; // direkt vor der Nase: kommt näher (ADR 0024, Punkt 3)
        Assert.True(evaluator.Score(c, ActionKind.Flee, p) > evaluator.Score(c, ActionKind.Drink, p));
    }

    [Theory]
    [InlineData("feldhase")]
    [InlineData("reh")]
    [InlineData("ente")]
    [InlineData("marder")]
    [InlineData("fuchs")]
    public void OhneWasserInSicht_FindetEsEinenBachInDerNaehe(string species)
    {
        // Je ein Bach quer durch die Welt, 12 Felder östlich und westlich: außer Sicht, aber bei 60 Schritten am Tag gut erreichbar
        int found = 0;
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var (sim, c) = Dry(species, seed);
            for (int row = 0; row < Teststand.Size; row++) sim.World.Ecology.WaterDepth[Field(Middle + 12, row)] = sim.World.Ecology.WaterDepth[Field(Middle - 12, row)] = 0.1f;
            if (Until(sim, 3, Drinks(c)) != null) found++;
        }
        Assert.True(found >= 8, $"{found} von 10 Durchgängen fanden den Bach");
    }

    [Fact]
    public void OhneBekanntesWasser_GehtDieSucheTalwaerts()
    {
        var (sim, c) = Dry("reh");
        var t = sim.World.Terrain;
        for (int i = 0; i < t.FieldCount; i++) t.Heights[i] = 0.5f - 0.002f * (i % Teststand.Size); // nach Osten abfallend
        Until(sim, 0.3, () => t.CoordOf(c.Field).DistanceTo(t.CoordOf(Field(Middle, Middle))) >= 4);
        Assert.True(c.Field % Teststand.Size > Middle);
    }

    [Fact]
    public void TrockeneStelle_WirdAusDerFerneErkannt_UndEsGehtZurNaechsten()
    {
        var (sim, c) = Dry("reh");
        int dry = Field(Middle + 9, Middle), wet = Field(Middle - 14, Middle);
        var water = sim.World.Ecology.WaterDepth;
        water[wet] = 0.1f;
        c.Places.Add(new Place(PlaceKind.Water, wet, 0, 1f, 1f)); c.Places.Add(new Place(PlaceKind.Water, dry, 0, 1f, 1f));
        bool walkedToDry = false, reachedDry = false;
        var drinks = Drinks(c);
        Assert.NotNull(Until(sim, 3, () => { walkedToDry |= c.TargetField == dry; reachedDry |= c.Field == dry; return drinks(); }));
        Assert.True(walkedToDry, "erst zur näheren Stelle");
        Assert.False(reachedDry, "umkehren, sobald zu sehen ist, dass sie trocken ist");
        int known = Assert.Single(c.WaterPlaces); // das Ufer der nassen Stelle
        Assert.True(sim.World.Terrain.CoordOf(known).DistanceTo(sim.World.Terrain.CoordOf(wet)) <= 1);
    }

    [Fact]
    public void Gedaechtnis_JeGegendEineStelle_UndHoechstensVier()
    {
        var (sim, c) = Dry("reh", thirst: 0f);
        var water = sim.World.Ecology.WaterDepth;
        for (int col = 2; col < Teststand.Size; col += 8) water[Field(col, 10)] = water[Field(col + 1, 10)] = 0.1f;
        for (int col = 2; col < Teststand.Size; col += 8)
        {
            c.Field = Field(col, 10);
            c.DecisionCooldown = 0;
            sim.Step();
        }
        Assert.Equal(c.Capacity.Water, c.WaterPlaces.Count);
        Assert.Equal(c.WaterPlaces.Count, c.WaterPlaces.Distinct().Count());
    }

    [Fact]
    public void Junge_KennenDieTrinkstellenDerMutter()
    {
        var (sim, c) = Dry("feldhase", thirst: 0f);
        var kind = c.Species;
        var mother = new Creature(sim.World.Creatures.NextId++, kind, c.Field, true, kind.Maturity + 1f) { LifeSpan = 1000f };
        mother.Places.Add(new Place(PlaceKind.Water, Field(3, 3), 0, 1f, 1f));
        mother.KnownWater = Field(3, 3);
        mother.PregnantDays = kind.Gestation;
        sim.World.Creatures.All.Add(mother);
        sim.Step();
        var young = sim.World.Creatures.All.Where(x => x.Age < 1f).ToList();
        Assert.NotEmpty(young);
        Assert.All(young, y => Assert.Equal(new[] { Field(3, 3) }, y.WaterPlaces));
    }

    [Fact]
    public void FrischesGras_StilltAuchDurst()
    {
        var (sim, c) = Teststand.Create(new("Gras", "reh", Season.Summer, Hunger: 0.9f), 1);
        Array.Clear(sim.World.Ecology.WaterDepth);
        c.Thirst = 0.3f;
        Assert.NotNull(Until(sim, 1, () => c.Action == ActionKind.Eat && c.Thirst < 0.25f));
    }
}

public class StartAmWasserTests
{
    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    public void Starttiere_LebenNaheOffenemWasser_UndKennenDasUfer(ulong seed)
    {
        var sim = SimulationSetup.CreateStandard(96, 64, seed, migration: false);
        var w = sim.World;
        var creatures = sim.Creatures!;
        var (steps, _) = creatures.ShoreMap(w, 100);
        var animals = w.Creatures.All;
        Assert.NotEmpty(animals);
        foreach (var c in animals)
        {
            Assert.True(c.Species.LivesAt(w.Terrain.Elevation(c.Field)), $"{c.Species.Name} außerhalb seines Höhenbands");
            if (steps[c.Field] < 0 || steps[c.Field] > creatures.StartWaterSteps) continue; // Art ohne Ufer im Lebensraum
            int known = Assert.Single(c.WaterPlaces);
            Assert.True(creatures.CanDrinkAt(w, known));
        }
        var near = animals.Where(c => steps[c.Field] >= 0 && steps[c.Field] <= creatures.StartWaterSteps).ToList();
        Assert.True(near.Count >= animals.Count * 0.9, $"{near.Count} von {animals.Count} nahe am Wasser");
        Assert.True(near.Average(c => steps[c.Field]) <= creatures.StartWaterSteps / 2.0 + 1);
        // nicht alle an einem Teich: die Starttiere verteilen sich über viele Ufer
        Assert.True(animals.Select(c => c.KnownWater).Where(k => k >= 0).Distinct().Count() >= 30);
    }
}
