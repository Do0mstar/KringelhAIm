using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Gedächtnis (Phase 3, ADR 0019). Ortsgedächtnis: Wasser, Futter, Jagd und Gefahr als gemerkte Orte mit denselben Regeln
/// wie die Trinkstellen aus der Durst-Arbeit (eine Stelle je Gegend und Art des Ortes, die älteste fällt heraus, Junge
/// erben). Kurzzeitgedächtnis: eine Stunde lang die letzte Position und Richtung von Beute und Räuber.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>Junge übernehmen bei der Geburt die gemerkten Orte der Mutter.</summary>
    public bool InheritPlaces { get; set; } = true;
    /// <summary>Ein leer vorgefundener Futter- oder Jagdort behält diesen Anteil seines Ertrags (statt vergessen zu werden).</summary>
    public float EmptyKeep { get; set; } = 0.5f;
    /// <summary>Unter diesem Anteil des besten Ertrags wird ein Ort vergessen.</summary>
    public float ForgetBelow { get; set; } = 0.1f;
    /// <summary>Nach so vielen Kalendertagen ist ein leer vorgefundener Futterort wieder so gut wie zu seinen besten Zeiten.</summary>
    public float FoodRegrowDays { get; set; } = 10f;
    /// <summary>Halbwertszeit eines Jagdortes in Kalendertagen: Beute zieht weiter.</summary>
    public float HuntHalfLifeDays { get; set; } = 3f;
    /// <summary>Ertrag eines Jagdortes, an dem nur Beute zu sehen war (ein Fang zählt 1).</summary>
    public float PreySeenYield { get; set; } = 0.5f;
    /// <summary>So lange (Spielstunden) rechnet ein Tier mit Beute oder Räuber, die aus der Wahrnehmung verschwunden sind.</summary>
    public float ShortMemoryHours { get; set; } = 1f;
    /// <summary>Ein Ort gilt beim Wählen um so viel weniger je Feld Entfernung (Wert / (1 + Abstand × diesem Wert)).</summary>
    public float PlaceDistanceCost { get; set; } = 0.1f;

    private static int Region(Creature c) => Math.Max(1, (int)MathF.Round(c.Senses.SightRange(c.Species)));

    /// <summary>
    /// Einen Ort merken: Gemerkte Orte derselben Art in der Gegend (Sichtweite) weichen ihm, er kommt ans Ende; sind es zu
    /// viele, fällt der älteste heraus.
    /// </summary>
    internal static void Remember(World world, Creature c, PlaceKind kind, int field, float yield, float peak)
    {
        int cap = c.Capacity.Of(kind);
        if (cap <= 0 || field < 0) return;
        var t = world.Terrain;
        var at = t.CoordOf(field);
        int region = Region(c);
        var places = c.Places;
        for (int k = places.Count - 1; k >= 0; k--)
            if (places[k].Kind == kind && t.CoordOf(places[k].Field).DistanceTo(at) <= region) places.RemoveAt(k);
        places.Add(new Place(kind, field, world.Tick, yield, Math.Max(yield, peak)));
        int count = 0;
        for (int k = 0; k < places.Count; k++) if (places[k].Kind == kind) count++;
        for (int k = 0; k < places.Count && count > cap; k++)
            if (places[k].Kind == kind) { places.RemoveAt(k); k--; count--; }
    }

    /// <summary>Gemerkter Ort dieser Art in der Gegend von <paramref name="field"/>, -1 = keiner.</summary>
    private static int PlaceNear(World world, Creature c, PlaceKind kind, int field)
    {
        var t = world.Terrain;
        var at = t.CoordOf(field);
        int region = Region(c);
        for (int k = 0; k < c.Places.Count; k++)
            if (c.Places[k].Kind == kind && t.CoordOf(c.Places[k].Field).DistanceTo(at) <= region) return k;
        return -1;
    }

    /// <summary>Was ein gemerkter Ort jetzt wert ist: Futter wächst nach, Jagdorte verlieren an Wert.</summary>
    public float PlaceValue(World world, in Place p)
    {
        float days = (world.Tick - p.Seen) / (float)world.Calendar.TicksPerDay;
        return p.Kind switch
        {
            PlaceKind.Food => p.Yield + (p.Peak - p.Yield) * Math.Min(1f, days / FoodRegrowDays),
            PlaceKind.Hunt => p.Yield * MathF.Pow(0.5f, days / HuntHalfLifeDays),
            _ => p.Yield,
        };
    }

    /// <summary>Bester gemerkter Ort dieser Art nach Wert und Entfernung; das eigene Feld und die Nachbarn zählen nicht. -1 = keiner.</summary>
    public int BestPlace(World world, Creature c, PlaceKind kind)
    {
        var mark = CreatureProbe.Begin();
        CreatureProbe.Count(CreatureCounter.BestPlaceCalls);
        var t = world.Terrain;
        var here = t.CoordOf(c.Field);
        int best = -1;
        float bestScore = 0f;
        foreach (var p in c.Places)
        {
            CreatureProbe.Count(CreatureCounter.BestPlacePlacesScanned);
            if (p.Kind != kind) continue;
            int dist = t.CoordOf(p.Field).DistanceTo(here);
            if (dist <= 1) continue;
            float score = PlaceValue(world, p) / (1f + PlaceDistanceCost * dist);
            if (score > bestScore) { bestScore = score; best = p.Field; }
        }
        CreatureProbe.End(CreaturePart.BestPlace, mark);
        return best;
    }

    /// <summary>
    /// Nach dem Wahrnehmen: Orte merken und prüfen, Kurzzeitgedächtnis führen. Wasser genau wie in der Durst-Arbeit:
    /// Eine trockene Stelle in Sicht wird vergessen, die nächste gemerkte ist das Ziel, wenn keine in Sicht ist.
    /// </summary>
    private void UpdateMemory(World world, Creature c, ref Perception p)
    {
        RememberWater(world, c, p.WaterField, p.SeenPlaces);
        if (c is Dorf.Foermling thirsty) AskForWater(world, thirsty);
        var s = c.Species;
        if (s.Diet.Grazes) CheckPlace(world, c, PlaceKind.Food, FoodOn(world, s, c.Field) > MinFoodFor(c));
        if (p.FoodField >= 0 && p.FoodYield > 0f)
        {
            int k = PlaceNear(world, c, PlaceKind.Food, p.FoodField);
            Remember(world, c, PlaceKind.Food, p.FoodField, p.FoodYield, k >= 0 ? c.Places[k].Peak : 0f);
        }
        if (s.Diet.Hunts)
        {
            CheckPlace(world, c, PlaceKind.Hunt, p.Prey != null);
            if (p.Prey != null)
            {
                int k = PlaceNear(world, c, PlaceKind.Hunt, p.Prey.Field);
                float before = k >= 0 ? PlaceValue(world, c.Places[k]) : 0f;
                Remember(world, c, PlaceKind.Hunt, p.Prey.Field, Math.Max(PreySeenYield, before), k >= 0 ? c.Places[k].Peak : 0f);
            }
        }

        // Kurzzeitgedächtnis
        long now = world.Tick;
        long span = (long)(ShortMemoryHours / 24f * world.Calendar.TicksPerDay);
        // Nur die eigene Momentaufnahme zählt (Grundregel 1, ADR 0020): Ob die Beute inzwischen woanders ist oder tot,
        // weiß das Tier nicht; es geht hin und vergisst die Spur erst, wenn es dort nichts findet.
        if (p.Prey != null) c.LastPrey = new Sighting(p.Prey.Field, p.Prey.PreviousField, now);
        else if (p.PreyScentField >= 0 && p.PreyScentField != c.Field && (!c.LastPrey.Valid || c.LastPrey.Smelled || now - c.LastPrey.Tick > span))
        {
            // Witterung (Phase 4): vermutete Quelle als Erinnerung; eine frische Sichtung geht vor
            if (!(c.LastPrey.Valid && c.LastPrey.Smelled))
            {
                Hunters?.Scented(c);
                if (world.Log.On(LogTopic.Tiere))
                    world.Log.Write(world, LogTopic.Tiere, $"{c.Species.Name} #{c.Id} nimmt Witterung auf, vermutet Beute bei Feld {p.PreyScentField}");
            }
            c.LastPrey = new Sighting(p.PreyScentField, p.PreyScentField, now) { Smelled = true };
        }
        if (p.Prey == null && c.LastPrey.Valid && now - c.LastPrey.Tick <= span)
        {
            int guess = Predict(world, c.LastPrey);
            if (guess == c.Field)
            {
                c.LastPrey = default; // angekommen, nichts da: Spur verloren
                if (world.Log.On(LogTopic.Tiere)) world.Log.Write(world, LogTopic.Tiere, $"{c.Species.Name} #{c.Id} verliert die Spur bei Feld {guess}");
            }
            else p.PreyMemoryField = guess;
        }
        if (p.Threat != null) c.LastThreat = new Sighting(p.Threat.Field, p.Threat.PreviousField, now);
        else if (p.ThreatScentField >= 0 && (!c.LastThreat.Valid || c.LastThreat.Smelled || now - c.LastThreat.Tick > span))
            c.LastThreat = new Sighting(p.ThreatScentField, p.ThreatScentField, now) { Smelled = true }; // riecht Gefahr: Stelle meiden
        if (p.Threat == null && c.LastThreat.Valid && now - c.LastThreat.Tick <= span)
        {
            // dieselbe Vermutung wie bei Beute: ein Feld weiter in seiner letzten Laufrichtung (ADR 0024)
            int guess = Predict(world, c.LastThreat);
            if (guess == c.Field) guess = c.LastThreat.Field; // sonst weg von der zuletzt gesehenen Stelle
            p.ThreatMemoryField = guess;
            p.ThreatMemoryDistance = world.Terrain.CoordOf(guess).DistanceTo(world.Terrain.CoordOf(c.Field));
        }
    }

    /// <summary>
    /// Am gemerkten Ort angekommen (eigenes Feld oder Nachbar): War nichts da, sinkt sein Ertrag; zu wenig wert, wird er vergessen.
    /// </summary>
    private void CheckPlace(World world, Creature c, PlaceKind kind, bool found)
    {
        var t = world.Terrain;
        var here = t.CoordOf(c.Field);
        // Einmal je Besuch: weggegangen (mehr als ein Feld weg), zählt der nächste leere Fund wieder
        ref int visited = ref c.CheckedPlace[(int)kind];
        if (visited >= 0 && t.CoordOf(visited).DistanceTo(here) > 1) visited = -1;
        if (found) return;
        for (int k = c.Places.Count - 1; k >= 0; k--)
        {
            var pl = c.Places[k];
            if (pl.Kind != kind || t.CoordOf(pl.Field).DistanceTo(here) > 1 || pl.Seen == world.Tick || pl.Field == visited) continue;
            visited = pl.Field;
            float yield = PlaceValue(world, pl) * EmptyKeep;
            if (yield < ForgetBelow * pl.Peak) c.Places.RemoveAt(k);
            else c.Places[k] = pl with { Seen = world.Tick, Yield = yield };
        }
    }

    /// <summary>Wohin das Tier vermutlich weitergezogen ist: ein Feld weiter in seiner letzten Richtung.</summary>
    private static int Predict(World world, in Sighting s)
    {
        var t = world.Terrain;
        if (s.From == s.Field || s.From < 0) return s.Field;
        var at = t.CoordOf(s.Field);
        var next = at + (at - t.CoordOf(s.From));
        if (at.DistanceTo(t.CoordOf(s.From)) != 1) return s.Field;
        var (col, row) = next.ToOffset();
        if ((uint)col >= (uint)t.Width || (uint)row >= (uint)t.Height) return s.Field;
        int j = row * t.Width + col;
        return t.Layers[j] > TerrainGrid.WaterLayer ? j : s.Field;
    }

    /// <summary>Jagdort nach einem Fang: ein Fang mehr (bis drei).</summary>
    private static void RememberCatch(World world, Creature hunter, int field)
    {
        int k = PlaceNear(world, hunter, PlaceKind.Hunt, field);
        float before = k >= 0 ? hunter.Places[k].Yield : 0f;
        Remember(world, hunter, PlaceKind.Hunt, field, Math.Min(3f, before + 1f), k >= 0 ? hunter.Places[k].Peak : 0f);
    }

    /// <summary>
    /// Gefahrenort (wirkt erst in Phase 6): Artgenossen, die das Fressen sehen, merken sich die Stelle.
    /// </summary>
    internal void RememberKill(World world, Creature prey)
    {
        float tod = world.TimeOfDay;
        var t = world.Terrain;
        var at = t.CoordOf(prey.Field);
        const int radius = 10;
        int width = t.Width, height = t.Height, col0 = prey.Field % width, row0 = prey.Field / width;
        foreach (var step in HexCoord.SpiralSteps(radius, row0 & 1))
        {
            int col = col0 + step.DCol, row = row0 + step.DRow;
            if ((uint)col >= (uint)width || (uint)row >= (uint)height) continue;
            var here = world.Creatures.At(row * width + col);
            if (here == null) continue;
            foreach (var o in here)
                if (o != prey && o.Alive && ReferenceEquals(o.Species, prey.Species) && Perceives(world, o, prey.Field, tod, loud: true))
                    Remember(world, o, PlaceKind.Danger, prey.Field, 1f, 1f);
        }
    }

    /// <summary>
    /// Gedächtnis für Trinkstellen (Durst-Arbeit): Gesehenes Wasser wird gemerkt, je Gegend (Sichtweite) nur eine Stelle.
    /// Sieht das Tier eine gemerkte Stelle trocken (wirklich gesehen: Licht, Kegel, Deckung, Phase 3.1), vergisst es sie
    /// und nimmt die nächste andere. <paramref name="inView"/>[k] = Places[k] in Sicht (aus <see cref="Perceive"/>).
    /// </summary>
    private void RememberWater(World world, Creature c, int seen, bool[]? inView)
    {
        var t = world.Terrain;
        var places = c.Places;
        var here = t.CoordOf(c.Field);
        if (inView != null)
            for (int k = Math.Min(places.Count, inView.Length) - 1; k >= 0; k--)
                if (places[k].Kind == PlaceKind.Water && inView[k] && !CanDrinkAt(world, places[k].Field))
                {
                    if (c is Dorf.Foermling f) f.DryWater[places[k].Field] = world.Tick;
                    places.RemoveAt(k);
                }
        if (seen >= 0)
        {
            Remember(world, c, PlaceKind.Water, seen, 1f, 1f);
            c.KnownWater = seen;
            return;
        }
        c.KnownWater = -1;
        int nearest = int.MaxValue;
        foreach (var place in places)
        {
            if (place.Kind != PlaceKind.Water) continue;
            int dist = t.CoordOf(place.Field).DistanceTo(here);
            if (dist < nearest) { nearest = dist; c.KnownWater = place.Field; }
        }
    }

    /// <summary>Junge übernehmen die Orte der Mutter, so viele sie sich merken können (die jüngsten).</summary>
    private void Inherit(Creature mother, Creature young)
    {
        if (!InheritPlaces) return;
        young.Places.AddRange(mother.Places);
        foreach (PlaceKind kind in Enum.GetValues<PlaceKind>())
        {
            int count = young.Places.Count(p => p.Kind == kind), cap = young.Capacity.Of(kind);
            for (int k = 0; k < young.Places.Count && count > cap; k++)
                if (young.Places[k].Kind == kind) { young.Places.RemoveAt(k); k--; count--; }
        }
        young.KnownWater = mother.KnownWater;
    }
}
