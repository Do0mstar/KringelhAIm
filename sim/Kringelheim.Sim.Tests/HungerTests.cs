using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Funktionstests Phase 1 (Hunger, Sättigung, Stoffwechsel) im Teststand. Wie viele Tiere davon leben können, ist
/// Balancing und wird hier nicht geprüft (docs/plan-jaeger.md).
/// </summary>
public class HungerTests
{
    private const int Middle = Teststand.Size / 2;
    private static int Field(int col, int row) => row * Teststand.Size + col;

    /// <summary>Ebene ohne Futter mit Wasser überall daneben (Durst spielt keine Rolle), ein Tier in der Mitte.</summary>
    private static (Simulation Sim, Creature Animal) Plain(string species, float hunger, float density = 0f, ulong seed = 1)
    {
        var (sim, c) = Teststand.Create(new("Hunger", species, Season.Summer, Density: density, Hunger: hunger), seed);
        Array.Fill(sim.World.Ecology.Moisture, 0.9f); // überall nasser Boden: trinken geht überall
        return (sim, c);
    }

    private static Creature Put(Simulation sim, string species, int field, float hunger)
    {
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == species);
        var c = sim.Creatures!.Spawn(sim.World, kind, field, kind.Maturity + 1f);
        c.Hunger = hunger; c.Thirst = 0f; c.Tiredness = 0.2f; c.Reserve = 0f;
        sim.World.Creatures.All.Add(c);
        return c;
    }

    private static void Days(Simulation sim, double days, Action? each = null)
    {
        for (int i = 0; i < days * sim.World.Calendar.TicksPerDay; i++) { sim.Step(); each?.Invoke(); }
    }

    [Fact]
    public void HungrigerJaeger_Jagt_SatterNicht()
    {
        var eval = new UtilityEvaluator();
        var fox = CreatureCatalog.DefaultAnimals().First(a => a.Id == "fuchs");
        var hare = new Creature(2, CreatureCatalog.DefaultAnimals().First(a => a.Id == "feldhase"), 0, false, 20);
        var p = new Perception { Prey = hare, PreyDistance = 2, Wakefulness = 1f, FoodField = -1, CarcassField = -1, WaterField = -1 };
        var hungry = new Creature(1, fox, 0, true, 50) { Hunger = 0.7f, Foraging = true };
        var full = new Creature(3, fox, 0, true, 50) { Hunger = 0.4f, Foraging = false };
        Assert.True(eval.Score(hungry, ActionKind.Hunt, p) > eval.Score(hungry, ActionKind.Wander, p));
        Assert.Equal(0f, eval.Score(full, ActionKind.Hunt, p));
    }

    [Fact]
    public void Hysterese_BeginntBei40_UndEndetBei80ProzentSaettigung()
    {
        var (sim, c) = Plain("reh", 0.5f, density: 0.6f);
        Days(sim, 0.05);
        Assert.False(c.Foraging); // 50 % satt: noch nicht auf Suche
        c.Hunger = 0.65f;
        bool sawStop = false;
        Days(sim, 2, () => { if (c.Foraging && c.Hunger < CreatureSystem.ForageStop - 0.05f) sawStop = true; });
        Assert.False(sawStop, "Suche endet spätestens knapp unter 20 % Hunger");
        c.Hunger = 0.65f;
        Days(sim, 0.05);
        Assert.True(c.Foraging);
    }

    [Theory]
    [InlineData("reh")]
    [InlineData("feldhase")]
    public void Pflanzenfresser_PendeltNicht(string species)
    {
        // Gleichmäßige Wiese, Hunger von satt bis zur nächsten Suche: wenige Wechsel der Handlung je Tag
        var (sim, c) = Plain(species, 0.65f, density: 0.4f);
        int changes = 0;
        var last = c.Action;
        Days(sim, 4, () => { if (c.Action != last) { changes++; last = c.Action; } });
        Assert.True(changes / 4.0 <= 12, $"{changes / 4.0:0.0} Wechsel je Tag");
    }

    [Theory]
    [InlineData("fuchs", "feldhase", 0.65f)]
    [InlineData("wolf", "reh", 0.65f)]
    [InlineData("eule", "feldmaus", 0.45f)] // eine Maus macht eine hungrige Eule nicht satt: sie jagt weiter
    public void EinFang_HaeltSatt_BisZurNaechstenSuche(string hunter, string prey, float hunger)
    {
        var (sim, c) = Plain(hunter, hunger);
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == prey);
        int carcass = c.Field;
        sim.World.Creatures.Carcasses.Add(c.Field, kind.PreyNutrition / sim.World.Calendar.LifeScale);
        double perDay = sim.World.Calendar.TicksPerDay, fedAt = -1, hungryAgain = -1;
        float lowest = 1f;
        for (int i = 1; i <= 15 * perDay && hungryAgain < 0; i++)
        {
            sim.Step();
            if (fedAt < 0 && sim.World.Creatures.Carcasses.Food[carcass] < Carcasses.Scraps) fedAt = i / perDay; // aufgefressen
            lowest = Math.Min(lowest, c.Hunger);
            if (fedAt >= 0 && c.Foraging) hungryAgain = i / perDay;
        }
        Assert.True(fedAt >= 0, "frisst den Kadaver");
        double lasts = (hungryAgain < 0 ? 15 : hungryAgain) - fedAt;
        // satt hält bis zur nächsten Suche, so lange wie der Verbrauch von 0,6 Hunger dauert (abzüglich kleiner Abweichungen)
        Assert.True(lowest < 0.4f, $"Hunger nach dem Fressen {lowest:0.00}");
        Assert.True(lasts >= 0.8 * (CreatureSystem.ForageStart - lowest) / c.Species.HungerRate, $"{lasts:0.0} Tage satt");
    }

    [Fact]
    public void Wolf_FrisstEinenKadaver_InMehrerenMahlzeiten()
    {
        var (sim, wolf) = Plain("wolf", 0.4f);
        var carcasses = sim.World.Creatures.Carcasses;
        int field = wolf.Field;
        carcasses.Add(field, 1.5f); // ein Reh
        int meals = 0;
        bool eating = false;
        float before = carcasses.Food[field];
        Days(sim, 6, () =>
        {
            float now = carcasses.Food[field];
            bool bite = before - now > 0.005f;
            if (bite && !eating) meals++;
            eating = bite;
            before = now;
        });
        Assert.True(meals >= 2, $"{meals} Mahlzeiten");
    }

    [Fact]
    public void Kadaver_Verdirbt()
    {
        var c = new Carcasses(4);
        c.Add(1, 1f);
        for (int i = 0; i < 500 * 2; i++) c.Spoil(1f / 500);
        Assert.InRange(c.Food[1], 0.55f, 0.65f); // zwei Tage, je 25 %
        for (int i = 0; i < 500 * 20; i++) c.Spoil(1f / 500);
        Assert.Equal(0f, c.Food[1]);
        Assert.Empty(c.Fields);
    }

    [Fact]
    public void Rennen_KostetMehrAlsGehen_UndErmuedet()
    {
        // Ein Hase flieht vor einem Fuchs, ein zweiter Hase daneben weiß von nichts
        var (sim, hare) = Plain("feldhase", 0.3f, seed: 3);
        var calm = Put(sim, "feldhase", Field(4, 4), 0.3f);
        // Der Fuchs verfehlt immer und gibt nie auf: Die Hatz dauert die ganze Zeit
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == "fuchs") with { HuntSkill = 0f };
        var fox = sim.Creatures!.Spawn(sim.World, kind, Field(Middle + 1, Middle), kind.Maturity + 1f);
        fox.Hunger = 0.9f; fox.Thirst = 0f; fox.Foraging = true;
        sim.World.Creatures.All.Add(fox);
        hare.Tiredness = calm.Tiredness = 0.2f;
        float hunger0 = hare.Hunger, calm0 = calm.Hunger;
        Days(sim, 0.1, () => { fox.HuntCooldown = 0f; fox.Tiredness = 0.2f; });
        Assert.True(hare.Tiredness > calm.Tiredness + 0.1f, $"Flucht {hare.Tiredness:0.00}, ruhig {calm.Tiredness:0.00}");
        Assert.True(hare.Hunger - hunger0 > calm.Hunger - calm0, "Rennen verbraucht mehr");
    }

    [Fact]
    public void Erschoepft_KannNichtMehrRennen()
    {
        var (sim, hare) = Plain("feldhase", 0.3f);
        var fox = Put(sim, "fuchs", Field(Middle + 1, Middle), 0.9f);
        fox.Foraging = true;
        hare.Tiredness = 0.95f;
        int runs = 0;
        Days(sim, 0.05, () => { if (hare.Ran) runs++; });
        Assert.Equal(0, runs);
    }
}
