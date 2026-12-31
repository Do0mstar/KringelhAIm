using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>Wind und Strömung drücken auf Gebautes.</summary>
public class SturmTests
{
    /// <summary>Laubdach auf vier eingegrabenen Pfosten, quer zum Wind aus Westen geneigt; mit Streben stützen zwei schräge Hölzer die Pfosten.</summary>
    private static List<CraftPart> Roof(float radius, bool braced = false)
    {
        var parts = new List<CraftPart>();
        int id = 1;
        foreach (float x in new[] { -0.6f, 0.6f })
        foreach (float z in new[] { -0.7f, 0.7f })
        {
            float top = x < 0 ? 0.9f : 1.6f;
            parts.Add(CraftPart.Stick(id++, new(x, -0.4f, z), new(x, top, z), radius, buried: true));
            if (braced) parts.Add(CraftPart.Stick(id++, new(x + 0.7f, -0.2f, z + 0.03f), new(x, top - 0.2f, z + 0.03f), radius, buried: true));
        }
        foreach (float x in new[] { -0.6f, 0.6f }) parts.Add(CraftPart.Stick(id++, new(x, x < 0 ? 0.95f : 1.65f, -0.8f), new(x, x < 0 ? 0.95f : 1.65f, 0.8f), 0.03f));
        for (float z = -0.7f; z <= 0.71f; z += 0.35f) parts.Add(CraftPart.Stick(id++, new(-0.7f, 0.95f, z), new(0.7f, 1.76f, z), 0.025f));
        var slope = Vector3.Normalize(new Vector3(1.4f, 0.81f, 0));
        for (float z = -0.6f; z <= 0.61f; z += 0.3f)
            for (float s = -0.6f; s <= 0.61f; s += 0.3f)
                parts.Add(new CraftPart(id++, CraftKind.Leaves, new Vector3(0, 1.4f, z) + slope * s, slope * 0.2f, new Vector3(0, 0, 0.2f), 0.02f, Array.Empty<CraftSegment>()));
        return parts;
    }

    private static (World World, int Field) Meadow()
    {
        var w = Lichtung.Create(1).World;
        int home = w.Village.StorageFields[0];
        return (w, Enumerable.Range(0, w.Terrain.FieldCount).First(f => f != home && w.Building.CanCraftOn(w, f)));
    }

    private static float Use(World w, int f, List<CraftPart> parts, float speed) =>
        BuildingState.WindStrain(w, f, parts, null, Vector3.UnitX).Values.Max() * speed * speed;

    [Fact]
    public void DickePfosten_HaltenDenSturm_DuenneNicht_UndStrebenHelfen()
    {
        var (w, f) = Meadow();
        Assert.True(Use(w, f, Roof(0.05f), 22f) < 1f);
        Assert.True(Use(w, f, Roof(0.025f), 22f) > 1f);
        Assert.True(Use(w, f, Roof(0.025f), 7f) < 1f);
        Assert.True(Use(w, f, Roof(0.025f, braced: true), 22f) < 0.7f * Use(w, f, Roof(0.025f), 22f));
    }

    [Fact]
    public void Sturm_BrichtDuenneBauten_UndSagtWarum()
    {
        foreach (var (radius, breaks) in new[] { (0.025f, true), (0.05f, false) })
        {
            var (w, f) = Meadow();
            var site = w.Building.CommitCraft(w, f, new[] { f }, Roof(radius))!;
            w.Ecology.Weather.WindDirection = 0f;
            Array.Fill(w.Ecology.Wind, 17f);
            w.Building.BreakInStorm(w);
            // Laub weht in beiden Fällen weg, Holz bricht nur beim dünnen Bau
            int Wood(IEnumerable<CraftPart> parts) => parts.Count(p => p.Kind == CraftKind.Stick);
            Assert.Equal(breaks, Wood(site.Parts) < Wood(Roof(radius)));
            if (breaks) Assert.Contains("Dem Wind nicht gewachsen", site.LastBreak!.Why);
        }
    }

    [Fact]
    public void Stroemung_BrichtDuennePfosten_BeiHochwasser_NichtBeiNiedrigem()
    {
        foreach (var (depth, breaks) in new[] { (0.3f, false), (1.1f, true) })
        {
            var (w, f) = Meadow();
            var post = new List<CraftPart> { CraftPart.Stick(1, new(0, -0.5f, 0), new(0, 1.3f, 0), 0.03f, buried: true) };
            var site = w.Building.CommitCraft(w, f, new[] { f }, post)!;
            Array.Fill(w.Ecology.Wind, 0f);
            int to = w.Terrain.NeighborIndices[f * 6];
            w.Terrain.Heights[to] = w.Terrain.Heights[f] - 1f;
            (w.Ecology.WaterDepth[f], w.Ecology.FlowTarget[f], w.Ecology.Outflow[f]) = (depth, to, 0.05f);
            w.Building.BreakInStorm(w);
            Assert.Equal(breaks, site.LastBreak != null);
        }
    }

    [Fact]
    public void Sturm_WehtLaubVomDach_UndEntlastetDiePfosten_LaubImBettBleibt()
    {
        var (w, f) = Meadow();
        var bed = SpotFinderTests.LeafBed(500, 0f, 0f);
        var site = w.Building.CommitCraft(w, f, new[] { f }, Roof(0.05f).Concat(bed).ToList())!;
        int Leaves() => site.Parts.Count(p => p.Kind == CraftKind.Leaves && p.Id < 500);
        int before = Leaves();
        w.Ecology.Weather.WindDirection = 0f;
        Array.Fill(w.Ecology.Wind, 10f);
        w.Building.BreakInStorm(w);
        Assert.Equal(before, Leaves());
        Array.Fill(w.Ecology.Wind, 12f);
        w.Building.BreakInStorm(w);
        Assert.Equal(before - BuildingState.LeavesPerHour, Leaves());
        Assert.Contains("Laub weggeweht", site.LastBreak!.Why);
        for (int i = 0; i < 5; i++) w.Building.BreakInStorm(w);
        Assert.Equal(0, Leaves());
        Assert.Equal(bed.Count, site.Parts.Count(p => p.Id >= 500));
        Assert.Equal(Roof(0.05f).Count(p => p.Kind == CraftKind.Stick), site.Parts.Count(p => p.Kind == CraftKind.Stick));
    }
}
