using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>Summen einer Jägerart in einer Jahreszeit. Nahrung in Hunger-Einheiten (1 = von ganz hungrig bis satt).</summary>
public sealed class HunterTally
{
    private static readonly int ActionCount = Enum.GetValues<ActionKind>().Length;

    /// <summary>Gelebte Ticks aller Tiere zusammen; durch die Ticks je Tag geteilt sind es Tiertage.</summary>
    public long Ticks { get; internal set; }
    /// <summary>Ticks, in denen die letzte Wahrnehmung Beute zeigte.</summary>
    public long PreyVisibleTicks { get; internal set; }
    /// <summary>Wechsel von „keine Beute in Sicht“ zu „Beute in Sicht“.</summary>
    public int Sightings { get; internal set; }
    /// <summary>Neu aufgenommene Witterungen von Beute (Phase 4), ohne sie zu sehen.</summary>
    public int Scents { get; internal set; }
    /// <summary>Wechsel zur Handlung Jagen, auch ohne Beute in Sicht (dann ist es Suche).</summary>
    public int HuntStarts { get; internal set; }
    /// <summary>Begonnene Verfolgungen einer gesehenen Beute.</summary>
    public int Pursuits { get; internal set; }
    /// <summary>Zugriffe: Jäger und Beute auf demselben Feld, ein Wurf auf die Erfolgschance.</summary>
    public int Strikes { get; internal set; }
    public int Catches { get; internal set; }
    /// <summary>Summe der Erfolgschancen aller Zugriffe.</summary>
    public double ChanceSum { get; internal set; }
    /// <summary>Nährwert der gefangenen Beute, auch was der Jäger nicht mehr verwerten konnte.</summary>
    public double PreyOffered { get; internal set; }
    /// <summary>Verwertet: gestillter Hunger und angesetzte Reserve aus Beute.</summary>
    public double PreyGained { get; internal set; }
    /// <summary>Verwertet aus Pflanzen und Fisch.</summary>
    public double OtherGained { get; internal set; }
    /// <summary>Verbrauch einschließlich Kältezuschlag und Ersparnis im Schlaf.</summary>
    public double Need { get; internal set; }
    public double HungerSum { get; internal set; }
    public double ReserveSum { get; internal set; }
    /// <summary>Ticks je Handlung; Jagen enthält Suche und Verfolgung.</summary>
    public long[] ActionTicks { get; } = new long[ActionCount];
    /// <summary>Anteil von Jagen mit einer Beute als Ziel (Rest: Suche ohne Beute in Sicht).</summary>
    public long PursuitTicks { get; internal set; }
    /// <summary>Ticks, in denen der Jäger hungrig ist (<see cref="HunterStats.Hungry"/>).</summary>
    public long HungryTicks { get; internal set; }
    /// <summary>Hungrig und Beute in Sicht: was tut er dann? Ticks je Handlung.</summary>
    public long[] HungryVisibleActionTicks { get; } = new long[ActionCount];
    public int Births { get; internal set; }
    public int[] Deaths { get; } = new int[Enum.GetValues<DeathCause>().Length];

    public double MeanSatiety => Ticks == 0 ? 0 : 1 - HungerSum / Ticks;
    public double MeanReserve => Ticks == 0 ? 0 : ReserveSum / Ticks;

    public void Add(HunterTally o)
    {
        Ticks += o.Ticks; PreyVisibleTicks += o.PreyVisibleTicks; Sightings += o.Sightings; Scents += o.Scents; HuntStarts += o.HuntStarts;
        Pursuits += o.Pursuits; Strikes += o.Strikes; Catches += o.Catches; ChanceSum += o.ChanceSum;
        PreyOffered += o.PreyOffered; PreyGained += o.PreyGained; OtherGained += o.OtherGained; Need += o.Need;
        HungerSum += o.HungerSum; ReserveSum += o.ReserveSum; PursuitTicks += o.PursuitTicks; HungryTicks += o.HungryTicks;
        Births += o.Births;
        for (int i = 0; i < ActionCount; i++) { ActionTicks[i] += o.ActionTicks[i]; HungryVisibleActionTicks[i] += o.HungryVisibleActionTicks[i]; }
        for (int i = 0; i < Deaths.Length; i++) Deaths[i] += o.Deaths[i];
    }
}

