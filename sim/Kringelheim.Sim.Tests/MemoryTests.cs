using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Funktionstests Phase 3 (Gedächtnis, ADR 0019) im Teststand: Ortsgedächtnis für Futter und Jagd, Abwerten, Altern,
/// Kurzzeitgedächtnis, Erbe, Kapazität, Gleichheit je Seed. Die Trinkstellen prüfen weiter die ThirstTests.
/// </summary>
public class MemoryTests
{
    private const int Middle = Teststand.Size / 2;
    private static int Field(int col, int row) => row * Teststand.Size + col;

    /// <summary>Ebene ohne Futter und ohne Gehölz, Wasser überall (Durst spielt keine Rolle), ein Tier in der Mitte, mittags.</summary>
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

    private static void Ticks(Simulation sim, int n) { for (int i = 0; i < n; i++) sim.Step(); }

    private static int Dist(Simulation sim, int a, int b) => sim.World.Terrain.CoordOf(a).DistanceTo(sim.World.Terrain.CoordOf(b));

    [Fact]
    public void Tier_MerktSichFutter_UndKehrtHungrigDorthinZurueck()
    {
        var (sim, deer) = Plain("reh", 0.1f);
        int meadow = Field(Middle + 3, Middle);
        sim.World.Ecology.Plant("wiesengras")!.Density[meadow] = 0.8f;
        deer.DecisionCooldown = 0;
        sim.Step();
        Assert.Contains(deer.Memory, p => p.Kind == PlaceKind.Food && p.Field == meadow);

        // weit weg, außer Sicht, hungrig: Es geht zur gemerkten Wiese statt ziellos zu suchen
        deer.Field = deer.PreviousField = Field(Middle - 14, Middle);
        deer.Hunger = 0.9f; deer.Foraging = true; deer.DecisionCooldown = 0;
        int start = Dist(sim, deer.Field, meadow);
        Ticks(sim, 60);
        Assert.Equal(ActionKind.Eat, deer.Action);
        Assert.True(Dist(sim, deer.Field, meadow) <= start - 5, $"nur von {start} auf {Dist(sim, deer.Field, meadow)} Felder heran");
    }

    [Fact]
    public void LeerVorgefundenerOrt_SinktImErtrag_StattVergessen()
    {
        var (sim, deer) = Plain("reh", 0.9f);
        deer.Foraging = true;
        deer.Places.Add(new Place(PlaceKind.Food, deer.Field, -1000, 0.8f, 0.8f)); // hier gab es einmal Futter
        deer.DecisionCooldown = 0;
        sim.Step();
        var place = Assert.Single(deer.Memory, p => p.Kind == PlaceKind.Food);
        Assert.True(place.Yield < 0.5f, $"Ertrag {place.Yield:0.00}");
        Assert.True(place.Yield > 0f);
        // mit der Zeit wird er wieder so gut wie früher (Nachwachsen)
        var cs = sim.Creatures!;
        Assert.True(cs.PlaceValue(sim.World, place with { Seen = place.Seen - 20 * sim.World.Calendar.TicksPerDay }) > 0.75f);
    }

