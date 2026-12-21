using System.Text.Json;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Ein Rezept am brennenden Feuer (M1 Schritt 5): <see cref="Input"/> wird 1:1 zu <see cref="Output"/>, je Einheit
/// <see cref="MinutesPerUnit"/> Spielminuten Flamme. Glut gart nicht.
/// </summary>
public sealed record Recipe(string Id, string Name, string Input, string Output, float MinutesPerUnit)
{
    public Good InputGood => GoodsCatalog.Get(Input);
    public Good OutputGood => GoodsCatalog.Get(Output);
    /// <summary>Einheiten je Tag bei brennendem Feuer.</summary>
    public float UnitsPerDay => 24f * 60f / MinutesPerUnit;
}

/// <summary>Alle Rezepte aus Daten/rezepte.json.</summary>
public static class RecipeCatalog
{
    private sealed record RecipeFile(List<Recipe> Recipes);

    private static IReadOnlyList<Recipe>? _default;

    public static IReadOnlyList<Recipe> Default => LazyInitializer.EnsureInitialized(ref _default, () => // threadsicher: Tests laufen parallel
        JsonSerializer.Deserialize<RecipeFile>(Oekosystem.SpeciesCatalog.ReadEmbedded("rezepte.json"), GoodsCatalog.Options)?.Recipes
        ?? throw new InvalidDataException("Keine Rezepte gefunden."))!;

    public static Recipe? Get(string id) => Default.FirstOrDefault(r => r.Id == id);
}

/// <summary>Was gerade am Feuer gart: Rezept und noch rohe Menge.</summary>
public sealed class CookJob
{
    public Recipe Recipe { get; }
    /// <summary>Noch rohe Einheiten am Feuer.</summary>
    public float Raw { get; internal set; }
    /// <summary>Schon gegarte Einheiten dieses Auftrags (liegen als Stapel am Feuer).</summary>
    public float Done { get; internal set; }

    internal CookJob(Recipe recipe) => Recipe = recipe;
}
