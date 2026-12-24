using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Plan Beziehungen, Schritt 2: Begegnungen werden zu Erlebnissen, und nur bei dem, der sie mitbekommt.</summary>
public class BeziehungTests
{
    private static readonly Calendar Cal = new();

    /// <summary>Runde am Feuer, in der alle wach sind und ins Feuer schauen; ohne laufende Simulation, damit nichts dazwischenkommt.</summary>
    private static (World World, SocialSystem Social, Func<string, Foermling> Who) Stage(bool likings = false)
    {
        var (sim, fire) = Runde.Create(1);
        for (int i = 0; i < 400 && sim.World.Village.Members.Count(m => m.Seat >= 0) < 5; i++) sim.Step();
        var w = sim.World;
        int seat = 0;
        foreach (var m in w.Village.Members.Where(m => !m.IsPlayer))
        {
            (m.Action, m.Seat, m.SeatFire, m.Gaze) = (ActionKind.Warm, seat++, fire.PlotId, new Gaze(GazeKind.Fire, fire.Field));
            if (!likings) m.Likings = Array.Empty<Liking>();
            m.BondsById.Clear();
            m.GuessesByPair.Clear();
        }
        foreach (var a in w.Village.Members)
            foreach (var b in w.Village.Members)
                if (a.Id < b.Id) w.Village.Social.FixedChemistry[(a.Id, b.Id)] = 0f;
        w.Village.Social.Open.Clear();
        return (w, (SocialSystem)sim.Systems.Single(s => s is SocialSystem), n => n == "Bero"
            ? w.Village.Members.First(m => !m.IsPlayer) // den ersten bringt die Lichtung mit, unter eigenem Namen
            : w.Village.Members.Single(m => m.Name == n));
    }

    private static void Spread(World w, SocialSystem s)
    {
        if (w.Tick % 10 == 0) w.Tick++; // nur verteilen, nichts Neues erkennen
        s.Tick(w);
    }

    private static float Feels(World w, Foermling a, Foermling b, Feeling f) => a.Bonds[b.Id].Of(f, w.Tick, w.Calendar);

    private static Encounter At(int id, float day, EncounterKind kind, Skill skill = Skill.None) =>
        new(id, (long)(day * Cal.TicksPerDay), 0, kind, 1, 2, skill, null);

    [Fact]
    public void BeideSeiten_HabenEigeneWerte()
    {
        var (w, s, who) = Stage();
        var (bero, fenja) = (who("Bero"), who("Fenja"));
        w.Village.Social.Report(w, EncounterKind.Gift, bero, fenja);
        Spread(w, s);
        Assert.Equal(13f, Feels(w, bero, fenja, Feeling.Care), 2);
        Assert.Equal(20f, Feels(w, bero, fenja, Feeling.Affection), 2);
        Assert.Equal(26f, Feels(w, fenja, bero, Feeling.Affection), 2);
        Assert.Equal(33f, Feels(w, fenja, bero, Feeling.Trust), 2);
        Assert.Empty(who("Kip").Bonds); // danebensitzen allein macht keine Beziehung
    }

    [Fact]
    public void DasselbeEreignis_WirktNieDoppelt()
    {
        var (w, s, who) = Stage();
        w.Village.Social.Report(w, EncounterKind.GoodTalk, who("Bero"), who("Fenja"));
        Spread(w, s);
        float once = Feels(w, who("Fenja"), who("Bero"), Feeling.Affection);
        Spread(w, s);
        Assert.Equal(once, Feels(w, who("Fenja"), who("Bero"), Feeling.Affection));

        var bond = new Bond(1, "x", 0f, 0);
        var e = At(7, 0, EncounterKind.Meal);
        Assert.True(bond.Add(e, EncounterRole.Target, 1f, Cal) > 0f);
        Assert.Equal(0f, bond.Add(e, EncounterRole.Target, 1f, Cal));
    }

