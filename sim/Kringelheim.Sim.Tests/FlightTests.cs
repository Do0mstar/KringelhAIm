using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Phase 6 (ADR 0024): zwischendurch wirklich wahrnehmen (Punkt 1) und Flucht mit Ausdauer, Deckung und Ausgang (Punkt 2).
/// </summary>
public class FlightTests
{
    private const int Middle = Teststand.Size / 2;
    private static int Field(int col, int row) => row * Teststand.Size + col;

    private static (Simulation Sim, Creature Animal) Plain(string species, float hunger, ulong seed = 1)
    {
        var (sim, c) = Teststand.Create(new("Flucht", species, Season.Summer, Density: 0f, Hunger: hunger), seed);
        Array.Fill(sim.World.Ecology.Moisture, 0.9f);
        foreach (var pl in sim.World.Ecology.Plants) Array.Clear(pl.Density);
        sim.World.FixedTimeOfDay = 0.5f;
        Array.Clear(sim.World.Ecology.WaterDepth);
        c.Senses = Senses.Of(c.Species);
        c.Facing = 0f;
        return (sim, c);
    }

    private static Creature Add(Simulation sim, string species, int field)
    {
        var kind = CreatureCatalog.DefaultAnimals().First(a => a.Id == species);
        var o = sim.Creatures!.Spawn(sim.World, kind, field, kind.Maturity + 1f);
        o.Senses = Senses.Of(kind);
        sim.World.Creatures.All.Add(o);
        return o;
    }

    private static void Facing(Creature c, Creature to, World w)
    {
        var t = w.Terrain;
        var (cx, cy) = t.CoordOf(to.Field).Center();
        var (hx, hy) = t.CoordOf(c.Field).Center();
        c.Facing = MathF.Atan2(cy - hy, cx - hx);
    }

    private sealed class ListSink : ILogSink
    {
        public List<string> Lines { get; } = new();
        public void WriteLine(string line) => Lines.Add(line);
        public void Flush() { }
    }

    private static void SetCover(Simulation sim, Func<int, bool> pick)
    {
        var canopy = sim.World.Ecology.Plants.Where(p => p.Species.Stratum == Oekosystem.Stratum.Canopy).ToList();
        Assert.NotEmpty(canopy);
        for (int i = 0; i < sim.World.Terrain.FieldCount; i++)
            if (pick(i)) foreach (var p in canopy) p.Density[i] = 1f;
    }

    // ---------- Punkt 1: zwischen zwei Entscheidungen wirklich wahrnehmen ----------

    [Fact]
    public void BeuteZwischenEntscheidungenAusserSicht_JaegerFolgtNichtDemEchtenStandort_SondernDerVermutung()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        var w = sim.World;
        w.FixedTimeOfDay = 0f; // Nacht: der Fuchs sieht voll
        fox.Foraging = true; fox.Thirst = 0f; fox.Tiredness = 0f;
        var hare = Add(sim, "feldhase", Field(Middle + 4, Middle));
        hare.PreviousField = Field(Middle + 3, Middle); // lief nach Osten
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000;
        Facing(fox, hare, w);
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(hare, fox.TargetCreature);
        int foxAt = fox.Field;

