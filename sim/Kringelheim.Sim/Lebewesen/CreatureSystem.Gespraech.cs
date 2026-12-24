using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Reden (Plan Beziehungen, Schritt 3): Wer am Feuer sitzt oder müßig umherzieht, spricht jemanden an, den er sieht. Der
/// geht darauf ein oder hat einen Grund dagegen. Not, Müdigkeit und Arbeit gehen vor: Ein Gespräch hält niemanden davon
/// ab, etwas anderes zu tun, es endet dann einfach.
/// </summary>
public sealed partial class CreatureSystem
{
    private SimRandom? _talkRng;

    /// <summary>Reden sie miteinander? Nur für Vergleichsläufe abschaltbar.</summary>
    public bool Talks { get; set; } = true;
    /// <summary>So lange (Tage) redet dasselbe Paar danach nicht wieder.</summary>
    public float TalkPause { get; set; } = 0.4f;
    /// <summary>Ab diesem Hunger, Durst oder dieser Müdigkeit hat niemand Lust zu reden.</summary>
    public float TalkMaxNeed { get; set; } = 0.6f;
    private const int TalkCheck = 5;

    /// <summary>Sitzt am Feuer oder zieht nur umher, ist also frei für ein Gespräch.</summary>
    private static bool AtLeisure(Foermling f) => f.Alive && f.Boat == null && f.MoveOrder < 0 && f.Leading == null
        && (f.Action == ActionKind.Warm && f.Seat >= 0 || f.Action == ActionKind.Wander);

    private static Foermling? Member(World world, int id) => world.Village.Members.Find(m => m.Id == id && m.Alive);

    private void Converse(World world, Foermling f)
    {
        if (f.Talk is { } talk)
        {
            var partner = Member(world, talk.Partner(f.Id));
            if (partner?.Talk != talk || !AtLeisure(f) || !AtLeisure(partner) || !Together(world, f, partner)) EndTalk(world, f, partner, talk, brokenOff: true);
            else if (world.Tick >= talk.Until) EndTalk(world, f, partner, talk, brokenOff: false);
            else if (talk.Speaker(world.Tick) == f.Id && (world.Tick - talk.Start) % Talk.Turn == 0) Show(world, f, PictureOf(talk), Talk.Turn);
            return;
        }
        // die Spielfigur spricht niemanden von selbst an, aber man kann sie ansprechen
        if (!Talks || f.IsPlayer || world.Tick % TalkCheck != f.Id % TalkCheck || !AtLeisure(f) || f.Gaze.Kind == GazeKind.Dream || Needs(f) != null) return;
        List<(Foermling Who, float Weight)>? near = null;
        foreach (var o in world.Village.Members)
        {
            if (o == f || o.Talk != null || !AtLeisure(o) || Paused(world, f, o) || !Together(world, f, o)) continue;
            if (f.Seat < 0 && !SeesPerson(world, f, o, world.Terrain.CoordOf(f.Field).DistanceTo(world.Terrain.CoordOf(o.Field)))) continue;
            (near ??= new()).Add((o, Draw(world, f, o)));
        }
        if (near == null) return;
        var rng = _talkRng ??= SimRandom.Derive(world.Seed, 0x7A1C_0003UL);
        if (rng.NextDouble() >= 0.04 + 0.16 * f.Sociability) return;
        double pick = rng.NextDouble() * near.Sum(n => n.Weight);
        var to = near[^1].Who;
        foreach (var (who, weight) in near) if ((pick -= weight) < 0) { to = who; break; }
        Address(world, f, to, rng);
    }

    /// <summary>Am selben Feuer, oder beide zu Fuß höchstens ein Feld auseinander.</summary>
    private static bool Together(World world, Foermling a, Foermling b) =>
        a.Seat >= 0 || b.Seat >= 0 ? a.Seat >= 0 && b.Seat >= 0 && a.SeatFire == b.SeatFire : NearTo(world, a, b, 1);

    /// <summary>Wie gern er diesen anspricht: Gemochte zuerst, Gesellige auch Fremde, bei Groll fast nie.</summary>
    private static float Draw(World world, Foermling f, Foermling o)
    {
        if (!f.BondsById.TryGetValue(o.Id, out var bond)) return 0.1f + 0.4f * f.Sociability;
        float w = 0.05f + bond.Of(Feeling.Affection, world.Tick, world.Calendar) / 50f;
        return bond.GrudgeAt(world.Tick, world.Calendar) != null ? w * 0.1f : w;
    }

