namespace Kringelheim.Sim.Core;

public enum Season { Spring, Summer, Autumn, Winter }

/// <summary>
/// Zeitmaß der Welt. Das Jahr beginnt mit dem Frühling, ein Tag um Mitternacht.
/// Standard: 500 Ticks je Tag, 15 Tage je Jahreszeit. Im Spiel dauert ein Tag bei Tempo x1 etwa 4 Minuten
/// (rund 2 Ticks/s), ein Jahr also etwa 4 Stunden (Wunsch Adrian, 06.12.2026).
/// </summary>
public sealed class Calendar
{
    public Calendar(int ticksPerDay = 500, int daysPerSeason = 15)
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

    /// <summary>
    /// Bezugslänge der Lebensuhr: So viele Tage hatte eine Jahreszeit, als Wachstum, Alter und Fortpflanzung
    /// eingestellt wurden. Ein Jahr hat immer 4 × 10 = 40 Lebenstage.
    /// </summary>
    public const int LifeDaysPerSeason = 10;

    /// <summary>
    /// Lebenstage je Kalendertag. Was im Jahreszeiten-Takt läuft (Pflanzenwachstum, Alter, Tragzeit, Reife),
    /// rechnet in Lebenstagen; Tagesbedürfnisse (Hunger, Durst, Schlaf, Arbeit) in Kalendertagen.
    /// So bleibt das Gleichgewicht erhalten, wenn die Jahreszeiten länger oder kürzer werden.
    /// </summary>
    public float LifeScale => (float)LifeDaysPerSeason / DaysPerSeason;

    /// <summary>Länge eines Ticks in Lebenstagen.</summary>
    public float LifeFraction => DayFraction * LifeScale;

    /// <summary>Tageszeit 0..1, 0 = Mitternacht, 0.5 = Mittag.</summary>
    public float TimeOfDay(long tick) => (float)(tick % TicksPerDay) / TicksPerDay;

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
        0.5f + 0.4f * MathF.Sin(2 * MathF.PI * (yearFraction - 0.1f));

    public const float FreezingPoint = 0.25f;
}

public readonly record struct CalendarDate(
    long Day, int Year, int DayOfYear, Season Season, int DayOfSeason, float YearFraction, bool IsNewDay);
