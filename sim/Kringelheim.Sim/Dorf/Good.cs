using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kringelheim.Sim.Dorf;

/// <summary>Nur für die Darstellung; der Kern liest diese Werte nicht.</summary>
public sealed record GoodLook(string Color = "#888888");

/// <summary>Ein Gut, das als Stapel in der Welt liegt (ADR 0009), etwa Beeren, Holz oder Stein.</summary>
/// <param name="Source">Wo Förmlinge das Gut für ein Sammelziel (<see cref="GatherGoal"/>) in der Natur sammeln, sonst null.</param>
public sealed record Good(string Id, string Name, float Nutrition = 0f, int Carry = 5, GoodLook? Look = null, Bauen.MaterialSource? Source = null, bool Cooked = false)
{
    public bool IsFood => Nutrition > 0f;
}

public static class GoodsCatalog
{
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record GoodsFile(List<Good> Goods);

    private static IReadOnlyDictionary<string, Good>? _default;

    /// <summary>Alle Güter aus Daten/gueter.json.</summary>
    public static IReadOnlyDictionary<string, Good> Default => LazyInitializer.EnsureInitialized(ref _default, () => // threadsicher: Tests laufen parallel
        (JsonSerializer.Deserialize<GoodsFile>(Oekosystem.SpeciesCatalog.ReadEmbedded("gueter.json"), Options)?.Goods
         ?? throw new InvalidDataException("Keine Güter gefunden.")).ToDictionary(g => g.Id))!;

    private static readonly Dictionary<string, Good> Seeds = new();

    /// <summary>Saatgut einer Pflanzenart: Samen oder Ableger, die Förmlinge sammeln, um sie auf einem Acker zu säen.</summary>
    public static Good SeedOf(Oekosystem.PlantSpecies plant)
    {
        lock (Seeds)
        {
            if (!Seeds.TryGetValue(plant.Id, out var g))
                Seeds[plant.Id] = g = new Good("saat_" + plant.Id, "Saatgut " + plant.Name, 0f, 20, new GoodLook(plant.Look?.Color ?? "#8a8a5a"));
            return g;
        }
    }

    public static Good Get(string id) => Default.TryGetValue(id, out var g) ? g : throw new KeyNotFoundException($"Unbekanntes Gut '{id}'.");
}
