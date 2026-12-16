using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Phase 3.1: Korrekturen am Gedächtnis nach den Grundregeln (ADR 0020): Lebewesen reagieren nur auf Wahrgenommenes oder
/// Gelerntes, Erinnerungen dürfen veraltet sein, Scheitern muss nachvollziehbar sein.
/// </summary>
public class Phase31Tests
{
    private const int Middle = Teststand.Size / 2;
    private static int Field(int col, int row) => row * Teststand.Size + col;

    private static (Simulation Sim, Creature Animal) Plain(string species, float hunger, ulong seed = 1)
    {
        var (sim, c) = Teststand.Create(new("Gedächtnis", species, Season.Summer, Density: 0f, Hunger: hunger), seed);
        Array.Fill(sim.World.Ecology.Moisture, 0.9f);
        foreach (var pl in sim.World.Ecology.Plants) Array.Clear(pl.Density);
        sim.World.FixedTimeOfDay = 0.5f;
        c.Senses = Senses.Of(c.Species);
        c.Facing = 0f;
        return (sim, c);
    }

    private static Creature Add(Simulation sim, string species, int field) =>
        Add(sim, CreatureCatalog.DefaultAnimals().First(a => a.Id == species), field);

    private static Creature Add(Simulation sim, CreatureSpecies kind, int field)
    {
        var o = sim.Creatures!.Spawn(sim.World, kind, field, kind.Maturity + 1f);
        o.Senses = Senses.Of(kind);
        sim.World.Creatures.All.Add(o);
        return o;
    }

    private static void Ticks(Simulation sim, int n) { for (int i = 0; i < n; i++) sim.Step(); }