        // Zwischen zwei Entscheidungen: der Hase ist weg (weit westlich), der Fuchs entscheidet nicht neu
        hare.Field = hare.PreviousField = Field(Middle - 20, Middle);
        w.Scent.Clear();
        fox.StepCooldown = 0;
        sim.Step();
        int predicted = Field(Middle + 5, Middle); // ein Feld weiter nach Osten
        Assert.Null(fox.TargetCreature);
        Assert.Equal(predicted, fox.TargetField);
        Assert.True(fox.Field > foxAt, "der Fuchs geht zur vermuteten Stelle, nicht zum echten Standort");
    }

    [Fact]
    public void BeuteStirbtZwischenEntscheidungen_JaegerMerktEsErstAnDerVermutetenStelle()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        var w = sim.World;
        w.FixedTimeOfDay = 0f;
        fox.Foraging = true; fox.Thirst = 0f; fox.Tiredness = 0f;
        var hare = Add(sim, "feldhase", Field(Middle + 4, Middle));
        hare.PreviousField = Field(Middle + 3, Middle);
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000;
        Facing(fox, hare, w);
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(hare, fox.TargetCreature);

        hare.Field = hare.PreviousField = Field(Middle - 20, Middle); // außer Sicht
        hare.Cause = DeathCause.Age;                                  // und tot
        w.Scent.Clear();
        fox.StepCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Hunt, fox.Action);
        Assert.Null(fox.TargetCreature);
        Assert.Equal(Field(Middle + 5, Middle), fox.TargetField); // geht zur vermuteten Stelle
    }

    [Fact]
    public void RaeuberZwischenEntscheidungenAusserSicht_BeuteWeichtNichtMehrSeinemEchtenStandortAus()
    {
        var (sim, hare) = Plain("feldhase", 0f);
        var w = sim.World;
        hare.Thirst = 0f; hare.Tiredness = 0f;
        var fox = Add(sim, "fuchs", Field(Middle + 3, Middle));
        fox.PreviousField = Field(Middle + 4, Middle); // kam von Osten
        fox.Action = ActionKind.Sleep; fox.DecisionCooldown = 100000;
        Facing(hare, fox, w);
        hare.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(fox, hare.TargetCreature);
        var t = w.Terrain;
        int foxField = fox.Field;
        Assert.Equal(4, t.CoordOf(hare.Field).DistanceTo(t.CoordOf(foxField))); // weicht aus, ein Feld weiter weg

        // Zwischen zwei Entscheidungen: der Fuchs ist weit westlich (hinter dem Hasen), außer Sicht
        fox.Field = fox.PreviousField = Field(Middle - 15, Middle);
        w.Scent.Clear();
        hare.StepCooldown = 0;
        int before = hare.Field;
        sim.Step();
        Assert.Null(hare.TargetCreature);
        int predicted = Field(Middle + 2, Middle); // ein Feld weiter nach Westen, wo der Fuchs hinlief
        Assert.Equal(predicted, hare.TargetField);
        // weiter weg von der vermuteten Stelle (wo der Fuchs hinlief), also hin zum echten Fuchs im Westen
        Assert.True(t.CoordOf(hare.Field).DistanceTo(t.CoordOf(predicted)) >
                    t.CoordOf(before).DistanceTo(t.CoordOf(predicted)));
        Assert.True(t.CoordOf(hare.Field).DistanceTo(t.CoordOf(fox.Field)) <=
                    t.CoordOf(before).DistanceTo(t.CoordOf(fox.Field)),
                    $"vorher {before} ({t.CoordOf(before)}), nachher {hare.Field} ({t.CoordOf(hare.Field)}), Fuchs {fox.Field} ({t.CoordOf(fox.Field)}), vermutet {predicted} ({t.CoordOf(predicted)})");
    }

    [Fact]
    public void WahrgenommenesZiel_WirdWeiterVerfolgt()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        var w = sim.World;
        w.FixedTimeOfDay = 0f;
        fox.Foraging = true; fox.Thirst = 0f; fox.Tiredness = 0f;
        var hare = Add(sim, "feldhase", Field(Middle + 4, Middle));
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000;
        Facing(fox, hare, w);
        fox.DecisionCooldown = 0;
        sim.Step();
        Assert.Same(hare, fox.TargetCreature);
        Assert.False(fox.Ran, "Pirsch: geht heran");
        fox.StepCooldown = 0;
        sim.Step(); // kein neuer Entscheid, der Hase ist noch in Sicht
        Assert.Same(hare, fox.TargetCreature);
        Assert.True(w.Terrain.CoordOf(fox.Field).DistanceTo(w.Terrain.CoordOf(hare.Field)) < 4);
    }

    [Fact]
    public void GeruchAnDerNase_HaeltDasZiel_AuchWennEsNichtMehrZuSehenIst()
    {
        var (sim, fox) = Plain("fuchs", 0.8f);
        var w = sim.World;
        var hare = Add(sim, "feldhase", Field(Middle + 2, Middle));
        hare.Action = ActionKind.Sleep; hare.DecisionCooldown = 100000;
        fox.Facing = MathF.PI; // schaut nach Westen, der Hase steht östlich hinter ihm; still, ohne Deckung
        w.Creatures.RebuildIndex();
        Assert.False(sim.Creatures!.PerceivesCreature(w, fox, hare, w.TimeOfDay));
        w.Scent.EmitAir(fox.Field, w.Scent.ChannelOf(hare.Species), 1f);
        Assert.True(sim.Creatures.PerceivesCreature(w, fox, hare, w.TimeOfDay));
        w.Scent.Clear();
        Assert.False(sim.Creatures.PerceivesCreature(w, fox, hare, w.TimeOfDay));
    }

    // ---------- Punkt 2: Flucht mit Deckung, Ausgang und Ausdauer ----------

    private static (Simulation Sim, Creature Hare, Creature Fox) HareWithFox(int foxField, float hunger = 0f)
    {
        var (sim, hare) = Plain("feldhase", hunger);
        var w = sim.World;
        hare.Thirst = 0f; hare.Tiredness = 0f;
        var fox = Add(sim, "fuchs", foxField);
        fox.Action = ActionKind.Sleep; fox.DecisionCooldown = 100000;
        Facing(hare, fox, w);
        hare.DecisionCooldown = 0;
        return (sim, hare, fox);
    }

    [Fact]
    public void FluchtBevorzugtSichtbareDeckung_WennSieNichtNaeherAnDenRaeuberFuehrt()
    {
        int foxField = Field(Middle + 3, Middle);
        var (sim, hare, _) = HareWithFox(foxField);
        var w = sim.World;
        var t = w.Terrain;
        int here = hare.Field;
        int cur = t.CoordOf(here).DistanceTo(t.CoordOf(foxField));
        var nbs = Enumerable.Range(0, 6).Select(d => t.NeighborIndices[here * 6 + d]).Where(j => j >= 0).ToList();
        var same = nbs.Where(j => t.CoordOf(j).DistanceTo(t.CoordOf(foxField)) == cur).ToList();
        var farther = nbs.Where(j => t.CoordOf(j).DistanceTo(t.CoordOf(foxField)) > cur).ToList();
        Assert.NotEmpty(same);
        Assert.NotEmpty(farther);
        // nur die Felder seitlich (gleicher Abstand) haben Deckung; ohne Deckung läge das weitere Feld vorn
        SetCover(sim, j => same.Contains(j));
        var sink = new ListSink(); w.Log.Sink = sink;
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        Assert.Contains(hare.Field, same);
        Assert.True(CreatureSystem.Cover(w, hare.Field) >= sim.Creatures!.HideCover);
        Assert.Contains(sink.Lines, l => l.Contains("flieht (wahrgenommen, Abstand 3)"));
    }

    [Fact]
    public void FluchtMeidetSackgasse_SolangeEinNachbarEinenAusgangHat()
    {
        int here = Field(Middle, Middle);
        int foxField = Field(Middle + 3, Middle);
        var (sim, hare, _) = HareWithFox(foxField);
        var w = sim.World;
        var t = w.Terrain;
        int Dist(int a, int b) => t.CoordOf(a).DistanceTo(t.CoordOf(b));
        int cur = Dist(here, foxField);
        var nbs = Enumerable.Range(0, 6).Select(d => t.NeighborIndices[here * 6 + d]).ToList();
        var farther = nbs.Where(j => Dist(j, foxField) > cur).ToList();
        var same = nbs.Where(j => Dist(j, foxField) == cur).ToList();
        Assert.NotEmpty(farther);
        Assert.NotEmpty(same);
        int deadEnd = farther[0];
        int withExit = same[0];
        bool Adjacent(int a, int b) => Enumerable.Range(0, 6).Any(d => t.NeighborIndices[a * 6 + d] == b);
        var exits = Enumerable.Range(0, 6).Select(d => t.NeighborIndices[withExit * 6 + d])
            .Where(k => k >= 0 && k != here && Dist(k, foxField) >= Dist(withExit, foxField) && !Adjacent(deadEnd, k)).ToList();
        Assert.NotEmpty(exits);
        int beyond = exits[0];
        var blocked = new HashSet<int>(nbs.Where(j => j != deadEnd && j != withExit));
        for (int d = 0; d < 6; d++)
        {
            int k = t.NeighborIndices[deadEnd * 6 + d];
            if (k != here) blocked.Add(k);
            int m = t.NeighborIndices[withExit * 6 + d];
            if (m != here && m != beyond) blocked.Add(m);
        }
        blocked.Remove(here);
        blocked.Remove(foxField);
        blocked.Remove(deadEnd);
        blocked.Remove(withExit);
        blocked.Remove(beyond);
        foreach (int k in blocked) if (k >= 0) t.Layers[k] = TerrainGrid.WaterLayer;
        // Sackgasse prüfen: jeder offene Nachbar außer dem Rückweg liegt näher am Fuchs, also gibt es keinen Ausgang
        Assert.All(Enumerable.Range(0, 6).Select(d => t.NeighborIndices[deadEnd * 6 + d])
            .Where(k => k >= 0 && t.Layers[k] > TerrainGrid.WaterLayer && k != here),
            k => Assert.True(Dist(k, foxField) < Dist(deadEnd, foxField)));
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        Assert.Equal(withExit, hare.Field); // nicht die weitere Sackgasse
    }

    [Fact]
    public void OhneAusgang_FliehtEsInDieEnge_UndMeldetEs()
    {
        int here = Field(Middle, Middle);
        int foxField = Field(Middle + 3, Middle);
        var (sim, hare, _) = HareWithFox(foxField);
        var w = sim.World;
        var t = w.Terrain;
        var sink = new ListSink(); w.Log.Sink = sink;
        int Dist(int a, int b) => t.CoordOf(a).DistanceTo(t.CoordOf(b));
        int cur = Dist(here, foxField);
        var nbs = Enumerable.Range(0, 6).Select(d => t.NeighborIndices[here * 6 + d]).ToList();
        var farther = nbs.Where(j => Dist(j, foxField) > cur).ToList();
        Assert.True(farther.Count >= 2);
        bool Adjacent(int a, int b) => Enumerable.Range(0, 6).Any(d => t.NeighborIndices[a * 6 + d] == b);
        int a = farther[0];
        int b = farther.First(j => j != a && !Adjacent(a, j));
        var blocked = new HashSet<int>(nbs.Where(j => j != a && j != b));
        foreach (int tip in new[] { a, b })
            for (int d = 0; d < 6; d++)
            {
                int k = t.NeighborIndices[tip * 6 + d];
                if (k != here) blocked.Add(k);
            }
        blocked.Remove(here);
        blocked.Remove(foxField);
        foreach (int k in blocked) if (k >= 0) t.Layers[k] = TerrainGrid.WaterLayer;
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        Assert.Contains(hare.Field, new[] { a, b });
        Assert.True(hare.FleeCornerLogged);
        Assert.Contains(sink.Lines, l => l.Contains("in die Enge getrieben"));
    }

    [Fact]
    public void FluchtRenntNur_InDerNaeheDesRaeubers_NichtWennErWeitWegIst()
    {
        // Abstand 3 = halbe Wahrnehmungsweite des Hasen (Sicht 5, Gehör 6)
        var (sim, hare, _) = HareWithFox(Field(Middle + 3, Middle));
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        Assert.True(hare.Ran);
        Assert.Equal(hare.Species.StepTicks / 2, hare.LastStepTicks);

        // Abstand 4 ist weiter als die halbe Wahrnehmungsweite und der Fuchs rückt nicht näher: gehen statt rennen
        var (sim2, hare2, _) = HareWithFox(Field(Middle + 4, Middle));
        sim2.Step();
        Assert.Equal(ActionKind.Flee, hare2.Action);
        Assert.False(hare2.Ran);
        Assert.Equal(hare2.Species.StepTicks, hare2.LastStepTicks);
    }

    [Fact]
    public void ErschoepfterHase_GehtNurNoch_AuchVorEinemNahenRaeuber()
    {
        var (sim, hare, _) = HareWithFox(Field(Middle + 3, Middle));
        hare.Tiredness = sim.Creatures!.Exhausted + 0.05f;
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        Assert.False(hare.Ran);
        Assert.Equal(hare.Species.StepTicks, hare.LastStepTicks);
    }

    [Fact]
    public void InDeckungOhneRaeuberInSicht_DucktSichUndBleibtStehen()
    {
        int here = Field(Middle, Middle);
        var (sim, hare, fox) = HareWithFox(Field(Middle + 3, Middle));
        var w = sim.World;
        var t = w.Terrain;
        var covered = new HashSet<int> { here };
        for (int d = 0; d < 6; d++) covered.Add(t.NeighborIndices[here * 6 + d]);
        SetCover(sim, j => covered.Contains(j));
        var sink = new ListSink(); w.Log.Sink = sink;
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        int inCover = hare.Field;
        Assert.True(CreatureSystem.Cover(w, inCover) >= sim.Creatures!.HideCover);

        // Räuber verschwindet zwischen zwei Entscheidungen: ducken statt weiterlaufen
        fox.Field = fox.PreviousField = Field(Middle + 20, Middle);
        w.Scent.Clear();
        hare.StepCooldown = 0;
        hare.DecisionCooldown = 100000; // keine neue Entscheidung
        sim.Step();
        Assert.Equal(inCover, hare.Field);
        Assert.Equal(ActionKind.Flee, hare.Action);
        Assert.Null(hare.TargetCreature);
        Assert.Contains(sink.Lines, l => l.Contains("duckt sich in Deckung"));
    }

    [Fact]
    public void OhneDeckung_WeichtFluchtNochFleeExtraStepsAus_UndEndetDann()
    {
        var (sim, hare, fox) = HareWithFox(Field(Middle + 3, Middle));
        var w = sim.World;
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        int extra = sim.Creatures!.FleeExtraSteps;
        fox.Field = fox.PreviousField = Field(Middle + 20, Middle);
        w.Scent.Clear();
        hare.DecisionCooldown = 100000;

        int moves = 0;
        for (int i = 0; i < 20 && hare.Action == ActionKind.Flee; i++)
        {
            int before = hare.Field;
            hare.StepCooldown = 0;
            sim.Step();
            if (hare.Action == ActionKind.Flee && hare.Field != before) moves++;
        }
        Assert.Equal(extra, moves);
        Assert.NotEqual(ActionKind.Flee, hare.Action); // danach zurück zur normalen Tätigkeit
    }

    // ---------- Punkt 3: Wachsamkeit statt Fehlalarm ----------

    [Fact]
    public void ErsteSichtAufFernenRaeuberIstFlucht_DannWirdDasTierWachsam()
    {
        // Abstand 4: weiter als die halbe Wahrnehmungsweite des Hasen (Sicht 5, Gehör 6)
        var (sim, hare, fox) = HareWithFox(Field(Middle + 4, Middle));
        var w = sim.World;
        var sink = new ListSink(); w.Log.Sink = sink;
        hare.StepCooldown = 100; // der erste Fluchtschritt soll das Setup nicht verstellen
        sim.Step(); // erste Sicht gilt als näher kommend: Flucht
        Assert.Equal(ActionKind.Flee, hare.Action);

        // Der Fuchs bleibt fern und kommt nicht näher: die nächste Entscheidung wird Wachsamkeit
        w.Scent.Clear();
        hare.StepCooldown = 0;
        hare.DecisionCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Alert, hare.Action);
        Assert.Same(fox, hare.TargetCreature);
        Assert.Contains(sink.Lines, l => l.Contains("ist wachsam (Abstand"));
    }

    [Fact]
    public void WachsamkeitEndetNachAlertMaxHoursUndDasTierTutWiederSein()
    {
        var (sim, hare, fox) = HareWithFox(Field(Middle + 4, Middle));
        var w = sim.World;
        hare.StepCooldown = 100;
        sim.Step(); // erste Sicht: Flucht
        w.Scent.Clear();
        hare.StepCooldown = 0;
        hare.DecisionCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Alert, hare.Action);

        // Räuber bleibt fern und still: nach AlertMaxHours endet die Wachsamkeit von selbst
        fox.Field = fox.PreviousField = Field(Middle + 4, Middle);
        w.Scent.Clear();
        hare.DecisionCooldown = 100000; // keine planmäßige Neuentscheidung mehr
        int ticks = 0;
        while (hare.Action == ActionKind.Alert && ticks < 60)
        {
            hare.StepCooldown = 0;
            w.Scent.Clear();
            sim.Step();
            ticks++;
        }
        Assert.NotEqual(ActionKind.Alert, hare.Action);
        long max = (long)(sim.Creatures!.AlertMaxHours / 24f * w.Calendar.TicksPerDay);
        Assert.InRange(ticks, 1, max + 3);
    }

    [Fact]
    public void RaeuberKommtNaeher_DannGewinntFluchtWiederGegenWachsamkeit()
    {
        var (sim, hare, fox) = HareWithFox(Field(Middle + 4, Middle));
        var w = sim.World;
        var t = w.Terrain;
        hare.StepCooldown = 100;
        sim.Step(); // erste Sicht: Flucht
        // Der Fuchs unterschreitet die Schwelle: Nähe schlägt alles, Flucht gewinnt wieder
        int near = Enumerable.Range(0, t.FieldCount)
            .First(j => j != hare.Field && t.CoordOf(hare.Field).DistanceTo(t.CoordOf(j)) == 2 && t.Layers[j] > TerrainGrid.WaterLayer);
        fox.Field = fox.PreviousField = near;
        Facing(hare, fox, w);
        w.Scent.Clear();
        hare.StepCooldown = 0;
        hare.DecisionCooldown = 0;
        sim.Step();
        Assert.Equal(ActionKind.Flee, hare.Action);
        Assert.Same(fox, hare.TargetCreature);
    }
}
