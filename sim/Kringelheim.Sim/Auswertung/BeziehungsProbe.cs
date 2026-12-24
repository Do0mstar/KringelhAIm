using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Auswertung;

/// <summary>
/// Rechenprobe für den Beziehungsstern (Plan Beziehungen, 2.13): nur die Werte, ohne Welt. Jeden Abend essen einige
/// zusammen und reden, dabei entscheiden Vorlieben, Chemie und Zuneigung, wie es läuft. So sieht man, ob am Ende alle
/// Freunde oder alle Fremde sind, bevor es die Gespräche im Spiel gibt.
/// </summary>
public static class BeziehungsProbe
{
    /// <summary>Anteile der Richtungen am Ende: Zuneigung ab 60, unter 20, dazwischen, dazu Mittelwerte.</summary>
    public readonly record struct Result(float Friends, float Dislikes, float Affection, float Attachment, float Trust, float Grudges, int Pairs);

    private sealed record Person(int Id, float Sociability, List<Liking> Likings, Dictionary<int, Bond> Bonds);

    public static Result Run(ulong seed, int people, int days)
    {
        var cal = new Calendar();
        var social = new SocialState();
        var rng = SimRandom.Derive(seed, 0xB2E1_0002UL);
        var all = Enumerable.Range(0, people).Select(i => new Person(i, (float)rng.NextDouble(), LikingCatalog.Draw(seed, i), new())).ToList();
        int next = 1;

        Bond To(Person a, Person b, long tick)
        {
            if (!a.Bonds.TryGetValue(b.Id, out var bond)) a.Bonds[b.Id] = bond = new Bond(b.Id, "", social.Chemistry(seed, a.Id, b.Id), tick);
            return bond;
        }
        void Happen(EncounterKind kind, Person a, Person b, long tick, string? topic)
        {
            var data = EncounterCatalog.Default.Of(kind);
            var e = new Encounter(next++, tick, 0, kind, a.Id, b.Id, Skill.None, topic ?? data.Topic);
            foreach (var (me, other, role) in new[] { (a, b, EncounterRole.Actor), (b, a, EncounterRole.Target) })
                if (data.For(role) != null)
                    To(me, other, tick).Add(e, role, SocialSystem.Personal(me.Sociability, me.Likings, social.Chemistry(seed, me.Id, other.Id), e, data, role), cal);
        }

        for (int day = 0; day < days; day++)
        {
            long tick = day * (long)cal.TicksPerDay + cal.TicksPerDay * 18 / 24;
            var eaters = all.Where(_ => rng.NextDouble() < 0.6).ToList();
            string? food = rng.NextDouble() < 0.5 ? "fisch" : "beeren";
            // gemeinsam isst man mit dem, der daneben sitzt, nicht mit dem ganzen Dorf
            for (int i = 0; i + 1 < eaters.Count; i++) if (rng.NextDouble() < 0.5) Happen(EncounterKind.Meal, eaters[i], eaters[i + 1], tick, food);
            foreach (var a in all)
            {
                if (rng.NextDouble() > 0.4 + 0.6 * a.Sociability) continue;
                var b = all[rng.Range(0, people)];
                if (b == a) continue;
                // eher jemand, den er mag
                var c = all[rng.Range(0, people)];
                if (c != a && Affection(a, c) > Affection(a, b)) b = c;
                var topic = a.Likings[rng.Range(0, a.Likings.Count)];
                int same = b.Likings.FindIndex(l => l.Id == topic.Id);
                float mood = social.Chemistry(seed, a.Id, b.Id) / 15f + (Affection(b, a) - 30f) / 60f + (float)rng.NextDouble() - 0.5f
                    + (same < 0 ? 0f : b.Likings[same].Loves == topic.Loves ? 0.6f : -0.8f);
                var kind = mood > 0.35f ? EncounterKind.GoodTalk : mood > -0.55f ? EncounterKind.Chat
                    : b.Bonds.TryGetValue(a.Id, out var bad) && bad.GrudgeAt(tick, cal) != null ? EncounterKind.Quarrel : EncounterKind.Teased;
                Happen(kind, a, b, tick + a.Id, null);
            }

            float Affection(Person p, Person o) => p.Bonds.TryGetValue(o.Id, out var bond) ? bond.Of(Feeling.Affection, tick, cal) : 20f;
        }
        long end = days * (long)cal.TicksPerDay;
        var bonds = all.SelectMany(p => p.Bonds.Values).ToList();
        float pairs = people * (people - 1);
        float Mean(Feeling f) => bonds.Count == 0 ? 0f : bonds.Average(b => b.Of(f, end, cal));
        return new Result(bonds.Count(b => b.Of(Feeling.Affection, end, cal) >= 60f) / pairs, bonds.Count(b => b.Of(Feeling.Affection, end, cal) < 15f) / pairs,
            Mean(Feeling.Affection), Mean(Feeling.Attachment), Mean(Feeling.Trust), bonds.Count(b => b.GrudgeAt(end, cal) != null) / pairs, (int)pairs);
    }
}
