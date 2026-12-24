using System.Collections.Generic;
using System.Linq;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Game.Ui;

/// <summary>
/// Der Beziehungsstern in Worten (ADR 0029: keine Zahlen außerhalb der Entwickleransicht). Bewusst ohne Godot, damit die
/// Tests in Kringelheim.Game.Tests die Sätze prüfen können. Unbekanntes heißt unbekannt und nie „nichts“.
/// </summary>
public static class BondWords
{
    public static string NameOf(Feeling f) => f switch
    {
        Feeling.Romance => "Romantik", Feeling.Affection => "Zuneigung", Feeling.Trust => "Vertrauen",
        Feeling.Attachment => "Verbundenheit", Feeling.Care => "Fürsorge", _ => "Respekt",
    };

    /// <summary>Reihenfolge der Sätze: das Auffälligste zuerst.</summary>
    private static readonly Feeling[] Order = { Feeling.Romance, Feeling.Affection, Feeling.Trust, Feeling.Attachment, Feeling.Care, Feeling.Respect };

    /// <summary>Was die eigene Figur für <paramref name="name"/> empfindet, nur Bemerkenswertes; null = nichts Besonderes.</summary>
    public static string? Own(Feeling f, float v, string name) => f switch
    {
        Feeling.Romance => v >= 60 ? $"Du bist in {name} verliebt." : v >= 25 ? $"{name} geht dir nicht aus dem Kopf." : null,
        Feeling.Affection => v >= 80 ? $"Du bist am liebsten mit {name} zusammen." : v >= 55 ? $"Du magst {name}." : v >= 28 ? $"Du findest {name} ganz nett."
            : v < 14 ? $"Du gehst {name} lieber aus dem Weg." : null,
        Feeling.Trust => v >= 75 ? $"Auf {name} ist Verlass." : v >= 45 ? $"{name} hält meistens Wort." : v < 20 ? $"Auf {name}s Wort gibst du nicht viel." : null,
        Feeling.Attachment => v >= 80 ? $"{name} gehört zu deinem Leben." : v >= 45 ? "Ihr habt schon viel zusammen erlebt." : v >= 15 ? "Ihr kennt euch schon eine Weile." : null,
        Feeling.Care => v >= 75 ? $"Du würdest viel tun, damit es {name} gut geht." : v >= 35 ? $"Dir ist wichtig, wie es {name} geht." : null,
        _ => v >= 80 ? $"Du hältst viel von {name}s Können." : v >= 50 ? $"Du traust {name} einiges zu." : v < 25 ? $"Manches machst du lieber selbst als {name}." : null,
    };

    /// <summary>Wie <paramref name="name"/> die eigene Figur vermutlich sieht.</summary>
    public static string? Supposed(Feeling f, float v, string name) => f switch
    {
        Feeling.Romance => v >= 60 ? $"{name} ist wohl in dich verliebt." : v >= 25 ? $"{name} sucht Momente zu zweit." : null,
        Feeling.Affection => v >= 80 ? $"{name} sucht oft deine Nähe." : v >= 55 ? $"{name} mag dich." : v >= 28 ? $"{name} findet dich wohl ganz nett."
            : v < 14 ? $"{name} geht dir eher aus dem Weg." : null,
        Feeling.Trust => v >= 75 ? $"{name} verlässt sich auf dein Wort." : v >= 45 ? $"{name} glaubt dir meistens." : v < 20 ? $"{name} gibt nicht mehr viel auf dein Wort." : null,
        Feeling.Attachment => v >= 80 ? $"Du gehörst zu {name}s Leben." : v >= 45 ? "Ihr habt schon viel zusammen erlebt." : v >= 15 ? "Ihr kennt euch schon eine Weile." : null,
        Feeling.Care => v >= 75 ? $"{name} würde viel tun, damit es dir gut geht." : v >= 35 ? $"{name} achtet darauf, wie es dir geht." : null,
        _ => v >= 80 ? $"{name} hält viel von deinem Können." : v >= 50 ? $"{name} traut dir einiges zu." : v < 25 ? $"{name} macht manches lieber selbst." : null,
    };

    /// <summary>Kurze Sätze zu einer Beziehung, das Wichtigste zuerst: höchstens vier, dazu Groll und Unbekanntes.</summary>
    public static List<string> Sentences(Bond? bond, string name, bool supposed, long tick, Calendar cal)
    {
        var lines = new List<string>();
        if (bond == null) return new() { supposed ? $"Du weißt noch nicht, wie {name} dich sieht." : $"Du hast mit {name} noch nichts Besonderes erlebt." };
        foreach (var f in Order.Where(bond.Knows).OrderByDescending(f => System.MathF.Abs(bond.Of(f, tick, cal) - EncounterCatalog.Default.Start.Of(f))))
            if (lines.Count < 4 && (supposed ? Supposed(f, bond.Of(f, tick, cal), name) : Own(f, bond.Of(f, tick, cal), name)) is { } text) lines.Add(text);
        if (bond.GrudgeAt(tick, cal) is { } g)
            lines.Insert(0, supposed ? $"{name} ist vermutlich sauer auf dich: {TitleOf(g.Cause)}." : $"Du bist sauer auf {name}: {TitleOf(g.Cause)}.");
        if (lines.Count == 0) lines.Add(supposed ? $"{name} scheint noch keine feste Meinung von dir zu haben." : $"Du kennst {name} noch kaum.");
        if (supposed && Order.Any(f => !bond.Knows(f)))
            lines.Add("Noch unbekannt: " + string.Join(", ", Order.Where(f => !bond.Knows(f)).Select(NameOf)) + ".");
        return lines;
    }

    /// <summary>Eine Zeile für die Liste: der Anlass, der gerade am meisten nachwirkt, und wie lange er her ist.</summary>
    public static string Reason(Bond bond, long tick, Calendar cal)
    {
        if (bond.Strongest(tick, cal) is not { } e) return "nichts Bestimmtes";
        var data = EncounterCatalog.Default.Of(e.Kind);
        return $"{(bond.Guess ? null : data.For(e.Role)?.Text) ?? data.Title}, {Ago(tick - e.Tick, cal)}";
    }

    public static string TitleOf(EncounterKind kind) => EncounterCatalog.Default.Of(kind).Title;

    public static string Ago(long ticks, Calendar cal)
    {
        float days = ticks / (float)cal.TicksPerDay;
        return days < 0.75f ? "gerade erst" : days < 1.5f ? "gestern" : days < 10f ? $"vor {days:0} Tagen" : "schon länger her";
    }

    /// <summary>Vorlieben in einer Zeile: „Liebt Feuer, Fisch, hasst Regen“.</summary>
    public static string Likings(IReadOnlyList<Liking> likings)
    {
        string List(bool loves) => string.Join(", ", likings.Where(l => l.Loves == loves).Select(l => LikingCatalog.NameOf(l.Id)));
        string loves = List(true), hates = List(false);
        return (loves.Length > 0 ? $"Liebt {loves}" : "") + (loves.Length > 0 && hates.Length > 0 ? ", hasst " : hates.Length > 0 ? "Hasst " : "") + hates;
    }
}