    /// <summary>Fuchs sieht einen Hasen nach Osten laufen, dann verschwindet der Hase weit weg aus der Wahrnehmung.</summary>
    private static (Simulation Sim, Creature Fox, Creature Hare) FoxLosesHare()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        sim.World.FixedTimeOfDay = 0f; // Nacht: der Fuchs sieht voll
        fox.Foraging = true; fox.Thirst = 0f; fox.Tiredness = 0f;
        var hare = Add(sim, "feldhase", Field(Middle + 4, Middle));
        hare.PreviousField = Field(Middle + 3, Middle); // lief nach Osten
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000;
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(hare, fox.TargetCreature);
        hare.Field = hare.PreviousField = Field(Middle - 20, Middle); // weg, außer Sicht und still
        return (sim, fox, hare);
    }

    // 🔴1 Regel 1: Der Tod der Beute außer Sicht ist nicht wahrgenommen; der Jäger geht trotzdem zur vermuteten Stelle.
    [Fact]
    public void BeuteStirbtAusserSicht_JaegerGehtTrotzdemZurVermutetenStelle_UndVergisstDortErst()
    {
        var (sim, fox, hare) = FoxLosesHare();
        hare.Cause = DeathCause.Age; // stirbt außer Sicht
        int predicted = Field(Middle + 5, Middle);
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Hunt, fox.Action);
        Assert.Equal(predicted, fox.TargetField);

        // dort angekommen und nichts gefunden: Die Erinnerung ist erledigt
        fox.Field = fox.PreviousField = predicted;
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.NotEqual(predicted, fox.TargetField);
    }

    // Regel 1 auch für Räuber: Stirbt der Räuber außer Sicht, meidet die Beute trotzdem seine letzte Stelle (sie weiß es nicht)
    [Fact]
    public void RaeuberStirbtAusserSicht_BeuteMeidetTrotzdemSeineLetzteStelle()
    {
        var (sim, hare) = Plain("feldhase", 0f);
        hare.Thirst = 0f; hare.Tiredness = 0f;
        var fox = Add(sim, "fuchs", Field(Middle + 3, Middle));
        fox.Action = ActionKind.Sleep; fox.DecisionCooldown = 100000;
        sim.World.Creatures.RebuildIndex();
        hare.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(fox, hare.TargetCreature);

        fox.Field = fox.PreviousField = Field(Middle - 20, Middle); // weg, außer Sicht
        fox.Cause = DeathCause.Age;                                 // und tot
        hare.Field = hare.PreviousField = Field(Middle, Middle);
        hare.DecisionCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        Assert.Equal(Field(Middle + 3, Middle), hare.TargetField);
    }

    // 🟠5 Rennen nur bei einer frischen Verfolgung, nicht wenn ein alter Jagdort zufällig auf der Vorhersage liegt
    [Fact]
    public void AlterJagdortAufDerVorhersage_JaegerGehtStattZuRennen()
    {
        var (sim, fox, _) = FoxLosesHare();
        int predicted = Field(Middle + 5, Middle);
        Ticks(sim, sim.World.Calendar.TicksPerDay / 24 + 5); // Kurzzeitgedächtnis abgelaufen
        fox.Field = fox.PreviousField = Field(Middle, Middle);
        fox.Places.RemoveAll(p => p.Kind == PlaceKind.Hunt);
        fox.Places.Add(new Place(PlaceKind.Hunt, predicted, sim.World.Tick, 3f, 3f)); // ergiebiger Jagdort genau dort
        fox.Hunger = 0.8f; fox.Foraging = true; fox.Tiredness = 0f; fox.Thirst = 0f;
        fox.DecisionCooldown = 0; fox.StepCooldown = 0; fox.HuntCooldown = 0f;
        sim.Step();
        Assert.Equal(ActionKind.Hunt, fox.Action);
        Assert.Equal(predicted, fox.TargetField);
        Assert.NotEqual(Field(Middle, Middle), fox.Field); // ist losgegangen
        Assert.False(fox.Ran, "rennt zu einem alten Jagdort");
    }

    // 🔴2 Ein leerer Ort wird einmal je Besuch abgewertet, nicht bei jeder Prüfung, solange das Tier dort steht
    [Fact]
    public void LeererFutterplatz_WirdJeBesuchNurEinmalAbgewertet()
    {
        var (sim, deer) = Plain("reh", 0.9f);
        int place = deer.Field;
        deer.Foraging = true;
        deer.Places.Add(new Place(PlaceKind.Food, place, -1000, 0.8f, 0.8f));
        for (int i = 0; i < 20; i++)
        {
            deer.Field = deer.PreviousField = place; // bleibt lange am leeren Platz
            deer.DecisionCooldown = 0;
            sim.Step();
        }
        var kept = Assert.Single(deer.Memory, p => p.Kind == PlaceKind.Food);
        Assert.InRange(kept.Yield, 0.35f, 0.45f); // einmal halbiert

        // weggegangen und wiedergekommen: neuer Besuch, wieder nichts da, wieder halbiert
        deer.Field = deer.PreviousField = Field(Middle - 10, Middle);
        deer.DecisionCooldown = 0;
        sim.Step();
        deer.Field = deer.PreviousField = place;
        deer.DecisionCooldown = 0;
        sim.Step();
        var again = Assert.Single(deer.Memory, p => p.Kind == PlaceKind.Food);
        Assert.InRange(again.Yield, 0.15f, 0.25f);
    }

    // 🔴3 Ein Kadaver auf einem Feld, das noch in der Liste steht, wird nicht doppelt eingetragen
    [Fact]
    public void Kadaver_GanzAufgefressen_NeuerAufsSelbeFeld_VerdirbtEinmal()
    {
        var carcasses = new Carcasses(10);
        carcasses.Add(3, 1f);
        Assert.Equal(1f, carcasses.Take(3, 5f)); // ganz aufgefressen, Feld steht noch in der Liste
        carcasses.Add(3, 1f);
        Assert.Single(carcasses.Fields);
        carcasses.Spoil(1f);
        Assert.Equal(1f - carcasses.SpoilPerDay, carcasses.Food[3], 5);
        Assert.Single(carcasses.Fields);
    }

    // 🟠4 Gefahrenort nur, wenn der Artgenosse das Fressen wahrnimmt (Licht, Kegel, Deckung, Gehör)
    [Fact]
    public void Gefahrenort_NurBeiEchterWahrnehmungDesRisses()
    {
        var (sim, duck) = Plain("ente", 0f);
        var victim = Add(sim, duck.Species, Field(Middle + 5, Middle)); // 5 Felder: in Tagsicht, außerhalb des Gehörs (4)
        sim.World.Creatures.RebuildIndex();
        sim.World.FixedTimeOfDay = 0f; // Mitternacht: Tagtiere sehen nur ein Drittel so weit
        sim.Creatures!.RememberKill(sim.World, victim);
        Assert.DoesNotContain(duck.Memory, p => p.Kind == PlaceKind.Danger);

        sim.World.FixedTimeOfDay = 0.5f; // mittags, Blick nach Osten: gesehen
        duck.Facing = 0f;
        sim.Creatures.RememberKill(sim.World, victim);
        Assert.Contains(duck.Memory, p => p.Kind == PlaceKind.Danger && p.Field == victim.Field);
    }

    // 🟠4 Eine gemerkte Trinkstelle wird nur vergessen, wenn das Tier sie trocken sieht
    [Fact]
    public void TrockeneTrinkstelle_NurVergessen_WennSieGesehenWird()
    {
        var (sim, duck) = Plain("ente", 0f);
        Array.Fill(sim.World.Ecology.Moisture, 0f);
        Array.Fill(sim.World.Ecology.WaterDepth, 0f);
        int dry = Field(Middle + 3, Middle);
        Assert.False(sim.Creatures!.CanDrinkAt(sim.World, dry));
        duck.Places.Add(new Place(PlaceKind.Water, dry, 0, 1f, 1f));
        sim.World.FixedTimeOfDay = 0f; // nachts sieht die Ente nur gut 1,5 Felder weit
        duck.DecisionCooldown = 0;
        sim.Step();
        Assert.Contains(duck.Memory, p => p.Kind == PlaceKind.Water && p.Field == dry); // nicht gesehen: bleibt gemerkt

        sim.World.FixedTimeOfDay = 0.5f;
        duck.Field = duck.PreviousField = Field(Middle, Middle);
        duck.Facing = 0f;
        duck.DecisionCooldown = 0;
        sim.Step();
        Assert.DoesNotContain(duck.Memory, p => p.Kind == PlaceKind.Water && p.Field == dry); // gesehen und trocken: vergessen
    }
}