    private static (int, int) Pair(Foermling a, Foermling b) => a.Id < b.Id ? (a.Id, b.Id) : (b.Id, a.Id);

    private static bool Paused(World world, Foermling a, Foermling b) =>
        world.Village.Social.TalkPause.TryGetValue(Pair(a, b), out long until) && world.Tick < until;

    private string? Needs(Foermling f) => f.Thirst > TalkMaxNeed ? "hat Durst" : f.Hunger > TalkMaxNeed ? "hat Hunger" : f.Tiredness > TalkMaxNeed + 0.1f ? "ist müde" : null;

    private void Address(World world, Foermling f, Foermling to, SimRandom rng)
    {
        string? no = Refusal(world, f, to, rng);
        bool log = world.Log.On(LogTopic.Beziehung);
        if (no != null)
        {
            world.Village.Social.TalkPause[Pair(f, to)] = world.Tick + (long)(TalkPause * 0.5f * world.Calendar.TicksPerDay);
            LookAt(world, f, new Gaze(GazeKind.Person, to.Id), 4);
            if (log) world.Log.Write(world, LogTopic.Beziehung, $"{f.Name} spricht {to.Name} an, aber {to.Name} {no}");
            return;
        }
        var (topic, about, fondly) = ChooseTopic(world, f, to, rng);
        int ticks = Talk.Turn * rng.Range(3, 7);
        var talk = new Talk { Asker = f.Id, Asked = to.Id, Topic = topic, About = about, Fondly = fondly, Start = world.Tick, Until = world.Tick + ticks };
        foreach (var (a, b) in new[] { (f, to), (to, f) })
        {
            a.Talk = talk;
            LookAt(world, a, new Gaze(GazeKind.Person, b.Id), ticks);
            a.Picture = null;
        }
        Show(world, f, PictureOf(talk), Talk.Turn);
        if (log) world.Log.Write(world, LogTopic.Beziehung, $"{f.Name} redet mit {to.Name} über {TopicText(world, talk)}");
    }

    /// <summary>Warum der andere nicht reden will, oder null. Er entscheidet nur nach dem, was er selbst fühlt.</summary>
    private string? Refusal(World world, Foermling from, Foermling f, SimRandom rng)
    {
        if (Needs(f) is { } need) return need;
        if (f.BondsById.TryGetValue(from.Id, out var bond))
        {
            if (bond.GrudgeAt(world.Tick, world.Calendar) != null) return "ist noch sauer";
            if (bond.Of(Feeling.Affection, world.Tick, world.Calendar) < 14f && rng.NextDouble() < 0.6) return "geht ihm aus dem Weg";
        }
        return rng.NextDouble() < 0.25 * (1f - f.Sociability) ? "will seine Ruhe" : null;
    }

    /// <summary>
    /// Worüber er redet: am ehesten über jemanden, mit dem er gerade etwas erlebt hat, sonst über das Wetter, das Essen
    /// oder etwas, das er liebt oder hasst.
    /// </summary>
    private static (string? Topic, int About, bool Fondly) ChooseTopic(World world, Foermling f, Foermling to, SimRandom rng)
    {
        double roll = rng.NextDouble();
        if (roll < 0.35)
        {
            long since = world.Tick - 2L * world.Calendar.TicksPerDay;
            var fresh = f.BondsById.Values.Where(b => b.Other != to.Id && b.Experiences.Any(e => e.Tick >= since))
                .OrderByDescending(b => b.Experiences.Max(e => e.Tick)).ThenBy(b => b.Other).FirstOrDefault();
            if (fresh != null) return (null, fresh.Other, Likes(world, fresh));
        }
        if (roll < 0.5 && world.Ecology.Weather.Precipitation > 0f) return ("regen", -1, true);
        if (roll < 0.6 && f.MealFood != null && world.Tick - f.MealTick < world.Calendar.TicksPerDay / 4) return (f.MealFood, -1, true);
        return (f.Likings.Count > 0 ? f.Likings[rng.Range(0, f.Likings.Count)].Id : "feuer", -1, true);
    }

    private static bool Likes(World world, Bond bond) =>
        bond.Of(Feeling.Affection, world.Tick, world.Calendar) >= 18f && bond.GrudgeAt(world.Tick, world.Calendar) == null;

