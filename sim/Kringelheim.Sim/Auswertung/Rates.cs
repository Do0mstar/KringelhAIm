namespace Kringelheim.Sim.Auswertung;

/// <summary>
/// Raten statt absoluter Zahlen: Absolute Geburten und Tode hängen vom Bestand ab (mehr Tiere, mehr Tote). Bezugsgröße
/// sind Tiertage, die Summe der täglichen Bestände; eine Rate ist dann "je 1.000 Tiertage".
/// </summary>
public static class Rates
{
    /// <summary>Anzahl je 1.000 Tiertage, oder null, wenn es keine Tiertage gab.</summary>
    public static double? PerThousand(double count, double animalDays) => animalDays > 0 ? count * 1000 / animalDays : null;

    /// <summary>Tag seit Start (1 = erster Tag) als Jahr und Tag im Jahr, beide ab 1.</summary>
    public static (int Year, int Day) YearAndDay(int day, int daysPerYear) => ((day - 1) / daysPerYear + 1, (day - 1) % daysPerYear + 1);
}

/// <summary>
/// Aussterben einer Art aus den täglichen Zählungen: erstes Mal auf 0, letztes Mal auf 0 und wie oft sie danach wieder
/// auftauchte (durch Zuwanderung). Endgültig ausgestorben ist sie, wenn sie am Ende bei 0 steht.
/// </summary>
public sealed class ExtinctionTracker
{
    private int _last;

    public ExtinctionTracker(int start) => _last = start;

    /// <summary>Tag des ersten Falls auf 0.</summary>
    public int? FirstDay { get; private set; }
    /// <summary>Tag des letzten Falls auf 0.</summary>
    public int? LastDropDay { get; private set; }
    /// <summary>Wie oft der Bestand auf 0 fiel.</summary>
    public int Drops { get; private set; }
    /// <summary>Wie oft die Art nach einem Aussterben wieder auftauchte.</summary>
    public int Reappearances { get; private set; }
    /// <summary>Tag, ab dem die Art bis zum Ende fehlt, oder null, wenn sie am Ende lebt (oder nie da war).</summary>
    public int? FinalDay => _last == 0 ? LastDropDay : null;

    /// <summary>Zählung eines Tages (Tag seit Start, ab 1).</summary>
    public void Count(int day, int count)
    {
        if (count == 0 && _last > 0)
        {
            Drops++;
            FirstDay ??= day;
            LastDropDay = day;
        }
        else if (count > 0 && _last == 0 && Drops > 0) Reappearances++;
        _last = count;
    }
}