    /// <summary>Ein Zeuge, der hinsieht, bekommt es mit. Träumt er, schläft er oder schaut er weg, dann nicht.</summary>
    [Theory]
    [InlineData("schaut", true)]
    [InlineData("träumt", false)]
    [InlineData("schläft", false)]
    [InlineData("weggedreht", false)]
    [InlineData("Wand", false)]
    [InlineData("weit weg", false)]
    public void NurWerEsSieht_WeissDavon(string how, bool knows)
    {
        var (w, s, who) = Stage();
        var (bero, fenja, vera) = (who("Bero"), who("Fenja"), who("Vera"));
        if (how == "träumt") fenja.Gaze = new Gaze(GazeKind.Dream);
        if (how == "schläft") fenja.Action = ActionKind.Sleep;
        if (how == "weggedreht")
        {
            // steht neben dem Feuer auf dem Nachbarfeld und schaut von ihm weg
            (fenja.Seat, fenja.Gaze) = (-1, default);
            fenja.Field = w.Terrain.NeighborIndices[bero.Field * 6];
            fenja.Facing = 0f; // Osten, Bero sitzt im Westen
        }
        if (how == "weit weg")
        {
            (fenja.Seat, fenja.Gaze) = (-1, default);
            fenja.Field = w.Terrain.Layers.Select((_, i) => i).First(i => w.Terrain.CoordOf(i).DistanceTo(w.Terrain.CoordOf(bero.Field)) == 12);
        }
        if (how == "Wand")
        {
            (fenja.Seat, bero.Seat) = (-1, -1);
            int east = w.Terrain.NeighborIndices[bero.Field * 6];
            (fenja.Field, fenja.Gaze) = (east, new Gaze(GazeKind.Person, bero.Id));
            Assert.True(Notices(w, s, fenja, bero));
            // große Steine übereinander, quer zwischen beiden
            var parts = Enumerable.Range(0, 6).Select(i => CraftPart.Stone(i + 1, new Vector3(1.5f, 0.1f + 0.2f * i, 0), 0.3f, 1.6f, 0.2f)).ToList();
            Assert.NotNull(w.Building.CommitCraft(w, bero.Field, new[] { bero.Field, east }, parts));
        }
        w.Village.Social.Report(w, EncounterKind.SkillFailed, bero, vera, Skill.Binding);
        Spread(w, s);
        Assert.Equal(knows, fenja.Bonds.ContainsKey(bero.Id));
        Assert.True(vera.Bonds.ContainsKey(bero.Id)); // sie war selbst dabei
    }

    private static bool Notices(World w, SocialSystem s, Foermling f, Foermling actor) =>
        s.Creatures.Notices(w, f, new Encounter(999, w.Tick, actor.Field, EncounterKind.SkillFailed, actor.Id, -1, Skill.None, null), actor, 0);

    [Fact]
    public void Lautes_HoertAuchEinTraeumer_UndNurSehrLautesWecktAuf()
    {
        var (w, s, who) = Stage();
        var (fenja, kip) = (who("Fenja"), who("Kip"));
        fenja.Gaze = new Gaze(GazeKind.Dream);
        kip.Action = ActionKind.Sleep;
        var e = new Encounter(999, w.Tick, who("Bero").Field, EncounterKind.Quarrel, who("Bero").Id, who("Vera").Id, Skill.None, null);
        Assert.True(s.Creatures.Notices(w, fenja, e, who("Bero"), 1));
        Assert.False(s.Creatures.Notices(w, kip, e, who("Bero"), 1));
        Assert.True(s.Creatures.Notices(w, kip, e, who("Bero"), 2));
    }

    /// <summary>Adrians Lagerfeuer-Test (docs/beziehungsstern.md, 6): Fenja besteht nur aufs Binden, wenn sie den Knoten aufgehen sah.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lagerfeuer_DerAufgegangeneKnoten(bool saw)
    {
        var (w, s, who) = Stage();
        var (bero, fenja) = (who("Bero"), who("Fenja"));
        if (!saw) fenja.Gaze = new Gaze(GazeKind.Dream);
        w.Village.Social.Report(w, EncounterKind.SkillFailed, bero, null, Skill.Binding);
        Spread(w, s);
        Assert.Equal(saw, SocialSystem.InsistsOnDoing(w, fenja, bero, Skill.Binding));
        Assert.False(SocialSystem.InsistsOnDoing(w, fenja, bero, Skill.Fishing)); // gilt nur fürs Binden
        if (!saw) return;
        Assert.Equal(30f, Feels(w, fenja, bero, Feeling.Trust), 2); // seine Zusagen haben damit nichts zu tun
        fenja.Gaze = new Gaze(GazeKind.Fire);
        for (int i = 0; i < 2; i++) { w.Village.Social.Report(w, EncounterKind.SkillShown, bero, null, Skill.Binding); Spread(w, s); }
        Assert.False(SocialSystem.InsistsOnDoing(w, fenja, bero, Skill.Binding)); // mehrere gelungene Bindungen später
        Assert.Contains(fenja.Bonds[bero.Id].Experiences, x => x.Kind == EncounterKind.SkillFailed); // erinnern darf sie sich
    }