    private static Picture PictureOf(Talk talk) => talk.Topic == null ? new Picture(talk.Fondly ? Sign.Note : Sign.Flash, talk.About) : new Picture(talk.Topic switch
    {
        "feuer" => Sign.Fire, "fisch" => Sign.Fish, "beeren" => Sign.Food, "tiere" => Sign.Paw, "bauen" => Sign.Log, "ruhe" => Sign.Bed, _ => Sign.Tear,
    });

    /// <summary>Worum es geht, in Worten (auch für das Infofenster).</summary>
    public static string TopicText(World world, Talk talk) =>
        talk.Topic != null ? LikingCatalog.NameOf(talk.Topic) : world.Village.Members.Find(m => m.Id == talk.About)?.Name ?? "jemanden, der nicht mehr da ist";

    private void EndTalk(World world, Foermling f, Foermling? partner, Talk talk, bool brokenOff)
    {
        foreach (var m in new[] { f, partner })
            if (m != null && m.Talk == talk) (m.Talk, m.Picture, m.GazeUntil, m.Gaze) = (null, null, world.Tick, m.IsPlayer ? default : m.Gaze);
        var pair = talk.Asker < talk.Asked ? (talk.Asker, talk.Asked) : (talk.Asked, talk.Asker);
        world.Village.Social.TalkPause[pair] = world.Tick + (long)(TalkPause * world.Calendar.TicksPerDay);
        bool log = world.Log.On(LogTopic.Beziehung);
        if (partner == null || brokenOff && (world.Tick - talk.Start) * 2 < talk.Until - talk.Start)
        {
            if (log) world.Log.Write(world, LogTopic.Beziehung, $"Gespräch über {TopicText(world, talk)} abgebrochen: {f.Name}{(partner == null ? " ist allein" : $" und {partner.Name} haben anderes zu tun")}");
            return;
        }
        var (asker, asked) = f.Id == talk.Asker ? (f, partner) : (partner, f);
        float shared = Agreement(world, asker, asked, talk), chemistry = world.Village.Social.Chemistry(world.Seed, asker.Id, asked.Id) / SocialState.MaxChemistry;
        float mood = chemistry + (Affection(world, asked, asker) - 30f) / 60f + (float)_talkRng!.NextDouble() - 0.5f + shared;
        talk.Outcome = mood > 0.35f ? TalkOutcome.Good : mood > -0.55f ? TalkOutcome.Chat : TalkOutcome.Awkward;
        if (talk.Outcome != TalkOutcome.Awkward) // danebengegangen bleibt vorerst ohne Folgen (Schritt 8)
            world.Village.Social.Report(world, talk.Outcome == TalkOutcome.Good ? EncounterKind.GoodTalk : EncounterKind.Chat, asker, asked, topic: talk.Topic);
        if (talk.Outcome == TalkOutcome.Good) { Show(world, asker, new Picture(Sign.Note), 6); Show(world, asked, new Picture(Sign.Note), 6); }
        else if (talk.Outcome == TalkOutcome.Awkward) Show(world, asked, new Picture(Sign.Flash), 6);
        if (log)
            world.Log.Write(world, LogTopic.Beziehung, $"{asker.Name} und {asked.Name} über {TopicText(world, talk)}: {OutcomeText(talk.Outcome)}, weil "
                + (shared > 0f ? "sie sich darüber einig sind" : shared < 0f ? "sie es verschieden sehen" : chemistry > 0.3f ? "sie sich gut verstehen" : chemistry < -0.3f ? "sie nicht recht zueinander passen" : "es sich so ergab"));
    }

    public static string OutcomeText(TalkOutcome o) => o switch { TalkOutcome.Good => "gutes Gespräch", TalkOutcome.Awkward => "danebengegangen", _ => "geplaudert" };

    private static float Affection(World world, Foermling f, Foermling o) =>
        f.BondsById.TryGetValue(o.Id, out var bond) ? bond.Of(Feeling.Affection, world.Tick, world.Calendar) : EncounterCatalog.Default.Start.Affection;

    /// <summary>Sind sich beide über das Thema einig? 0, wenn der andere keine Meinung dazu hat.</summary>
    private static float Agreement(World world, Foermling asker, Foermling asked, Talk talk)
    {
        if (talk.Topic == null)
            return talk.About == asked.Id || !asked.BondsById.TryGetValue(talk.About, out var bond) ? 0f : Likes(world, bond) == talk.Fondly ? 0.4f : -0.6f;
        foreach (var a in asker.Likings)
            foreach (var b in asked.Likings)
                if (a.Id == talk.Topic && b.Id == talk.Topic) return a.Loves == b.Loves ? 0.6f : -0.8f;
        return 0f;
    }
}
