using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Dorf;

/// <summary>
/// Macht aus Begegnungen Erlebnisse (Plan Beziehungen, Schritt 2): Beteiligte und Zeugen bekommen jede genau einmal, aber
/// nur, wenn sie sie wirklich mitbekommen (<see cref="CreatureSystem.Notices"/>, ADR 0020). Erkennt dazu gemeinsames Essen
/// und Arbeiten. Auf Entscheidungen wirkt noch nichts davon, der Verlauf der Welt bleibt derselbe.
/// </summary>
public sealed class SocialSystem : ISimSystem
{
    private readonly CreatureSystem _creatures;

    public SocialSystem(CreatureSystem creatures) => _creatures = creatures;

    internal CreatureSystem Creatures => _creatures;

    /// <summary>Unter diesem Respekt für eine Fertigkeit macht er es lieber selbst.</summary>
    public const float InsistBelow = 25f;

    /// <summary>Besteht <paramref name="f"/> darauf, diese Arbeit selbst zu machen, weil er sie dem anderen nicht zutraut?</summary>
    public static bool InsistsOnDoing(World world, Foermling f, Foermling other, Skill skill) =>
        f.BondsById.TryGetValue(other.Id, out var bond) && bond.RespectFor(skill, world.Tick, world.Calendar) < InsistBelow;

    /// <summary>So eng beieinander (Tage) müssen zwei essen, damit es eine gemeinsame Mahlzeit ist: eine halbe Stunde.</summary>
    public float MealTogether { get; set; } = 1f / 48f;
    /// <summary>So weit (Felder) vom Feuer zählt es noch als „am Feuer gegessen“.</summary>
    public int MealRange { get; set; } = 2;
    /// <summary>So lange (Tage) dauert es bis zur nächsten gemeinsamen Mahlzeit; zehn Happen sind eine.</summary>
    public float MealPause { get; set; } = 0.25f;
    /// <summary>So oft (Tage) zählt gemeinsame Arbeit.</summary>
    public float WorkPause { get; set; } = 1f;

    public void Tick(World world)
    {
        if (!world.Village.HasArrived && world.Village.Members.Count == 0) return;
        if (world.Tick % 10 == 0) FindShared(world);
        var open = world.Village.Social.Open;
        if (open.Count == 0) return;
        foreach (var e in open) Spread(world, e);
        open.Clear();
    }

    private void FindShared(World world)
    {
        var members = world.Village.Members;
        long meal = (long)(MealTogether * world.Calendar.TicksPerDay);
        for (int i = 0; i < members.Count; i++)
        {
            var a = members[i];
            bool eats = a.Alive && world.Tick - a.MealTick <= meal, works = a.Alive && a.Action == ActionKind.Work && a.WorkProgress > 0f;
            if (!eats && !works) continue;
            for (int k = i + 1; k < members.Count; k++)
            {
                var b = members[k];
                if (!b.Alive) continue;
                if (eats && world.Tick - b.MealTick <= meal && AtSameFire(world, a, b))
                    Share(world, EncounterKind.Meal, a, b, MealPause, a.MealFood == b.MealFood ? a.MealFood : null);
                if (works && b.Action == ActionKind.Work && b.WorkProgress > 0f && Distance(world, a.Field, b.Field) <= 1)
                    Share(world, EncounterKind.Worked, a, b, WorkPause, null);
            }
        }
    }

    private static int Distance(World world, int a, int b) => world.Terrain.CoordOf(a).DistanceTo(world.Terrain.CoordOf(b));

    private bool AtSameFire(World world, Foermling a, Foermling b) => _creatures.Fires is { } fires
        && fires.Fires.Any(f => f.Warm && Distance(world, a.Field, f.Field) <= MealRange && Distance(world, b.Field, f.Field) <= MealRange);

    private static void Share(World world, EncounterKind kind, Foermling a, Foermling b, float pauseDays, string? topic)
    {
        var social = world.Village.Social;
        var key = a.Id < b.Id ? (kind, a.Id, b.Id) : (kind, b.Id, a.Id);
        if (social.Shared.TryGetValue(key, out long last) && world.Tick - last < pauseDays * world.Calendar.TicksPerDay) return;
        social.Shared[key] = world.Tick;
        social.Report(world, kind, a, b, topic: topic);
    }

