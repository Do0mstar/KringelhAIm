using System.Text.Json;

namespace Kringelheim.Sim.Dorf;

/// <summary>Was zwischen zwei Förmlingen passieren kann. Wirkung und Texte stehen in Daten/erlebnisse.json.</summary>
public enum EncounterKind
{
    Chat, GoodTalk, Meal, Worked, SkillShown, SkillFailed, BedTaken, Woken, Gift, PromiseKept, PromiseBroken, Declined,
    Taught, Teased, Quarrel, Reconciled,
}

/// <summary>Fertigkeit, um die es bei Respekt geht: Wer gut fischt, ist dadurch noch kein guter Steinmetz.</summary>
public enum Skill { None, Binding, Building, Fire, Fishing, Animals }

/// <summary>Rolle in einer Begegnung.</summary>
public enum EncounterRole { Actor, Target, Witness }

/// <summary>
/// Begegnung (<c>CONTEXT.md</c>): etwas, das genau einmal passiert ist, mit Ort, Zeit und Beteiligten (Nummern der
/// Förmlinge). <paramref name="Target"/> ist -1, wenn es niemandem galt, etwa ein Knoten, der aufgeht. Was daraus für wen
/// wird, entscheidet das <see cref="SocialSystem"/>.
/// </summary>
public readonly record struct Encounter(int Id, long Tick, int Field, EncounterKind Kind, int Actor, int Target, Skill Skill, string? Topic)
{
    public EncounterRole RoleOf(int who) => who == Actor ? EncounterRole.Actor : who == Target ? EncounterRole.Target : EncounterRole.Witness;
}

/// <summary>Wirkung einer Erlebnisart auf eine Rolle, in Punkten.</summary>
public sealed record EffectData(float Romance = 0, float Affection = 0, float Trust = 0, float Attachment = 0, float Care = 0,
    float Respect = 0, float Grudge = 0, float Calms = 0, string? Text = null)
{
    public float Of(Feeling f) => f switch
    {
        Feeling.Romance => Romance, Feeling.Affection => Affection, Feeling.Trust => Trust,
        Feeling.Attachment => Attachment, Feeling.Care => Care, _ => Respect,
    };
}

/// <summary>Eine Erlebnisart; <see cref="Loud"/>: 0 leise, 1 hört man ohne Sicht, 2 weckt auch Schlafende.</summary>
public sealed record EncounterData(EncounterKind Kind, string Title, EffectData? Actor, EffectData? Target, EffectData? Witness,
    int Loud = 0, string? Topic = null, bool Social = false)
{
    public EffectData? For(EncounterRole role) => role switch { EncounterRole.Actor => Actor, EncounterRole.Target => Target, _ => Witness };
}

/// <summary>Alle Erlebnisarten und wie schnell Empfindungen verblassen, aus Daten/erlebnisse.json.</summary>
public sealed record EncounterCatalog(EffectData HalfLifeDays, EffectData Start, float GrudgeHalfLifeDays, float Repeat, List<EncounterData> Kinds)
{
    private static EncounterCatalog? _default;

    public static EncounterCatalog Default => LazyInitializer.EnsureInitialized(ref _default, () => // threadsicher: Tests laufen parallel
        Load(Oekosystem.SpeciesCatalog.ReadEmbedded("erlebnisse.json")))!;

    public static EncounterCatalog Load(string json)
    {
        var c = JsonSerializer.Deserialize<EncounterCatalog>(json, GoodsCatalog.Options) ?? throw new InvalidDataException("Keine Erlebnisarten gefunden.");
        foreach (var kind in Enum.GetValues<EncounterKind>())
            if (c.Kinds.Count(k => k.Kind == kind) != 1) throw new InvalidDataException($"Erlebnisart {kind} muss genau einmal vorkommen.");
        return c with { Kinds = c.Kinds.OrderBy(k => k.Kind).ToList() };
    }

    public EncounterData Of(EncounterKind kind) => Kinds[(int)kind];
}
