using System.Text.Json;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Dorf;

/// <summary>Eine Vorliebe aus Daten/vorlieben.json und ob er sie liebt oder hasst (Plan Beziehungen, 2.6).</summary>
public readonly record struct Liking(string Id, bool Loves);

/// <summary>Die Liste der Vorlieben und wer welche hat.</summary>
public static class LikingCatalog
{
    public sealed record Entry(string Id, string Name);
    private sealed record LikingFile(List<Entry> Likings);

    private static IReadOnlyList<Entry>? _all;

    public static IReadOnlyList<Entry> All => LazyInitializer.EnsureInitialized(ref _all, () => // threadsicher: Tests laufen parallel
        JsonSerializer.Deserialize<LikingFile>(Oekosystem.SpeciesCatalog.ReadEmbedded("vorlieben.json"), GoodsCatalog.Options)?.Likings
        ?? throw new InvalidDataException("Keine Vorlieben gefunden."))!;

    public static string NameOf(string id) => All.First(e => e.Id == id).Name;

    /// <summary>
    /// Drei bis vier Vorlieben, davon wenigstens eine geliebte. Sie hängen nur an Weltseed und Nummer und verschieben
    /// keinen anderen Zufall.
    /// </summary>
    public static List<Liking> Draw(ulong worldSeed, int id)
    {
        var rng = SimRandom.Derive(worldSeed, 0x11C1_0000_0000_0000UL ^ (ulong)id * 0x9E37_79B9UL);
        var pool = All.Select(e => e.Id).ToList();
        var likes = new List<Liking>();
        for (int n = rng.Range(3, 5); n > 0; n--)
        {
            int k = rng.Range(0, pool.Count);
            likes.Add(new Liking(pool[k], likes.Count == 0 || rng.NextDouble() < 0.55));
            pool.RemoveAt(k);
        }
        return likes;
    }
}