    [Fact]
    public void Vermutung_KannFalschSein_UndUnbekanntIstNichtNull()
    {
        var (w, s, who) = Stage();
        var (bero, fenja) = (who("Bero"), who("Fenja"));
        fenja.Likings = new[] { new Liking("ruhe", true) };
        w.Village.Social.Report(w, EncounterKind.GoodTalk, bero, fenja, topic: "ruhe");
        Spread(w, s);
        var guess = bero.Guesses[(fenja.Id, bero.Id)];
        Assert.True(guess.Knows(Feeling.Affection));
        Assert.False(guess.Knows(Feeling.Romance));
        Assert.True(bero.Bonds[fenja.Id].Knows(Feeling.Romance)); // das eigene Gefühl kennt er
        Assert.NotEqual(Feels(w, fenja, bero, Feeling.Affection), guess.Of(Feeling.Affection, w.Tick, w.Calendar));

        // im Schlaf kränkt man sie nicht spürbar, und wer schläft, ahnt nichts
        fenja.Action = ActionKind.Sleep;
        w.Village.Social.Report(w, EncounterKind.Teased, bero, fenja);
        Spread(w, s);
        Assert.Single(fenja.Bonds[bero.Id].Experiences);
        Assert.Equal(2, guess.Experiences.Count); // Bero glaubt, sie sei gekränkt
    }

    [Fact]
    public void Streit_SenktZuneigung_AberNichtVerbundenheitUndFuersorge()
    {
        var bond = new Bond(1, "Bruder", 0f, 0);
        bond.Set(0, 0, 40, 40, 95, 70, 30);
        bond.Add(At(1, 0, EncounterKind.Quarrel), EncounterRole.Target, 1f, Cal);
        Assert.Equal(30f, bond.Of(Feeling.Affection, 0, Cal), 2);
        Assert.Equal(95f, bond.Of(Feeling.Attachment, 0, Cal), 2);
        Assert.Equal(70f, bond.Of(Feeling.Care, 0, Cal), 2);
        Assert.Equal(EncounterKind.Quarrel, bond.GrudgeAt(0, Cal)!.Value.Cause);
        bond.Add(At(2, 1, EncounterKind.Reconciled), EncounterRole.Target, 1f, Cal);
        Assert.InRange(bond.GrudgeAt(Cal.TicksPerDay, Cal)!.Value.Strength, 10f, 15f);
        Assert.Null(bond.GrudgeAt(40 * Cal.TicksPerDay, Cal));
    }

    [Fact]
    public void Erlebnisse_Verblassen_UndWiederholungZaehltWeniger()
    {
        var bond = new Bond(1, "x", 0f, 0);
        bond.Add(At(1, 0, EncounterKind.GoodTalk), EncounterRole.Target, 1f, Cal);
        Assert.Equal(26f, bond.Of(Feeling.Affection, 0, Cal), 2);
        Assert.Equal(0.7f, bond.Add(At(2, 0, EncounterKind.GoodTalk), EncounterRole.Target, 1f, Cal), 2);
        Assert.InRange(bond.Of(Feeling.Affection, 20 * Cal.TicksPerDay, Cal), 20.5f, 22f); // nach 20 Tagen fast weg
        for (int i = 3; i < 60; i++) bond.Add(At(i, i, (EncounterKind)(i % 4)), EncounterRole.Target, 1f, Cal);
        Assert.InRange(bond.Experiences.Count, 1, Bond.MaxExperiences);
    }

