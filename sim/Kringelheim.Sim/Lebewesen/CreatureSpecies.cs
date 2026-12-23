using System.Text.Json;
using System.Text.Json.Serialization;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Lebewesen;

public enum ActivityTime { Day, Night, Dusk, Always }

/// <summary>
/// Jagdweise (ADR 0022): Ansitz (lautlos, rennt erst ganz nah), Pirsch (geht heran, rennt erst ganz nah) oder Hetze
/// (schleicht kurz an, rennt schon von weiter her).
/// </summary>
public enum HuntStyle { Chase, Stalk, Ambush }

/// <summary>
/// Nahrung einer Art: Pflanzenarten mit Vorliebe, Fischarten mit Vorliebe (ADR 0015) und/oder gejagte Tierarten.
/// Fische frisst ein Tier im eigenen Feld oder vom Ufer aus in einem Nachbarfeld.
/// </summary>
public sealed record Diet(
    Dictionary<string, float>? Plants = null,
    string[]? Prey = null,
    float EatRate = 1f,     // Bewuchs- oder Fisch-Dichte je Tag beim Fressen
    float Nutrition = 1f,   // Hungerabbau je gefressener Dichte
    Dictionary<string, float>? Fish = null)
{
    public bool EatsPlants => Plants is { Count: > 0 };
    public bool EatsFish => Fish is { Count: > 0 };
    /// <summary>Frisst Bestand je Feld (Bewuchs oder Fische), statt nur zu jagen.</summary>
    public bool Grazes => EatsPlants || EatsFish;
    public bool Hunts => Prey is { Length: > 0 };
}

/// <summary>Nur für die Darstellung; der Kern liest diese Werte nicht.</summary>
public sealed record CreatureLook(string Color = "#888888", float Size = 0.2f, string? Shape = null);

/// <summary>
/// Datengetriebene Tierart (ADR 0003). Verhalten entsteht aus den allgemeinen Regeln des
/// Lebewesen-Modells (ADR 0006/0007); die Art ändert nur Werte und Gewichte.
/// Zeiten in Tagen, Raten pro Tag.
/// </summary>
public sealed record CreatureSpecies(
    string Id,
    string Name,
    Diet Diet,
    float[] Elevation,
    ActivityTime Activity,
    int StepTicks,
    float Sight,
    float HungerRate,
    float ThirstRate,
    float TirednessRate,
    float ColdTolerance,
    float MaxAge,
    float Maturity,
    float Gestation,
    int[] Litter,
    Season[] BreedingSeasons,
    float PreyNutrition = 0.5f,
    int Start = 0,
    float HuntSkill = 0.5f,
    bool Swims = false,
    bool Marks = false, // setzt Reviermarken am Boden (ADR 0022)
    bool Flies = false, // Fliegen (ADR 0022): über Wasser, Steilstufen, Häuser und Wände; landet auf Wasser nur, wenn es auch schwimmt
    bool Livestock = false, // lässt sich fangen und im Gehege halten (ADR 0026)
    int Territory = 8,
    float ReserveDays = 5f,
    bool UnderSnow = false, // lebt im Winter in Gängen unter der Schneedecke und ist dort vor Jägern geschützt
    float SightAngle = 360f,
    float Hearing = 0f,
    float Smell = 0f,
    MemoryCapacity? Memory = null,
    HuntStyle HuntStyle = HuntStyle.Chase,
    float? HuntRecovery = null, // Tage Pause nach einem Fehlgriff; fehlt er, gilt CreatureSystem.HuntRecovery
    Dictionary<string, float>? Weights = null,
    CreatureLook? Look = null)
{
    // Sinne (Phase 2, ADR 0018): Sight = Sichtweite in Feldern bei Tag ohne Deckung, SightAngle = Breite des Sichtkegels in
    // Grad, Hearing = so weit hört die Art ein rennendes Tier, Smell = Riechweite (Geruchsfeld, ADR 0021).

    public bool LivesAt(float elevation) => elevation >= Elevation[0] && elevation <= Elevation[1];

    /// <summary>Gewicht einer Handlung für diese Art (Standard 1).</summary>
    public float Weight(ActionKind a) => Weights != null && Weights.TryGetValue(a.ToString(), out var w) ? w : 1f;

    /// <summary>0..1: wie wach die Art zur Tageszeit ist.</summary>
    public float Wakefulness(float timeOfDay)
    {
        float sun = MathF.Sin((timeOfDay - 0.25f) * 2 * MathF.PI); // 1 Mittag, -1 Mitternacht
        return Activity switch
        {
            ActivityTime.Day => Math.Clamp(0.5f + sun, 0f, 1f),
            ActivityTime.Night => Math.Clamp(0.5f - sun, 0f, 1f),
            ActivityTime.Dusk => Math.Clamp(1.2f - MathF.Abs(sun) * 1.4f, 0f, 1f) * 0.7f + 0.3f,
            _ => 1f,
        };
    }
}

public static class CreatureCatalog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record AnimalFile(List<CreatureSpecies> Animals);

    public static IReadOnlyList<CreatureSpecies> LoadAnimals(string json)
    {
        var animals = JsonSerializer.Deserialize<AnimalFile>(json, Options)?.Animals
            ?? throw new InvalidDataException("Keine Tierarten gefunden.");
        foreach (var a in animals)
        {
            a.Memory?.Validate(a.Id);
            if (a.HuntRecovery is < 0f or > 1f)
                throw new InvalidDataException($"{a.Id}: huntRecovery = {a.HuntRecovery} liegt außerhalb von 0 bis 1 (Tage)");
        }
        return animals;
    }

    public static IReadOnlyList<CreatureSpecies> DefaultAnimals() =>
        LoadAnimals(Oekosystem.SpeciesCatalog.ReadEmbedded("tiere.json"));
}
