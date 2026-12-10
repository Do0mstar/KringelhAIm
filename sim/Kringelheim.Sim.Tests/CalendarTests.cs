using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>Zeitmaß der Welt: Kalendertage vs. Lebenstage, Jahreszeiten-, Jahreswechsel und Tageszeit.</summary>
public class CalendarTests
{
    [Fact]
    public void Standard_KalenderWerte()
    {
        var calendar = new Calendar();
        Assert.Equal(500, calendar.TicksPerDay);
        Assert.Equal(15, calendar.DaysPerSeason);
        Assert.Equal(60, calendar.DaysPerYear);
        Assert.Equal(30_000L, calendar.TicksPerYear);
    }

    [Fact]
    public void Standard_Lebensskala()
    {
        // Lebenstage je Kalendertag: Die Bezugsjahreszeit hatte 10 Tage, der Standardkalender 15.
        var calendar = new Calendar();
        Assert.Equal(10f / 15f, calendar.LifeScale);
        Assert.Equal(calendar.DayFraction * calendar.LifeScale, calendar.LifeFraction);
    }

    [Fact]
    public void DateAt_Tick0IstNeuerTagImFruehling()
    {
        var calendar = new Calendar();
        var date = calendar.DateAt(0);
        Assert.Equal(0, date.Year);
        Assert.Equal(Season.Spring, date.Season);
        Assert.Equal(0, date.DayOfSeason);
        Assert.True(date.IsNewDay);
    }

    [Fact]
    public void DateAt_JahreszeitUndJahreswechsel()
    {
        var calendar = new Calendar();
        // Letzter Tick von Tag 14: noch Frühling.
        var lastSpringDate = calendar.DateAt(14 * calendar.TicksPerDay + (calendar.TicksPerDay - 1));
        Assert.Equal(Season.Spring, lastSpringDate.Season);
        Assert.Equal(14, lastSpringDate.DayOfSeason);
        // Erster Tick von Tag 15: Sommer.
        var firstSummerDate = calendar.DateAt(15 * calendar.TicksPerDay);
        Assert.Equal(Season.Summer, firstSummerDate.Season);
        Assert.Equal(0, firstSummerDate.DayOfSeason);
        // Tag 60 = Jahr 1, Frühling.
        var newYearDate = calendar.DateAt(60 * calendar.TicksPerDay);
        Assert.Equal(1, newYearDate.Year);
        Assert.Equal(Season.Spring, newYearDate.Season);
        Assert.Equal(0, newYearDate.DayOfYear);
        Assert.True(newYearDate.IsNewDay);
    }

    [Fact]
    public void TimeOfDay_MitternachtUndMitte()
    {
        var calendar = new Calendar();
        Assert.Equal(0f, calendar.TimeOfDay(0));
        Assert.Equal(0f, calendar.TimeOfDay(500));
        Assert.Equal(0.5f, calendar.TimeOfDay(250));
    }

    [Fact]
    public void AndereKalenderwerte_RechnenEntsprechend()
    {
        // 100 Ticks je Tag, 10 Tage je Jahreszeit: 40 Tage = 4000 Ticks pro Jahr.
        var calendar = new Calendar(100, 10);
        Assert.Equal(100, calendar.TicksPerDay);
        Assert.Equal(10, calendar.DaysPerSeason);
        Assert.Equal(40, calendar.DaysPerYear);
        Assert.Equal(4_000L, calendar.TicksPerYear);
        Assert.Equal(1f, calendar.LifeScale); // 10 Lebenstage = 10 Kalendertage je Jahreszeit.
        Assert.Equal(0.5f, calendar.TimeOfDay(50));
        var autumnDate = calendar.DateAt(2_000); // Tag 20: erster Tag des dritten Jahreszeit.
        Assert.Equal(Season.Autumn, autumnDate.Season);
        Assert.Equal(0, autumnDate.DayOfSeason);
        Assert.True(autumnDate.IsNewDay);
    }
}