namespace Kringelheim.Sim.Core;

public enum Season { Spring, Summer, Autumn, Winter }

/// <summary>Zeitmaß der Welt. Das Jahr beginnt mit dem Frühling.</summary>
public sealed class Calendar
{
    public Calendar(int ticksPerDay = 20, int daysPerSeason = 10)
    {
        TicksPerDay = ticksPerDay;
        DaysPerSeason = daysPerSeason;
    }

    public int TicksPerDay { get; }
    public int DaysPerSeason { get; }
    public int DaysPerYear => DaysPerSeason * 4;
    public long TicksPerYear => (long)DaysPerYear * TicksPerDay;

    /// <summary>Länge eines Ticks in Tagen; Raten in den Systemen sind "pro Tag" angegeben.</summary>
    public float DayFraction => 1f / TicksPerDay;

    public CalendarDate DateAt(long tick)
    {
        long day = tick / TicksPerDay;
        int year = (int)(day / DaysPerYear);
        int dayOfYear = (int)(day % DaysPerYear);
        var season = (Season)(dayOfYear / DaysPerSeason);
        float yearFraction = (float)(tick % TicksPerYear) / TicksPerYear;
        return new CalendarDate(day, year, dayOfYear, season, dayOfYear % DaysPerSeason, yearFraction,
            IsNewDay: tick % TicksPerDay == 0);
    }

    /// <summary>
    /// Mittlere Temperatur zur Jahreszeit, normiert: ~0.1 tiefster Winter, ~0.9 Hochsommer.
    /// Unter <see cref="FreezingPoint"/> fällt Niederschlag als Schnee.
    /// </summary>
    public static float SeasonalTemperature(float yearFraction) =>
        0.5f + 0.4f * MathF.Sin(2 * MathF.PI * (yearFraction - 0.05f));

    public const float FreezingPoint = 0.25f;
}

public readonly record struct CalendarDate(
    long Day, int Year, int DayOfYear, Season Season, int DayOfSeason, float YearFraction, bool IsNewDay);
