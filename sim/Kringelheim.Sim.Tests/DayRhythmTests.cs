using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Tagesrhythmus (ADR 0022): Schlafdruck aus Müdigkeit und Tageszeit.</summary>
public class DayRhythmTests
{
    private static float Sleep(Simulation sim, Creature c, float wake) =>
        sim.Creatures!.Evaluator.Score(c, ActionKind.Sleep, new Perception { Wakefulness = wake });

    [Fact]
    public void Ruhezeit_SchonWenigMuedigkeit_SchlaefertEin_AktivzeitNicht()
    {
        var (sim, _, mouse) = HuntStyleTests.Pair("eule", "feldmaus");
        mouse.Action = ActionKind.Wander;
        mouse.Tiredness = 0.2f;
        Assert.True(Sleep(sim, mouse, 0f) > 0f);   // Mittag: Ruhezeit der Maus
        Assert.Equal(0f, Sleep(sim, mouse, 1f));   // Mitternacht: aktiv, erst ab 0,5
        mouse.Tiredness = 0.55f;
        Assert.True(Sleep(sim, mouse, 1f) > 0f);
    }

    [Fact]
    public void Ausgeschlafen_DoestBisZurAktivzeit()
    {
        var (sim, _, mouse) = HuntStyleTests.Pair("eule", "feldmaus");
        mouse.Action = ActionKind.Sleep;
        mouse.Tiredness = 0f; mouse.Hunger = 0.3f; mouse.Thirst = 0.2f;
        var ev = (UtilityEvaluator)sim.Creatures!.Evaluator;
        Assert.Equal(ev.DozeWeight, Sleep(sim, mouse, 0.2f), 3); // Ruhezeit: döst weiter
        Assert.Equal(0f, Sleep(sim, mouse, 0.8f));               // Aktivzeit: wacht auf
        mouse.Hunger = 0.9f;
        Assert.Equal(0f, Sleep(sim, mouse, 0.2f));               // großer Hunger weckt
        mouse.Hunger = 0.3f; mouse.Thirst = 0.85f;
        Assert.Equal(0f, Sleep(sim, mouse, 0.2f));               // kritischer Durst weckt
    }

    [Fact]
    public void Nachtaktiv_SchlaeftTagsueber_WachtNachts()
    {
        var (sim, owl, mouse) = HuntStyleTests.Pair("eule", "feldmaus");
        var w = sim.World;
        w.Creatures.All.Remove(owl); w.Creatures.RebuildIndex();
        long day = w.Calendar.TicksPerDay;
        int noonSleep = 0, nightSleep = 0, noonN = 0, nightN = 0;
        for (long i = 0; i < 3 * day; i++)
        {
            mouse.Hunger = 0.1f; mouse.Thirst = 0.1f;
            sim.Creatures!.Tick(w); w.Tick++;
            float tod = w.TimeOfDay;
            if (i < day) continue; // einschwingen
            if (tod is > 0.4f and < 0.6f) { noonN++; if (mouse.Action == ActionKind.Sleep) noonSleep++; }
            if (tod is < 0.1f or > 0.9f) { nightN++; if (mouse.Action == ActionKind.Sleep) nightSleep++; }
        }
        Assert.True(noonSleep > 0.8 * noonN, $"Mittag schläft {noonSleep}/{noonN}");
        Assert.True(nightSleep < 0.4 * nightN, $"Nacht schläft {nightSleep}/{nightN}");
    }
}
