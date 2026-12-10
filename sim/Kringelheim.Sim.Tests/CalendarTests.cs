using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>Das Zeitmaß der Welt: Kalendertage und Lebenstage dürfen nicht verwechselt werden.</summary>
public class CalendarTests
{
    [Fact]
    public void StandardKalender_500TicksJeTag_15TageJeJahreszeit_60TageJeJahr()
    {
        var calendar = new Calendar();

        Assert.Equal(500, calendar.TicksPerDay);
        Assert.Equal(15, calendar.DaysPerSeason);
        Assert.Equal(60, calendar.DaysPerYear);
        Assert.Equal(30_000L, calendar.TicksPerYear);
    }

    [Fact]
    public void LifeScale_IstZehnFuenfzehntel_LifeFractionIstDayFractionMalLifeScale()
    {
        var calendar = new Calendar();

        // 10 Lebenstage je Jahreszeit bei 15 Kalendertagen
        Assert.Equal(10, Calendar.LifeDaysPerSeason);
        Assert.Equal(10f / 15f, calendar.LifeScale, 5);
        Assert.Equal(calendar.DayFraction * calendar.LifeScale, calendar.LifeFraction, 5);
        Assert.Equal(1f / 500f, calendar.DayFraction, 5);
    }

    [Fact]
    public void DateAt_TickNullIstErsterFruehlingstag()
    {
        var date = new Calendar().DateAt(0);

        Assert.Equal(0L, date.Day);
        Assert.Equal(0, date.Year);
        Assert.Equal(0, date.DayOfYear);
        Assert.Equal(Season.Spring, date.Season);
        Assert.Equal(0, date.DayOfSeason);
        Assert.Equal(0f, date.YearFraction, 5);
        Assert.True(date.IsNewDay);
    }

    [Fact]
    public void DateAt_Tag14NochFruehling_Tag15Sommer()
    {
        var calendar = new Calendar();

        // Letzter Tick von Tag 14 gehört noch zum Frühling
        var lastOfSpring = calendar.DateAt(14L * calendar.TicksPerDay + (calendar.TicksPerDay - 1));
        Assert.Equal(Season.Spring, lastOfSpring.Season);
        Assert.Equal(14, lastOfSpring.DayOfSeason);
        Assert.False(lastOfSpring.IsNewDay);

        // Erster Tick von Tag 15 ist der erste Sommertag
        var firstOfSummer = calendar.DateAt(15L * calendar.TicksPerDay);
        Assert.Equal(Season.Summer, firstOfSummer.Season);
        Assert.Equal(0, firstOfSummer.DayOfSeason);
        Assert.True(firstOfSummer.IsNewDay);
    }

    [Fact]
    public void DateAt_TagSechzigIstJahrEins()
    {
        var date = new Calendar().DateAt(60L * 500);

        Assert.Equal(60L, date.Day);
        Assert.Equal(1, date.Year);
        Assert.Equal(0, date.DayOfYear);
        Assert.Equal(Season.Spring, date.Season);
        Assert.Equal(0, date.DayOfSeason);
    }

    [Fact]
    public void TimeOfDay_MitternachtNull_Tick250Halb()
    {
        var calendar = new Calendar();

        Assert.Equal(0f, calendar.TimeOfDay(0), 5);
        Assert.Equal(0.5f, calendar.TimeOfDay(250), 5);
        // Nach einem vollen Tag beginnt die Zeit wieder bei Mitternacht
        Assert.Equal(0f, calendar.TimeOfDay(500), 5);
    }

    [Fact]
    public void EigenerKalender_100TicksJeTag_10TageJeJahreszeit_RechnetEntsprechend()
    {
        var calendar = new Calendar(100, 10);

        Assert.Equal(100, calendar.TicksPerDay);
        Assert.Equal(10, calendar.DaysPerSeason);
        Assert.Equal(40, calendar.DaysPerYear);
        Assert.Equal(4_000L, calendar.TicksPerYear);
        Assert.Equal(0.01f, calendar.DayFraction, 5);
        // Bei 10 Lebenstagen je Jahreszeit fällt der Maßstab genau auf 1
        Assert.Equal(1f, calendar.LifeScale, 5);
        Assert.Equal(calendar.DayFraction, calendar.LifeFraction, 5);

        Assert.Equal(Season.Spring, calendar.DateAt(100).Season);
        Assert.Equal(1, calendar.DateAt(100).DayOfSeason);
        Assert.Equal(Season.Summer, calendar.DateAt(10L * 100).Season);
        Assert.Equal(0, calendar.DateAt(10L * 100).DayOfSeason);

        var newYear = calendar.DateAt(40L * 100);
        Assert.Equal(1, newYear.Year);
        Assert.Equal(0, newYear.DayOfYear);
        Assert.Equal(Season.Spring, newYear.Season);
    }
}
