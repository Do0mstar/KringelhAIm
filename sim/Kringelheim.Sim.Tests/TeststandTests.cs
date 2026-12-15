using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Funktionstests im Teststand: Wirkt die Mechanik wie vorgesehen? Wie viele Tiere auf Dauer überleben, ist Sache des
/// gemeinsamen Balancings (docs/plan-jaeger.md) und wird hier nicht geprüft.
/// </summary>
public class TeststandTests
{
    private static TeststandScenario Scenario(string start, Season season = Season.Summer) =>
        Teststand.Standard().First(s => s.Name.StartsWith(start) && s.Season == season);

    [Fact]
    public void Teststand_LaeuftDeterministisch()
    {
        var s = Scenario("Fuchs, 20") with { Days = 3 };
        Assert.Equal(Teststand.Run(s, 5).Checksum, Teststand.Run(s, 5).Checksum);
        Assert.NotEqual(Teststand.Run(s, 5).Checksum, Teststand.Run(s, 6).Checksum);
    }

    [Theory]
    [InlineData("Waldkauz")]
    [InlineData("Baummarder")]
    [InlineData("Fuchs, 40")]
    public void Jaeger_SiehtVerfolgtUndFaengtBeute_UndDerHungerSinkt(string start)
    {
        // Viele Beutetiere, damit es zu Fängen kommt. Nicht jeder Durchgang muss einen haben: Wie oft ein Jäger Erfolg
        // hat, ist Balancing. Geprüft wird die Kette, und dass jeder erste Fang den Hunger senkt.
        var runs = Teststand.RunMany(Scenario(start) with { PreyCount = 200 }, 8);
        Assert.All(runs, r =>
        {
            Assert.True(r.FirstSighting <= r.FirstPursuit);
            Assert.True(r.Tally.Strikes >= r.Tally.Catches);
            Assert.Equal(200 - r.Tally.Catches, r.PreyLeft);
        });
        var successful = runs.Where(r => r.FirstCatch != null).ToList();
        Assert.NotEmpty(successful);
        Assert.All(successful, r =>
        {
            Assert.True(r.FirstPursuit <= r.FirstCatch);
            Assert.True(r.HungerFellOnCatch);
            Assert.True(r.Tally.PreyGained > 0);
        });
    }

    [Fact]
    public void Jaeger_OhneBeute_SuchtUndVerhungert()
    {
        var r = Teststand.Run(Scenario("Waldkauz") with { PreyCount = 0 }, 1);
        Assert.False(r.Survived);
        Assert.Equal(0, r.Tally.Sightings);
        Assert.Equal(0, r.Tally.Pursuits);
        Assert.Equal(1, r.Tally.Deaths[(int)DeathCause.Hunger]);
        Assert.True(r.Tally.ActionTicks[(int)ActionKind.Hunt] > 0);
    }

    [Fact]
    public void FesteBedingungen_BleibenUeberDenLaufGleich()
    {
        var (sim, _) = Teststand.Create(Scenario("Fuchs, 40", Season.Winter) with { TimeOfDay = 0.5f }, 3);
        var w = sim.World;
        float temperature = w.Ecology.Weather.Temperature;
        for (int i = 0; i < 20 * w.Calendar.TicksPerDay; i++) sim.Step(); // länger als eine Jahreszeit
        Assert.Equal(Season.Winter, w.Date.Season);
        Assert.Equal(0.5f, w.TimeOfDay);
        Assert.Equal(0f, w.Ecology.Weather.Precipitation);
        Assert.Equal(temperature, w.Ecology.Weather.Temperature);
        Assert.Empty(w.Creatures.BirthCounts);
    }

    [Fact]
    public void Fortpflanzung_LaesstSichAbschalten()
    {
        int Pregnant(bool breeding)
        {
            var (sim, _) = Teststand.Create(Scenario("Fuchs, 40") with { PreyCount = 150 }, 3);
            sim.Creatures!.BreedingEnabled = breeding;
            for (int i = 0; i < 3 * 500; i++) sim.Step();
            return sim.World.Creatures.All.Count(c => c.IsPregnant);
        }
        Assert.True(Pregnant(true) > 0);
        Assert.Equal(0, Pregnant(false));
    }

    [Fact]
    public void JaegerZaehler_VeraendernDieSimulationNicht()
    {
        ulong Run(bool count)
        {
            var sim = SimulationSetup.CreateStandard(96, 64, 7);
            if (count) sim.Creatures!.Hunters = new HunterStats();
            for (int i = 0; i < 2000; i++) sim.Step();
            if (count) Assert.NotEmpty(sim.Creatures!.Hunters!.Tallies);
            return sim.World.Checksum();
        }
        Assert.Equal(Run(false), Run(true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bestandsbilanz_GehtInJederJahreszeitAuf(bool migration)
    {
        var r = LongRun.Run(new LongRunOptions(64, 48, 4, Years: 1, Migration: migration));
        Assert.Equal(4 * r.Species.Count, r.Seasons.Count);
        Assert.All(r.Seasons, s => Assert.Equal(0, s.Gap));
        foreach (var sp in r.Species)
        {
            var seasons = r.Seasons.Where(s => s.Id == sp.Id).ToList();
            Assert.Equal(sp.Start, seasons[0].Start);
            Assert.Equal(sp.End, seasons[^1].End);
            Assert.Equal(sp.Births, seasons.Sum(s => s.Births));
        }
    }
}
