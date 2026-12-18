using System.Text.Json;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Dorf;

/// <summary>Was ein Förmling von einer Pflanzenart erntet: welches Gut und wie viele Einheiten je Dichte.</summary>
public sealed record HarvestRule(string Good, float PerDensity);

/// <summary>Womit die Förmlinge ankommen.</summary>
public sealed record ArrivalData(int Foermlinge, Dictionary<string, float> Stacks);

/// <summary>Daten der Förmlinge aus Daten/foermlinge.json.</summary>
public sealed record VillagerData(
    CreatureSpecies Species,
    string[] Names,
    Dictionary<string, HarvestRule> Harvest,
    ArrivalData Arrival)
{
    public static VillagerData Load(string json)
    {
        var data = JsonSerializer.Deserialize<VillagerData>(json, GoodsCatalog.Options) ?? throw new InvalidDataException("Keine Förmling-Daten.");
        data.Species.Memory?.Validate(data.Species.Id);
        return data;
    }

    public static VillagerData Default() => Load(Oekosystem.SpeciesCatalog.ReadEmbedded("foermlinge.json"));
}
