using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Dorf;

/// <summary>Die Form eines Förmlings; rein optisch, ohne Boni.</summary>
public enum FormShape { Circle, Triangle, Square }

/// <summary>
/// Ein Förmling (ADR 0006): ein Lebewesen mit Namen, Form und Merkmalen, das zusätzlich Stapel trägt
/// und für das Dorf arbeitet. Die Spielfigur ist ein Förmling mit <see cref="IsPlayer"/>.
/// Merkmale laufen von 0 bis 1 und gewichten die Nutzenbewertung.
/// </summary>
public sealed class Foermling : Creature
{
    public Foermling(int id, CreatureSpecies species, int field, bool female, float ageDays, string name, FormShape shape)
        : base(id, species, field, female, ageDays)
    {
        Name = name;
        Shape = shape;
    }

    public string Name { get; }
    public FormShape Shape { get; }
    public bool IsPlayer { get; internal set; }

    // Merkmale
    /// <summary>Mut: flieht später vor Raubtieren.</summary>
    public float Courage { get; internal set; }
    /// <summary>Fleiß: sammelt und trägt lieber, statt umherzuziehen.</summary>
    public float Diligence { get; internal set; }
    /// <summary>Geselligkeit: zieht beim Umherziehen zu anderen Förmlingen.</summary>
    public float Sociability { get; internal set; }

    /// <summary>Was der Förmling gerade trägt, oder null.</summary>
    public Good? Carried { get; internal set; }
    public float CarriedAmount { get; internal set; }

    /// <summary>Nur Spielfigur: Feld, zu dem der Spieler sie geschickt hat, sonst -1.</summary>
    public int MoveOrder { get; internal set; } = -1;

    /// <summary>Feld der Arbeit (Acker oder Bauteil), an der der Förmling gerade ist, sonst -1.</summary>
    public int WorkPlot { get; internal set; } = -1;
    /// <summary>Fortschritt der laufenden Arbeit in Tagen.</summary>
    public float WorkProgress { get; internal set; }
    /// <summary>Bauplan (Id), an dem der Förmling baut, sonst -1 (dann ist es ein Acker).</summary>
    public int WorkPlan { get; internal set; } = -1;
    /// <summary>Wo der Förmling gerade Material holt (Stapel oder Fundort), sonst -1.</summary>
    public int WorkSource { get; internal set; } = -1;

    /// <summary>Sammelziel (Id), für das der Förmling gerade sammelt, sonst -1.</summary>
    public int WorkGoal { get; internal set; } = -1;

    /// <summary>Boot, an dem der Förmling gerade baut (Id), sonst -1.</summary>
    public int WorkBoat { get; internal set; } = -1;

    /// <summary>Bauraum (Id), an dessen Blöcken der Förmling gerade baut, sonst -1 (M1 Schritt 3).</summary>
    public int WorkForm { get; internal set; } = -1;
    /// <summary>Das Boot, in dem der Förmling sitzt, sonst null (ADR 0015).</summary>
    public Boat? Boat { get; internal set; }
    /// <summary>Liegeplatz des Boots, mit dem der Förmling fischen will, sonst -1.</summary>
    public int FishDock { get; internal set; } = -1;

    /// <summary>Gedächtnis: Feld der zuletzt brennend gesehenen Feuerstelle, sonst -1 (M1 Schritt 6). Darf veraltet sein.</summary>
    public int KnownFire { get; internal set; } = -1;
    /// <summary>Freude 0..1: wächst, solange er sich an einem brennenden Feuer wärmt, und klingt über Tage ab; macht Lust zu bauen.</summary>
    public float Joy { get; internal set; }
    /// <summary>Geht er ans Feuer, weil ihm kalt ist (sonst: weil Abend ist)?</summary>
    public bool WarmBecauseCold { get; internal set; }

    // Wegsuche: geplanter Weg (ohne das aktuelle Feld) und sein Ziel
    internal readonly List<int> Path = new();
    internal int PathGoal = -1;
    internal int PathIndex;
}
