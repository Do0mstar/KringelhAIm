using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Reviermarken (ADR 0022): markieren, zerfallen, fremde Marken meiden.</summary>
public class TerritoryMarkTests
{
    [Fact]
    public void Fuchs_Markiert_AlleZweiStunden()
    {
        var (sim, fox, _) = HuntStyleTests.Pair("fuchs", "feldhase", distance: 6);
        var w = sim.World;
        var scent = w.Scent;
        int k = scent.MarkChannelOf(fox.Species);
        Assert.True(k >= 0);
        Assert.Equal(-1, scent.MarkChannelOf(CreatureCatalog.DefaultAnimals().First(a => a.Id == "eule"))); // Kauz ruft statt zu markieren
        float total = 0;
        long hours6 = w.Calendar.TicksPerDay / 4;
        for (long i = 0; i < hours6; i++)
        {
            fox.Tiredness = 0f; fox.Hunger = 0.1f; fox.Thirst = 0.1f;
            sim.Creatures!.Tick(w); w.Tick++;
        }
        for (int f = 0; f < w.Terrain.FieldCount; f++) total += scent.MarkAt(f, k);
        Assert.InRange(total, 3f, 6f); // in 6 Stunden 3 bis 4 Marken (ohne Orte ist das Revierzentrum hier, kein Rand)
    }

    [Fact]
    public void Marken_Zerfallen_MitHalbwertszeitDreiTagen()
    {
        var (sim, fox, _) = HuntStyleTests.Pair("fuchs", "feldhase");
        var w = sim.World;
        var scent = w.Scent;
        int k = scent.MarkChannelOf(fox.Species);
        scent.EmitMark(fox.Field, k, 1f);
        var sys = new ScentSystem();
        w.Ecology.Weather.Precipitation = 0f;
        long day = w.Calendar.TicksPerDay;
        sys.Update(w, (int)(3 * day));
        Assert.Equal(0.5f, scent.MarkAt(fox.Field, k), 2);
    }

    [Fact]
    public void FremdeMarke_WirdGerochen_EigeneNicht()
    {
        var (sim, fox, hare) = HuntStyleTests.Pair("fuchs", "feldhase", distance: 6);
        var w = sim.World;
        w.Creatures.All.Remove(hare); w.Creatures.RebuildIndex();
        var t = w.Terrain;
        int k = w.Scent.MarkChannelOf(fox.Species);
        int j = t.NeighborIndices[fox.Field * 6 + 2];
        // weit weg vom Revierzentrum: ein gemerkter Ort 12 Felder entfernt
        int far = Enumerable.Range(0, t.FieldCount).First(i => t.CoordOf(i).DistanceTo(t.CoordOf(fox.Field)) == 12);
        fox.Places.Add(new Place(PlaceKind.Water, far, w.Tick, 1f, 1f));
        w.Scent.EmitMark(j, k, 2f);
        var p = sim.Creatures!.Perceive(w, fox, 0f);
        Assert.Equal(j, p.ForeignMarkField);
        // eigene Marke (beim Revierzentrum) zählt nicht
        fox.Places.Clear();
        Assert.Equal(-1, sim.Creatures.Perceive(w, fox, 0f).ForeignMarkField);
    }
}
