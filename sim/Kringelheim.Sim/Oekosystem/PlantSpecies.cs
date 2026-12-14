using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>Bodendecker konkurrieren um den Boden, Gehölze um den Platz darüber und beschatten den Boden.</summary>
public enum Stratum { Ground, Canopy }

public enum SpreadMode { Diffuse, Seed }

/// <summary>Wie sich eine Art ausbreitet. Diffuse: wächst von Nachbarn herein. Seed: reife Pflanzen säen einzeln aus.</summary>
public sealed record SpreadRule(SpreadMode Mode, float Rate = 0, float Maturity = 0.5f, float Chance = 0);

/// <summary>Nur für die Darstellung; der Kern liest diese Werte nicht.</summary>
public sealed record PlantLook(string Color = "#7fb05a", string? AutumnColor = null, string? Shape = null);

/// <summary>
/// Datengetriebene Pflanzenart. Verhalten entsteht aus den allgemeinen Regeln in
/// <see cref="VegetationSystem"/>; eine neue Art braucht nur einen neuen Eintrag in Daten/pflanzen.json.
/// </summary>
/// <remarks>Height: Wuchshöhe ausgewachsen in m (Rauigkeit und Windschatten, ADR 0011).
/// GrazeFloor: bis zu dieser Dichte können Tiere fressen; darunter bleibt die Pflanze stehen (Stamm, Wurzeln).
/// BrowseLoss: so viel Dichte verliert die Pflanze je gefressener Menge. Gras wird ganz abgefressen (1), Gehölze
/// geben Knospen, Früchte und Nüsse her und verlieren dabei nur einen Teil ihres Bestands.</remarks>
public sealed record PlantSpecies(
    string Id,
    string Name,
    Stratum Stratum,
    float Growth,
    SpreadRule Spread,
    float[] Moisture,
    float MinTemp,
    float FrostDieback,
    float Mortality,
    float[] Elevation,
    float WaterUse,
    float Shade,
    float ShadeTolerance,
    float Initial = 0,
    float InitialChance = 0,
    float FloodTolerance = EcologyState.FloodDepth,
    float GrazeFloor = 0.05f,
    PlantLook? Look = null,
    float Height = 0.5f,
    float BrowseLoss = 1f)
{
    /// <summary>Eignung der Feuchte, 0..1: Dreieck über [min, optimum, max].</summary>
    public bool LivesAt(int layer, float elevation) =>
        layer > 0 && elevation >= Elevation[0] && elevation <= Elevation[1];

    public float MoistureFit(float m)
    {
        float lo = Moisture[0], opt = Moisture[1], hi = Moisture[2];
        if (m <= lo || m > hi) return m > hi && hi >= 1f ? 1f : 0f;
        return m <= opt ? (m - lo) / Math.Max(1e-4f, opt - lo) : 1f - 0.7f * (m - opt) / Math.Max(1e-4f, hi - opt);
    }
}

public static class SpeciesCatalog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record PlantFile(List<PlantSpecies> Plants);

    public static IReadOnlyList<PlantSpecies> LoadPlants(string json) =>
        JsonSerializer.Deserialize<PlantFile>(json, Options)?.Plants
        ?? throw new InvalidDataException("Keine Pflanzenarten gefunden.");

    /// <summary>Der im Kern eingebettete Standardkatalog (Daten/pflanzen.json).</summary>
    public static IReadOnlyList<PlantSpecies> DefaultPlants() => LoadPlants(ReadEmbedded("pflanzen.json"));

    /// <summary>Kurze SHA-256-Prüfsumme einer Datendatei (z. B. tiere.json), unabhängig von Zeilenenden; zeigt Datenänderungen zwischen Messungen.</summary>
    public static string DataHash(string file) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes(ReadEmbedded(file).Replace("\r\n", "\n"))))[..12].ToLowerInvariant();

    internal static string ReadEmbedded(string file)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Kringelheim.Daten.{file}")
            ?? throw new FileNotFoundException(file);
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}