/// <summary>
/// Zählt mit, wo die Nahrungskette der Jäger abreißt: sehen → verfolgen → zugreifen → fangen → satt werden.
/// Nur Arten mit <c>diet.prey</c>. Liest bloß mit, verändert nichts und zieht keinen Zufall; die Simulation rechnet
/// mit und ohne Zähler bitgleich. Eingehängt über <see cref="CreatureSystem.Hunters"/>.
/// </summary>
public sealed class HunterStats
{
    /// <summary>Ab diesem Hunger gilt ein Jäger in der Auswertung als hungrig.</summary>
    public const float Hungry = 0.5f;

    private sealed class Watch { public bool SeesPrey, Pursuing; }

    private readonly Dictionary<(string Species, Season Season), HunterTally> _tallies = new();
    private readonly Dictionary<int, Watch> _watches = new();
    private Season _season;

    public IReadOnlyDictionary<(string Species, Season Season), HunterTally> Tallies => _tallies;

    /// <summary>Summe einer Art über alle Jahreszeiten.</summary>
    public HunterTally Total(string species)
    {
        var sum = new HunterTally();
        foreach (var (key, t) in _tallies) if (key.Species == species) sum.Add(t);
        return sum;
    }

    internal void BeginTick(Season season) => _season = season;

    internal void Need(Creature c, float burn)
    {
        if (c.Species.Diet.Hunts) Of(c).Need += burn;
    }

    /// <summary>Vor dem Wechsel der Handlung aufrufen: <c>c.Action</c> ist noch die alte.</summary>
    internal void Decided(Creature c, ActionKind next, bool seesPrey)
    {
        if (!c.Species.Diet.Hunts) return;
        var t = Of(c);
        var w = WatchOf(c);
        if (seesPrey && !w.SeesPrey) t.Sightings++;
        if (next == ActionKind.Hunt && c.Action != ActionKind.Hunt) t.HuntStarts++;
        bool pursuing = next == ActionKind.Hunt && seesPrey;
        if (pursuing && !w.Pursuing) t.Pursuits++;
        w.SeesPrey = seesPrey;
        w.Pursuing = pursuing;
    }

    internal void Scented(Creature c)
    {
        if (c.Species.Diet.Hunts) Of(c).Scents++;
    }

    internal void Strike(Creature c, float chance, bool caught)
    {
        if (!c.Species.Diet.Hunts) return;
        var t = Of(c);
        t.Strikes++;
        t.ChanceSum += chance;
        if (caught) t.Catches++;
        WatchOf(c).Pursuing = false; // der Anlauf ist vorbei, der nächste zählt neu
    }

    /// <summary>Nahrung verwertet; <paramref name="prey"/>: vom Kadaver (eigene Beute oder fremde).</summary>
    internal void Fed(Creature c, float fed, float stored, bool prey)
    {
        if (!c.Species.Diet.Hunts) return;
        var t = Of(c);
        if (prey) t.PreyGained += fed + stored;
        else t.OtherGained += fed + stored;
    }

    /// <summary>Nährwert eines Fangs, der als Kadaver liegen bleibt.</summary>
    internal void Caught(Creature c, float food)
    {
        if (c.Species.Diet.Hunts) Of(c).PreyOffered += food;
    }

    internal void Tick(Creature c)
    {
        if (!c.Species.Diet.Hunts) return;
        var t = Of(c);
        var w = WatchOf(c);
        t.Ticks++;
        t.HungerSum += c.Hunger;
        t.ReserveSum += c.Reserve;
        t.ActionTicks[(int)c.Action]++;
        if (c.Action == ActionKind.Hunt && c.TargetCreature != null) t.PursuitTicks++;
        if (w.SeesPrey) t.PreyVisibleTicks++;
        if (c.Hunger < Hungry) return;
        t.HungryTicks++;
        if (w.SeesPrey) t.HungryVisibleActionTicks[(int)c.Action]++;
    }

    internal void Born(Creature c)
    {
        if (c.Species.Diet.Hunts) Of(c).Births++;
    }

    internal void Died(Creature c)
    {
        if (!c.Species.Diet.Hunts) return;
        Of(c).Deaths[(int)c.Cause]++;
        _watches.Remove(c.Id);
    }

    private HunterTally Of(Creature c)
    {
        var key = (c.Species.Id, _season);
        if (!_tallies.TryGetValue(key, out var t)) _tallies[key] = t = new HunterTally();
        return t;
    }

    private Watch WatchOf(Creature c)
    {
        if (!_watches.TryGetValue(c.Id, out var w)) _watches[c.Id] = w = new Watch();
        return w;
    }
}
