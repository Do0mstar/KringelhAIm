using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Plan Beziehungen, Schritt 3: Förmlinge reden miteinander, und jedes Gespräch hat einen Grund und ein Ende.</summary>
public class GespraechTests
{
    /// <summary>Lässt die Runde laufen, bis die Bedingung gilt; höchstens einen Tag.</summary>
    private static bool Until(Simulation sim, Func<World, bool> done)
    {
        for (int i = 0; i < sim.World.Calendar.TicksPerDay; i++)
        {
            sim.Step();
            if (done(sim.World)) return true;
        }
        return false;
    }

    private static List<Foermling> Talking(World w) => w.Village.Members.Where(m => m.Talk != null).ToList();

    [Fact]
    public void AmFeuer_RedenZweiVonSelbst_UndSchauenSichAn()
    {
        var (sim, _) = Runde.Create(1);
        Assert.True(Until(sim, w => Talking(w).Any(m => m.Seat >= 0)));
        var a = Talking(sim.World).First(m => m.Seat >= 0);
        var b = sim.World.Village.Members.Single(m => m.Id == a.Talk!.Partner(a.Id));
        Assert.Same(a.Talk, b.Talk);
        Assert.Equal(new Gaze(GazeKind.Person, b.Id), a.Gaze);
        Assert.Equal(new Gaze(GazeKind.Person, a.Id), b.Gaze);
        Assert.Equal(a.SeatFire, b.SeatFire);
    }

    [Fact]
    public void NachDemGespraech_ErinnernSichBeide_UndRedenNichtGleichWieder()
    {
        var (sim, _) = Runde.Create(1);
        Talk? talk = null;
        Assert.True(Until(sim, w =>
        {
            talk = Talking(w).FirstOrDefault()?.Talk ?? talk;
            return talk?.Outcome is TalkOutcome.Good or TalkOutcome.Chat;
        }));
        sim.Step(); // Begegnungen kommen im nächsten Tick an
        var w = sim.World;
        foreach (int id in new[] { talk!.Asker, talk.Asked })
        {
            var f = w.Village.Members.Single(m => m.Id == id);
            Assert.Contains(f.Bonds[talk.Partner(id)].Experiences, e => e.Kind is EncounterKind.Chat or EncounterKind.GoodTalk);
        }
        for (int i = 0; i < sim.Creatures!.TalkPause * w.Calendar.TicksPerDay - 2; i++)
        {
            sim.Step();
            Assert.DoesNotContain(w.Village.Members, m => m.Id == talk.Asker && m.Talk is { } next && next.Partner(m.Id) == talk.Asked);
        }
    }

    [Fact]
    public void NotGehtVor_DasGespraechEndetOhneFolgen()
    {
        var (sim, _) = Runde.Create(1);
        Assert.True(Until(sim, w => Talking(w).Count > 0));
        var f = Talking(sim.World)[0];
        var (talk, partner) = (f.Talk!, sim.World.Village.Members.Single(m => m.Id == f.Talk!.Partner(f.Id)));
        f.Action = ActionKind.Flee;
        f.DecisionCooldown = 5;
        sim.Step();
        Assert.Null(f.Talk);
        Assert.Null(partner.Talk);
        Assert.Equal(TalkOutcome.Open, talk.Outcome);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WerSauerOderDurstigIst_LaesstSichNichtAnsprechen(bool thirsty)
    {
        var (sim, _) = Runde.Create(1);
        var w = sim.World;
        Assert.True(Until(sim, x => x.Village.Members.Count(m => m.Seat >= 0) >= 4 && Talking(x).Count == 0));
        var one = w.Village.Members.First(m => m.Seat >= 0 && !m.IsPlayer);
        foreach (var o in w.Village.Members.Where(m => m != one))
            if (!thirsty) w.Village.Social.Report(w, EncounterKind.Quarrel, o, one);
        for (int i = 0; i < 60; i++)
        {
            if (thirsty) one.Thirst = 0.65f;
            sim.Step();
            // sauer: Er selbst kann einen ansprechen, wird aber von niemandem in ein Gespräch gezogen
            Assert.False(one.Talk is { } t && t.Asked == one.Id);
        }
    }

    [Fact]
    public void NachZwanzigTagen_GibtEsFreunde_AberNichtNur()
    {
        var r = Gespraeche.Run(3, 5, 20);
        Assert.Equal(6, r.Alive);
        Assert.InRange(r.PerDay, 0.5f, 5f);
        Assert.InRange(r.Friends, 0.05f, 0.75f);
        Assert.True(r.Announced > 0);
    }

    [Fact]
    public void Gespraeche_SindDeterministisch() => Assert.Equal(Gespraeche.Run(2, 5, 5), Gespraeche.Run(2, 5, 5));
}
