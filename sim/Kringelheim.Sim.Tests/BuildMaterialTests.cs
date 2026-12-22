using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Tests;

/// <summary>Baumaterialien: Regeln eines selbst gebauten Materials und Stimmigkeit des Katalogs (materialien.json).</summary>
public class BuildMaterialTests
{
    private static BuildMaterial NewTestMaterial() => new(
        "teststoff",
        "Teststoff",
        "holz",
        new Dictionary<string, int> { ["wall"] = 2, ["floor"] = 1 },
        new Dictionary<string, float> { ["wall"] = 0.12f },
        new MaterialSource(SourceKind.Tree));

    [Fact]
    public void TestMaterial_ErlaubtNurBauteileMitKosten_ArbeitstageFallenAufNullKommaEinsZurueck()
    {
        // Kosten nur für Wand und Boden, Arbeitstage nur für die Wand.
        var material = NewTestMaterial();
        Assert.True(material.Allows(PartKind.Wall));
        Assert.True(material.Allows(PartKind.Floor));
        Assert.False(material.Allows(PartKind.Door));
        Assert.False(material.Allows(PartKind.Roof));
        Assert.Equal(0, material.Cost(PartKind.Door));
        Assert.Equal(0.1f, material.WorkDays(PartKind.Floor));
        Assert.Equal(0.12f, material.WorkDays(PartKind.Wall));
    }

    [Fact]
    public void Katalog_IstNichtLeerUndIdsSindEindeutig()
    {
        Assert.NotEmpty(MaterialCatalog.Default);
        var ids = MaterialCatalog.Default.Select(m => m.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Katalog_JedesMaterialVerweistAufEinBekanntesGut()
    {
        foreach (var material in MaterialCatalog.Default)
            Assert.True(GoodsCatalog.Default.ContainsKey(material.Good),
                $"Material '{material.Id}' verweist auf unbekanntes Gut '{material.Good}'.");
    }

    [Fact]
    public void Katalog_MaterialMitBauteilenErlaubtWaende_ErlaubteBauteileKostenUndDauernMehrAlsNull()
    {
        foreach (var material in MaterialCatalog.Default.Where(m => m.HasParts))
        {
            Assert.True(material.Allows(PartKind.Wall), $"Material '{material.Id}' erlaubt keine Wände.");
            foreach (var part in Enum.GetValues<PartKind>().Where(material.Allows))
            {
                Assert.True(material.Cost(part) > 0, $"Material '{material.Id}': Kosten für {part} nicht positiv.");
                Assert.True(material.WorkDays(part) > 0f, $"Material '{material.Id}': Arbeitstage für {part} nicht positiv.");
            }
        }
    }

    [Fact]
    public void Katalog_JedesMaterialTaugtFuerFormen_GewichtUndGueterJeZelleMehrAlsNull()
    {
        // Feldstein und Äste haben keine Bauteile, sie sind nur für Formen da (ADR 0025).
        Assert.Contains(MaterialCatalog.Default, m => !m.HasParts);
        foreach (var material in MaterialCatalog.Default)
        {
            Assert.True(material.Weight > 0f, $"Material '{material.Id}' hat kein Gewicht.");
            Assert.True(material.PerCell > 0f, $"Material '{material.Id}' braucht keine Güter je Formzelle.");
        }
    }

    [Fact]
    public void Katalog_SchluesselSindBauteilnamen_ArbeitstageNurFuerBauteileMitKosten()
    {
        // Ein Tippfehler in der JSON würde sonst still ignoriert.
        var valid = Enum.GetNames<PartKind>().Select(n => n.ToLowerInvariant()).ToHashSet();
        foreach (var material in MaterialCatalog.Default)
        {
            foreach (var key in material.Costs.Keys)
                Assert.True(valid.Contains(key), $"Material '{material.Id}': unbekannter Kosten-Schlüssel '{key}'.");
            foreach (var key in material.Days.Keys)
            {
                Assert.True(valid.Contains(key), $"Material '{material.Id}': unbekannter Tage-Schlüssel '{key}'.");
                Assert.True(material.Costs.ContainsKey(key), $"Material '{material.Id}': Arbeitstage für '{key}' ohne Kosten.");
            }
        }
    }

    [Fact]
    public void Get_UnbekannteIdGibtNull_BekannteIdGibtDasKatalogobjekt()
    {
        Assert.Null(MaterialCatalog.Get("gibtsnicht"));
        var first = MaterialCatalog.Default[0];
        Assert.Same(first, MaterialCatalog.Get(first.Id));
    }

    [Fact]
    public void Katalog_WaermeHaltbarkeitUndBrennbarkeitLiegenZwischenNullUndEins()
    {
        foreach (var material in MaterialCatalog.Default)
        {
            Assert.InRange(material.Warmth, 0f, 1f);
            Assert.InRange(material.Durability, 0f, 1f);
            Assert.InRange(material.Fire, 0f, 1f);
        }
    }
}
