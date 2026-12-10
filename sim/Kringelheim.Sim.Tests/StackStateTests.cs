using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Tests;

/// <summary>Prüft Stapelablegen, Stapelentnahme, Versionszähler, Summen und den Gesamtzugang.</summary>
public class StackStateTests
{
    private static readonly Good Wood = new("wood", "Holz");
    private static readonly Good Berries = new("berries", "Beeren", Nutrition: 0.3f);

    [Fact]
    public void Put_MengeNullOderNegativ_AendertNichtsUndVersionBleibt()
    {
        // Menge 0 und negative Mengen dürfen keinen Stapel und keine Versionserhöhung erzeugen.
        var state = new StackState();

        state.Put(1, Wood, 0f);
        state.Put(1, Wood, -3f);

        Assert.False(state.Any(1));
        Assert.Empty(state.On(1));
        Assert.Empty(state.All);
        Assert.Equal(0, state.Version);
    }

    [Fact]
    public void Put_ZweimalGleichesGut_AddiertAufEinenStapel()
    {
        // Dasselbe Gut auf demselben Feld wird auf einem Stapel addiert.
        var state = new StackState();

        state.Put(2, Wood, 3f);
        state.Put(2, Wood, 4f);

        Assert.True(state.Any(2));
        var stacks = state.On(2);
        Assert.Single(stacks);
        Assert.Equal(7f, stacks[0].Amount, 4);
        Assert.Equal(2, stacks[0].Field);
        Assert.Equal(Wood, stacks[0].Good);
        Assert.Equal(2, state.Version);
    }

    [Fact]
    public void Put_ZweiVerschiedeneGüterLegtZweiStapelAufDemFeldAn()
    {
        // Zwei verschiedene Güter auf einem Feld ergeben zwei getrennte Stapel.
        var state = new StackState();

        state.Put(1, Wood, 2f);
        state.Put(1, Berries, 5f);

        Assert.True(state.Any(1));
        var stacks = state.On(1);
        Assert.Equal(2, stacks.Count);
        Assert.Equal(2f, stacks.Single(s => s.Good == Wood).Amount, 4);
        Assert.Equal(5f, stacks.Single(s => s.Good == Berries).Amount, 4);
        Assert.Equal(2, state.Version);
    }

    [Fact]
    public void Take_NimmtHoechstensVorhandeneMengeUndGibtSieZurueck()
    {
        // Teilentnahme lässt Rest, Vollentnahme entfernt Stapel und leeres Feld.
        var state = new StackState();
        state.Put(3, Wood, 5f);

        Assert.Equal(2f, state.Take(3, Wood, 2f), 4);
        Assert.Equal(3f, state.On(3).Single().Amount, 4);

        Assert.Equal(3f, state.Take(3, Wood, 9f), 4);
        Assert.False(state.Any(3));
        Assert.Empty(state.On(3));
        Assert.Equal(3, state.Version);
    }

    [Fact]
    public void Take_RestUnterToleranzLaesstStapelUndFeldVerschwinden()
    {
        // Ein Rest von 0,0005 liegt unter der Schwelle 0,001 und der Stapel ist weg.
        var state = new StackState();
        state.Put(4, Berries, 1f);

        float taken = state.Take(4, Berries, 0.9995f);

        Assert.Equal(0.9995f, taken, 4);
        Assert.False(state.Any(4));
        Assert.Empty(state.On(4));
        Assert.Empty(state.All);
    }

    [Fact]
    public void Take_AufFehlendemFeldOderFehlendemGut_GibtNullUndVersionBleibt()
    {
        // Unbekanntes Feld oder unbekanntes Gut liefert 0 und erhöht die Version nicht.
        var state = new StackState();
        state.Put(5, Wood, 4f);
        int version = state.Version;

        Assert.Equal(0f, state.Take(99, Wood, 3f), 4);
        Assert.Equal(0f, state.Take(5, Berries, 3f), 4);

        Assert.Equal(version, state.Version);
        Assert.Equal(4f, state.On(5).Single().Amount, 4);
    }

    [Fact]
    public void Version_WaechstBeiJedemErfolgreichenPutUndTake()
    {
        // Jeder erfolgreiche Put und Take erhöht die Version um genau eins.
        var state = new StackState();
        Assert.Equal(0, state.Version);

        state.Put(1, Wood, 1f);
        Assert.Equal(1, state.Version);

        state.Put(1, Berries, 2f);
        Assert.Equal(2, state.Version);

        state.Take(1, Wood, 0.5f);
        Assert.Equal(3, state.Version);

        state.Take(1, Wood, 5f);
        Assert.Equal(4, state.Version);
    }

    [Fact]
    public void Total_SummiertNurGüterDieDerFilterErlaubt()
    {
        // Total zählt nur erlaubte Güter der genannten Felder; Feld 7 bleibt außen vor.
        var state = new StackState();
        state.Put(1, Wood, 3f);
        state.Put(1, Berries, 4f);
        state.Put(2, Wood, 5f);
        state.Put(7, Wood, 100f);

        Assert.Equal(8f, state.Total(new[] { 1, 2 }, g => g.Id == "wood"), 4);
        Assert.Equal(12f, state.Total(new[] { 1, 2 }, _ => true), 4);
        Assert.Equal(0f, state.Total(new[] { 1, 2 }, _ => false), 4);
    }

    [Fact]
    public void All_LiefertAlleStapelAllerFelder()
    {
        // All gibt jeden Stapel jedes Feldes zurück, mit Feld und Menge.
        var state = new StackState();
        state.Put(1, Wood, 2f);
        state.Put(1, Berries, 3f);
        state.Put(2, Wood, 4f);

        var all = state.All.ToList();

        Assert.Equal(3, all.Count);
        Assert.Equal(2f, all.Single(s => s.Field == 1 && s.Good == Wood).Amount, 4);
        Assert.Equal(3f, all.Single(s => s.Field == 1 && s.Good == Berries).Amount, 4);
        Assert.Equal(4f, all.Single(s => s.Field == 2 && s.Good == Wood).Amount, 4);
    }
}