    [Fact]
    public void Chemie_HaengtNurAnSeedUndPaar()
    {
        var a = new SocialState();
        var b = new SocialState();
        b.Chemistry(5, 8, 9); // andere Reihenfolge
        Assert.Equal(a.Chemistry(5, 3, 4), b.Chemistry(5, 4, 3));
        Assert.NotEqual(a.Chemistry(5, 3, 4), a.Chemistry(6, 3, 4));
        var all = Enumerable.Range(0, 60).SelectMany(i => Enumerable.Range(i + 1, 10).Select(k => a.Chemistry(1, i, i + k))).ToList();
        Assert.All(all, c => Assert.InRange(c, -15f, 15f));
        Assert.InRange(all.Average(), -1f, 1f);
        Assert.Contains(all, c => c < -8f);
        Assert.Contains(all, c => c > 8f);
    }

    [Fact]
    public void Vorlieben_DreiBisVier_KeineDoppelt_JeSeedGleich()
    {
        for (int id = 0; id < 50; id++)
        {
            var l = LikingCatalog.Draw(3, id);
            Assert.InRange(l.Count, 3, 4);
            Assert.Equal(l.Count, l.Select(x => x.Id).Distinct().Count());
            Assert.Contains(l, x => x.Loves);
            Assert.Equal(l, LikingCatalog.Draw(3, id));
        }
    }

    [Fact]
    public void StirbtJemand_BleibenDieErinnerungen_UndErSelbstErlebtNichtsMehr()
    {
        var (w, s, who) = Stage();
        var (bero, fenja) = (who("Bero"), who("Fenja"));
        w.Village.Social.Report(w, EncounterKind.Meal, bero, fenja);
        Spread(w, s);
        fenja.Cause = DeathCause.Hunger;
        w.Village.Social.Report(w, EncounterKind.Meal, bero, fenja);
        Spread(w, s);
        Assert.Single(fenja.Bonds[bero.Id].Experiences);
        w.Village.Members.Remove(fenja);
        Assert.Equal("Fenja", bero.Bonds[fenja.Id].Name);
        Assert.True(Feels(w, bero, fenja, Feeling.Affection) > 20f);
    }

    [Fact]
    public void GemeinsamesEssenAmFeuer_IstEinErlebnis_AuchBeiVielenHappen()
    {
        var (w, s, who) = Stage();
        var (bero, fenja, kip) = (who("Bero"), who("Fenja"), who("Kip"));
        while (w.Tick % 10 != 0) w.Tick++;
        for (int i = 0; i < 5; i++, w.Tick += 10)
        {
            bero.MealTick = fenja.MealTick = w.Tick;
            s.Tick(w);
        }
        Assert.Single(bero.Bonds[fenja.Id].Experiences);
        Assert.Empty(kip.Bonds); // saß nur daneben
    }

    [Fact]
    public void ErlebnisseAendernDenVerlaufDerWeltNicht_UndLaufenGleich()
    {
        (ulong Sum, int Count, string Bonds) Run()
        {
            var (sim, _) = Runde.Create(2);
            for (int i = 0; i < 1500; i++) sim.Step();
            var w = sim.World;
            return (w.Checksum(), w.Village.Social.Count, string.Join("|", w.Village.Members.SelectMany(m => m.Bonds.Values.Select(b => $"{m.Id}>{b.Other}:{b.Of(Feeling.Affection, w.Tick, w.Calendar):0.000}"))));
        }
        Assert.Equal(Run(), Run());
    }

    /// <summary>Rechenprobe (2.13): nach einem Jahr weder alle Freunde noch alle Fremde.</summary>
    [Fact]
    public void NachEinemJahr_GibtEsFreunde_UndSolcheDieSichNichtMoegen()
    {
        var r = Enumerable.Range(1, 60).Select(s => BeziehungsProbe.Run((ulong)s, 5, 60)).ToList();
        Assert.InRange(r.Average(x => x.Friends), 0.03f, 0.35f);
        Assert.InRange(r.Average(x => x.Dislikes), 0.05f, 0.4f);
    }
}
