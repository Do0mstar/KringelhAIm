using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Auswertung;

/// <summary>
/// Wie sich Beziehungen im laufenden Dorf entwickeln (Plan Beziehungen, 3.10): die Runde am Feuer über viele Tage. Essen,
/// Wasser und Brennholz gehen nicht aus, damit nur das Miteinander zählt.
/// </summary>
public static class Gespraeche
{
    /// <summary>Gespräche je Kopf und Tag, Anteile am Ausgang und an allen Richtungen (Zuneigung ab 60, unter 15).</summary>
    public readonly record struct Result(int Alive, float PerDay, float Good, float Awkward, float Friends, float Dislikes, float Unknown, float Affection, int Announced);

    public static Result Run(ulong seed, int people, int days)
    {
        var names = Enumerable.Range(0, people).ToList();
        var rng = SimRandom.Derive(seed, 0x6E5A_0004UL);
        var crowd = names.Select(i => new Runde.Person(i < Runde.Standard.Count ? Runde.Standard[i].Name : $"Gast {i + 1}",
            (float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble())).ToList();
        var (sim, fire) = Runde.Create(seed, people: crowd);
        var w = sim.World;
        var fires = sim.Creatures!.Fires!;
        int home = w.Village.StorageFields[0], talks = 0, good = 0, awkward = 0;
        var open = new HashSet<Talk>();
        for (long i = (long)days * w.Calendar.TicksPerDay; i > 0; i--)
        {
            if (w.Tick % w.Calendar.TicksPerDay == 0)
            {
                fires.AddFuel(w, fire.PlotId, fires.MaxFuel);
                w.Stacks.Put(home, GoodsCatalog.Get("beeren"), people * 3f);
            }
            sim.Step();
            foreach (var m in w.Village.Members) if (m.Talk is { } t) open.Add(t);
            foreach (var t in open.Where(t => t.Outcome != TalkOutcome.Open).ToList())
            {
                open.Remove(t);
                talks++;
                if (t.Outcome == TalkOutcome.Good) good++; else if (t.Outcome == TalkOutcome.Awkward) awkward++;
            }
        }
        var bonds = w.Village.Members.Where(m => m.Alive).SelectMany(m => m.Bonds.Values).ToList();
        int all = people + 1; // dazu die Spielfigur, die man ansprechen kann
        float pairs = all * (all - 1f);
        float Feels(Bond b) => b.Of(Feeling.Affection, w.Tick, w.Calendar);
        return new Result(w.Village.Members.Count(m => m.Alive), talks * 2f / all / days, good / MathF.Max(1f, talks), awkward / MathF.Max(1f, talks),
            bonds.Count(b => Feels(b) >= 60f) / pairs, bonds.Count(b => Feels(b) < 15f) / pairs, 1f - bonds.Count / pairs,
            bonds.Count == 0 ? 0f : bonds.Average(Feels), w.Village.Social.Friends.Count);
    }
}
