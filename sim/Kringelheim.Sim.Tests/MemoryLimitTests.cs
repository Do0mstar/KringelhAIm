using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Grenzen des Ortsgedächtnisses (Adrians Review zu PR 28): Die Wahrnehmung hatte feste Grenzen (64 Orte, 16 Trinkstellen).
/// Jetzt wachsen ihre Puffer mit dem Gedächtnis; die Artdaten werden beim Laden geprüft.
/// </summary>
public class MemoryLimitTests
{
    private const int Middle = Teststand.Size / 2;
    private static int Field(int col, int row) => row * Teststand.Size + col;

    /// <summary>
    /// 100 gemerkte Orte: 80 Futterorte weit weg, dahinter 20 trockene Trinkstellen rund um die Ente (also jenseits der
    /// alten Grenzen: Index 80–99, mehr als 16 Trinkstellen). Sie sieht alle und vergisst alle; die Futterorte bleiben.
    /// </summary>
    [Fact]
    public void GrossesGedaechtnis_AlleTrockenenTrinkstellenInSicht_WerdenVergessen()
    {
        var (sim, duck) = Teststand.Create(new("Gedächtnis", "ente", Season.Summer, Density: 0f, Hunger: 0f), 1);
        var w = sim.World;
        var t = w.Terrain;
        Array.Fill(w.Ecology.Moisture, 0f);
        Array.Fill(w.Ecology.WaterDepth, 0f);
        foreach (var pl in w.Ecology.Plants) Array.Clear(pl.Density);
        w.FixedTimeOfDay = 0.5f;
        duck.Senses = Senses.Of(duck.Species) with { SightAngle = 360f };
        duck.Capacity = new MemoryCapacity(Water: 32, Food: 32, Hunt: 0, Danger: 2);
        duck.Field = duck.PreviousField = Field(Middle, Middle);

        for (int k = 0; k < 80; k++)
            duck.Places.Add(new Place(PlaceKind.Food, Field(k % 40 + 2, 1 + k / 40), 0, 1f, 1f));
        var here = t.CoordOf(duck.Field);
        var near = Enumerable.Range(0, t.FieldCount)
            .Where(i => i != duck.Field && t.CoordOf(i).DistanceTo(here) <= 3)
            .OrderBy(i => t.CoordOf(i).DistanceTo(here)).ThenBy(i => i).Take(20).ToList();
        foreach (int f in near)
        {
            Assert.False(sim.Creatures!.CanDrinkAt(w, f));
            duck.Places.Add(new Place(PlaceKind.Water, f, 0, 1f, 1f));
        }
        Assert.Equal(100, duck.Places.Count);

        var p = sim.Creatures!.Perceive(w, duck, w.TimeOfDay);
        Assert.NotNull(p.SeenPlaces);
        for (int k = 80; k < 100; k++) Assert.True(p.SeenPlaces![k], $"Trinkstelle {k - 80} in Sicht");

        duck.DecisionCooldown = 0;
        sim.Step();
        Assert.DoesNotContain(duck.Memory, x => x.Kind == PlaceKind.Water);
        Assert.Equal(80, duck.Memory.Count(x => x.Kind == PlaceKind.Food));
    }

    [Theory]
    [InlineData("\"water\": 4", "\"water\": 33", "memory.water = 33")]
    [InlineData("\"danger\": 2", "\"danger\": -1", "memory.danger = -1")]
    public void Artdaten_GedaechtnisAusserhalbDerGrenzen_KlareFehlermeldung(string from, string to, string message)
    {
        string json = SpeciesCatalog.ReadEmbedded("tiere.json");
        int i = json.IndexOf(from, StringComparison.Ordinal);
        Assert.True(i >= 0);
        json = json[..i] + to + json[(i + from.Length)..];
        var e = Assert.Throws<InvalidDataException>(() => CreatureCatalog.LoadAnimals(json));
        Assert.Contains(message, e.Message);
        Assert.Contains($"0 bis {MemoryCapacity.MaxPerKind}", e.Message);
    }

    [Fact]
    public void Artdaten_HeutigeWerte_SindGueltig()
    {
        Assert.NotEmpty(CreatureCatalog.DefaultAnimals());
        Assert.NotNull(Kringelheim.Sim.Dorf.VillagerData.Default().Species.Memory);
    }
}
