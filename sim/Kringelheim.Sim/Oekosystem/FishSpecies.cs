using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>Gewässerarten, in denen ein Fisch lebt (ADR 0015).</summary>
[Flags]
public enum WaterKind
{
    None = 0,
    /// <summary>Bach oder Fluss: Feld mit Abfluss über <see cref="EcologyState.StreamDischarge"/>.</summary>
    Stream = 1,
    /// <summary>Stehendes Süßwasser: Teich, See, überflutete Senke.</summary>
    Still = 2,
    /// <summary>Meer (Schicht 0).</summary>
    Sea = 4,
}

/// <summary>Nur für die Darstellung; der Kern liest diese Werte nicht.</summary>
public sealed record FishLook(string Color = "#5a6a72", float Size = 0.12f);

/// <summary>
/// Datengetriebene Fischart (ADR 0003, ADR 0015). Fische sind wie der Bewuchs ein Bestand je Feld (Dichte 0..1),
/// keine einzelnen Lebewesen. Verhalten entsteht aus den Regeln in <see cref="FishSystem"/>; eine neue Art braucht
/// nur einen Eintrag in Daten/fische.json. Raten sind pro Lebenstag.
/// </summary>
/// <remarks>MinDepth: so tief muss das Wasser mindestens sein (m). Elevation: [min, max] der relativen Höhe.
/// MinTemp: darunter wächst der Bestand nicht (er überwintert aber). Prey: Fischarten, die diese Art frisst, mit
/// Vorliebe; PreyRate ist die Fraßrate je Lebenstag, Conversion der Anteil, der zu eigenem Bestand wird.
/// CatchFloor: darunter wird nicht mehr gefischt, damit der Bestand nachwachsen kann.
/// Patchiness: 0 = jedes passende Feld trägt voll, 1 = nur einzelne Fischgründe (Rauschen über die Welt), dazwischen
/// tragen die Felder ungleich viel. Drift: so viele Felder je Jahreszeit ziehen die Fischgründe weiter (Schwärme).</remarks>
public sealed record FishSpecies(
    string Id,
    string Name,
    WaterKind[] Waters,
    float Growth,
    float Spread,
    float Mortality,
    float[] Elevation,
    float MinTemp,
    float MinDepth = 0.3f,
    float Initial = 0.3f,
    float InitialChance = 0.5f,
    Dictionary<string, float>? Prey = null,
    float PreyRate = 0f,
    float Conversion = 0.3f,
    float CatchFloor = 0.05f,
    float StrandRate = 3f,
    float Patchiness = 0f,
    float Drift = 0f,
    FishLook? Look = null)
{
    private WaterKind _kinds = WaterKind.None;

    /// <summary>Alle Gewässerarten der Art als Flags.</summary>
    public WaterKind Kinds
    {
        get
        {
            if (_kinds == WaterKind.None) foreach (var k in Waters) _kinds |= k;
            return _kinds;
        }
    }

    public bool Hunts => Prey is { Count: > 0 } && PreyRate > 0f;

    /// <summary>Höhenband der Art; Meeresfelder (Höhe ≤ 0) zählen zur Küste.</summary>
    public bool LivesAtElevation(float elevation) =>
        Math.Max(0f, elevation) >= Elevation[0] && Math.Max(0f, elevation) <= Elevation[1];
}

/// <summary>Dichte einer Fischart je Feld, 0..1.</summary>
public sealed class FishPopulation
{
    public FishPopulation(FishSpecies species, int fieldCount)
    {
        Species = species;
        Density = new float[fieldCount];
    }

    public FishSpecies Species { get; }
    public float[] Density { get; }
    /// <summary>Tragfähigkeit je Feld 0..1 (Fischgründe), aus <see cref="FishSpecies.Patchiness"/>; täglich neu.</summary>
    public float[] Capacity { get; internal set; } = Array.Empty<float>();
}

public static class FishCatalog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record FishFile(List<FishSpecies> Fish);

    public static IReadOnlyList<FishSpecies> LoadFish(string json) =>
        JsonSerializer.Deserialize<FishFile>(json, Options)?.Fish
        ?? throw new InvalidDataException("Keine Fischarten gefunden.");

    /// <summary>Der im Kern eingebettete Standardkatalog (Daten/fische.json).</summary>
    public static IReadOnlyList<FishSpecies> DefaultFish() => LoadFish(SpeciesCatalog.ReadEmbedded("fische.json"));
}
