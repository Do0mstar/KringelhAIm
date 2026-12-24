namespace Kringelheim.Sim.Dorf;

/// <summary>Wie ein Gespräch ausgeht (Plan Beziehungen, 3.5).</summary>
public enum TalkOutcome { Open, Good, Chat, Awkward }

/// <summary>
/// Ein laufendes Gespräch zwischen zwei Förmlingen; beide halten dasselbe Objekt. <see cref="Topic"/> ist eine Vorliebe aus
/// <c>vorlieben.json</c> oder null, dann geht es um <see cref="About"/>.
/// </summary>
public sealed class Talk
{
    /// <summary>So lange (Ticks) redet einer, dann der andere.</summary>
    public const int Turn = 5;

    public required int Asker { get; init; }
    public required int Asked { get; init; }
    public required string? Topic { get; init; }
    /// <summary>Nummer dessen, über den sie reden, sonst -1.</summary>
    public required int About { get; init; }
    /// <summary>Hat der Fragende den Dritten eher gern (sonst: ärgert er sich über ihn)?</summary>
    public bool Fondly { get; init; }
    public required long Start { get; init; }
    public required long Until { get; init; }
    public TalkOutcome Outcome { get; internal set; }

    public int Partner(int who) => who == Asker ? Asked : Asker;
    /// <summary>Wer gerade spricht: Der Fragende fängt an.</summary>
    public int Speaker(long tick) => (tick - Start) / Turn % 2 == 0 ? Asker : Asked;
}