    private void Spread(World world, in Encounter e)
    {
        var data = EncounterCatalog.Default.Of(e.Kind);
        var members = world.Village.Members;
        int actorId = e.Actor, targetId = e.Target;
        var actor = members.Find(m => m.Id == actorId);
        var target = members.Find(m => m.Id == targetId);
        if (actor == null) return;
        bool log = world.Log.On(LogTopic.Beziehung);
        foreach (var f in members)
        {
            if (!f.Alive) continue;
            var role = e.RoleOf(f.Id);
            if (!_creatures.Notices(world, f, e, actor, data.Loud)) continue;
            if (f.Gaze.Kind == GazeKind.Dream && (role != EncounterRole.Witness || data.Loud > 0)) f.Gaze = default; // schreckt auf
            // was es für ihn selbst bedeutet: Beteiligte denken an den anderen, Zeugen an den, der etwas getan hat
            var about = role == EncounterRole.Actor ? target : actor;
            if (about != null && data.For(role) != null)
            {
                float weight = BondTo(world, f, about).Add(e, role, Personal(f.Sociability, f.Likings, world.Village.Social.Chemistry(world.Seed, f.Id, about.Id), e, data, role), world.Calendar);
                if (log && weight > 0f) world.Log.Write(world, LogTopic.Beziehung, $"{f.Name} über {about.Name}: {data.Title} (×{EventLog.Num(weight)}, {role})");
            }
            if (about != null) NoteFriendship(world, f, about);
            // was er daraus über die anderen schließt; ob die es selbst gemerkt haben, weiß er nicht
            if (target == null) continue;
            Suppose(world, f, actor, target, e, EncounterRole.Actor, data);
            Suppose(world, f, target, actor, e, EncounterRole.Target, data);
        }
    }

    /// <summary>Ab dieser Zuneigung auf beiden Seiten sind zwei Freunde.</summary>
    public const float FriendsFrom = 60f;

    /// <summary>In die Chronik kommt nur das Besondere: wenn sich zwei zum ersten Mal beide gern haben.</summary>
    private static void NoteFriendship(World world, Foermling a, Foermling b)
    {
        var pair = a.Id < b.Id ? (a.Id, b.Id) : (b.Id, a.Id);
        if (world.Village.Social.Friends.Contains(pair)) return;
        if (!a.BondsById.TryGetValue(b.Id, out var there) || there.Of(Feeling.Affection, world.Tick, world.Calendar) < FriendsFrom) return;
        if (!b.BondsById.TryGetValue(a.Id, out var back) || back.Of(Feeling.Affection, world.Tick, world.Calendar) < FriendsFrom) return;
        world.Village.Social.Friends.Add(pair);
        world.Village.Record(world.Tick, $"{a.Name} und {b.Name} sind Freunde geworden.");
    }

    /// <summary>Beziehung zu jemandem; sie entsteht mit der ersten bedeutsamen Begegnung.</summary>
    internal static Bond BondTo(World world, Foermling f, Foermling other)
    {
        if (!f.BondsById.TryGetValue(other.Id, out var bond))
            f.BondsById[other.Id] = bond = new Bond(other.Id, other.Name, world.Village.Social.Chemistry(world.Seed, f.Id, other.Id), world.Tick);
        return bond;
    }

    private static void Suppose(World world, Foermling f, Foermling from, Foermling to, in Encounter e, EncounterRole role, EncounterData data)
    {
        // was andere untereinander empfinden, merkt sich nur die Spielfigur (für das Infofenster)
        if (from == f || (to != f && !f.IsPlayer) || data.For(role) == null) return;
        if (!f.GuessesByPair.TryGetValue((from.Id, to.Id), out var guess))
            f.GuessesByPair[(from.Id, to.Id)] = guess = new Bond(to.Id, to.Name, 0f, world.Tick, guess: true);
        guess.Add(e, role, 1f, world.Calendar);
    }

    /// <summary>Wie wichtig ihm das ist: Gesellige und Paare mit guter Chemie haben mehr davon, Vorlieben färben es.</summary>
    internal static float Personal(float sociability, IReadOnlyList<Liking> likings, float chemistry, in Encounter e, EncounterData data, EncounterRole role)
    {
        float p = 1f;
        if (data.Social) p *= (0.6f + 0.8f * sociability) * (1f + chemistry / 20f);
        if (e.Topic is { } topic)
            foreach (var l in likings)
                if (l.Id == topic) p *= !l.Loves ? 0.5f : data.For(role) is { Affection: < 0f } ? 2f : 1.5f;
        return p;
    }
}