    [Fact]
    public void AlterJagdort_VerliertGegenFrischen()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        long day = sim.World.Calendar.TicksPerDay;
        sim.World.Tick = 20 * day;
        int old = Field(Middle + 8, Middle), fresh = Field(Middle - 10, Middle);
        fox.Places.Add(new Place(PlaceKind.Hunt, old, sim.World.Tick - 6 * day, 1f, 1f));
        fox.Places.Add(new Place(PlaceKind.Hunt, fresh, sim.World.Tick, 0.6f, 0.6f));
        Assert.Equal(fresh, sim.Creatures!.BestPlace(sim.World, fox, PlaceKind.Hunt));
        // gleich alt gewinnt der ergiebigere
        fox.Places[1] = fox.Places[1] with { Seen = sim.World.Tick - 6 * day };
        Assert.Equal(old, sim.Creatures.BestPlace(sim.World, fox, PlaceKind.Hunt));
    }

    [Fact]
    public void Jaeger_VerfolgtBeuteAusDemBlick_AnIhreLetzteStelle()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        sim.World.FixedTimeOfDay = 0f; // Nacht: der Fuchs sieht voll
        fox.Foraging = true; fox.Thirst = 0f; fox.Tiredness = 0f;
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == "feldhase");
        var hare = sim.Creatures!.Spawn(sim.World, kind, Field(Middle + 4, Middle), kind.Maturity + 1f);
        hare.PreviousField = Field(Middle + 3, Middle); // lief nach Osten
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000; // rührt sich nicht von selbst
        sim.World.Creatures.All.Add(hare);
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Hunt, fox.Action);
        Assert.Same(hare, fox.TargetCreature);

        hare.Field = hare.PreviousField = Field(Middle - 20, Middle); // weg, außer Sicht und still
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Hunt, fox.Action);
        Assert.Null(fox.TargetCreature);
        Assert.Equal(Field(Middle + 5, Middle), fox.TargetField); // ein Feld weiter in seiner Richtung

        // nach mehr als einer Stunde ist es vergessen
        Ticks(sim, sim.World.Calendar.TicksPerDay / 24 + 5);
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.NotEqual(Field(Middle + 5, Middle), fox.TargetField);
    }

    [Fact]
    public void Junge_ErbenDieOrteDerMutter()
    {
        var (sim, c) = Plain("feldhase", 0f);
        var kind = c.Species;
        var mother = new Creature(sim.World.Creatures.NextId++, kind, c.Field, true, kind.Maturity + 1f) { LifeSpan = 1000f };
        mother.Places.Add(new Place(PlaceKind.Water, Field(3, 3), 0, 1f, 1f));
        mother.Places.Add(new Place(PlaceKind.Food, Field(40, 40), 0, 0.7f, 0.7f));
        mother.Places.Add(new Place(PlaceKind.Danger, Field(20, 5), 0, 1f, 1f));
        mother.PregnantDays = kind.Gestation;
        sim.World.Creatures.All.Add(mother);
        sim.Step();
        var young = sim.World.Creatures.All.Where(x => x.Age < 1f).ToList();
        Assert.NotEmpty(young);
        Assert.All(young, y =>
        {
            Assert.Contains(y.Memory, p => p.Kind == PlaceKind.Food && p.Field == Field(40, 40));
            Assert.Contains(y.Memory, p => p.Kind == PlaceKind.Danger && p.Field == Field(20, 5));
        });
    }

    [Fact]
    public void Kapazitaet_WirdEingehalten_DieAeltestenFallenHeraus()
    {
        var (sim, deer) = Plain("reh", 0f);
        deer.Capacity = deer.Capacity with { Food = 3 };
        var fields = Enumerable.Range(0, 6).Select(k => Field(4 + 7 * k, 10)).ToList(); // je in anderer Gegend
        foreach (int f in fields) CreatureSystem.Remember(sim.World, deer, PlaceKind.Food, f, 0.5f, 0.5f);
        var food = deer.Memory.Where(p => p.Kind == PlaceKind.Food).Select(p => p.Field).ToList();
        Assert.Equal(fields.Skip(3), food);
        // in derselben Gegend nur einer
        CreatureSystem.Remember(sim.World, deer, PlaceKind.Food, fields[5] + 1, 0.9f, 0.9f);
        Assert.Equal(3, deer.Memory.Count(p => p.Kind == PlaceKind.Food));
        Assert.Contains(deer.Memory, p => p.Field == fields[5] + 1);
    }

    [Fact]
    public void Gedaechtnis_IstJeSeedGleich_UndStreut()
    {
        (MemoryCapacity[] Caps, Place[] Places) Run(ulong seed)
        {
            var (sim, deer) = Plain("reh", 0.7f, seed);
            sim.World.Ecology.Plant("wiesengras")!.Density[Field(Middle + 3, Middle + 2)] = 0.8f;
            sim.World.Ecology.Plant("wiesengras")!.Density[Field(Middle - 9, Middle)] = 0.6f;
            Ticks(sim, 300);
            var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == "reh");
            var caps = Enumerable.Range(0, 60).Select(_ => sim.Creatures!.Spawn(sim.World, kind, Field(1, 1), 10f).Capacity).ToArray();
            return (caps, deer.Memory.ToArray());
        }
        var a = Run(7);
        var b = Run(7);
        Assert.Equal(a.Caps, b.Caps);
        Assert.Equal(a.Places, b.Places);
        Assert.NotEqual(a.Caps, Run(8).Caps);
        Assert.Contains(a.Caps, c => c.Food != 4); // 4 ± 10 % streut zufällig gerundet
        Assert.All(a.Caps, c => Assert.InRange(c.Food, 3, 5));
    }

    [Fact]
    public void Foermlinge_HabenMehrPlaetze()
    {
        var sim = SimulationSetup.CreateStandard(48, 48, 5, migration: false);
        SimulationSetup.Arrive(sim);
        Assert.All(sim.World.Village.Members, m =>
        {
            Assert.InRange(m.Capacity.Water, 7, 9);
            Assert.InRange(m.Capacity.Food, 7, 9);
        });
    }
}
