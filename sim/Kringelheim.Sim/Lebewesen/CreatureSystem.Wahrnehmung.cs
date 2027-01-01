using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Wahrnehmen (Phase 2, ADR 0018): Sicht nach Licht, Kegel und Deckung, Gehör; Nahrungskarten für Pflanzen und Fisch.
/// </summary>
public sealed partial class CreatureSystem
{
    // ---------- Wahrnehmen ----------

    private bool[] _placeSeen = Array.Empty<bool>();
    private int[] _waterPlaces = Array.Empty<int>();

    public Perception Perceive(World world, Creature c, float timeOfDay)
    {
        // Serieller Pfad: geteilte Felder, Wahrnehmung im Entscheidungsmoment (unverändert zu P0).
        return PerceiveCore(world, c, timeOfDay, ref _placeSeen, ref _waterPlaces, ref _occ, ref _cov);
    }

    /// <summary>
    /// Der Wahrnehmungsrumpf, getrieben von <see cref="Perceive"/> (seriell, geteilte Felder) und
    /// <see cref="PerceiveSnapshotOne"/> (parallel, je-Tier- und je-Worker-Puffer). RNG-frei und je Tier
    /// unabhängig; die Puffer werden bei Bedarf vergrößert und über die <c>ref</c>-Parameter zurückgegeben.
    /// </summary>
    private Perception PerceiveCore(World world, Creature c, float timeOfDay,
        ref bool[] seenBuf, ref int[] waterBuf, ref float[] occBuf, ref float[] covBuf)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        var s = c.Species;
        var p = new Perception
        {
            FoodField = -1, CarcassField = -1, WaterField = -1, PreyScentField = -1, ThreatScentField = -1, CarrionScentField = -1, ForeignMarkField = -1, ThreatDistance = int.MaxValue, PreyDistance = int.MaxValue,
            MateDistance = int.MaxValue, WaterDistance = int.MaxValue,
            Temperature = eco.Temperature[c.Field],
            // bei Kälte ruhen Tiere mehr (Winterruhe entsteht aus dieser Regel)
            Wakefulness = s.Wakefulness(timeOfDay) * (eco.Temperature[c.Field] < 0.2f ? 0.5f : 1f),
        };
        CreatureProbe.Count(CreatureCounter.PerceiveCalls);
        if (_drinkable.Length != t.FieldCount) UpdateDrinkable(world);
        bool eatsPlants = s.Diet.Grazes; // Bewuchs oder Fische
        var markFood = CreatureProbe.Begin();
        var foodMap = eatsPlants ? FoodMap(world, s) : null;
        CreatureProbe.End(CreaturePart.PerceiveFoodMap, markFood);
        float nutrition = s.Diet.Nutrition, life = _life, wade = WadeDepth, minFood = MinFoodFor(c), renewal = PreyRenewal;
        var eats = s.Diet.Prey;
        bool villager = c is Dorf.Foermling;
        bool breeding = BreedingEnabled && Array.IndexOf(s.BreedingSeasons, world.Date.Season) >= 0; // ändert sich nicht während der Suche
        var water = eco.WaterDepth;
        var snow = eco.Snow;
        float snowFrom = HiddenUnderSnowFrom, snowMuffle = SnowMuffle;
        var layers = t.Layers;
        var drinkable = _drinkable;
        int width = t.Width, height = t.Height;
        int col0 = c.Field % width, row0 = c.Field / width;
        var creatures = world.Creatures;
        var carcass = s.Diet.Hunts ? creatures.Carcasses.Food : null;

        // Sinne (Phase 2, ADR 0018). Tiere sehen im Sichtkegel, Deckung und Dunkelheit verkürzen die Sicht, bewegte Tiere
        // hören sie rundum. Förmlinge sehen vorerst rundum ohne Deckung und Licht (sie kommen nach dem Ökosystem dran).
        var view = ViewOf(c, timeOfDay);
        bool animal = view.Animal;
        float dayRange = view.DayRange, reach = view.Reach, hear = view.Hear, half = view.Half, facing = c.Facing;
        bool cone = view.Cone;
        // gemerkte Trinkstellen: ob sie jetzt wirklich gesehen werden (zum Vergessen, wenn sie trocken sind)
        // (Puffer so groß wie das Gedächtnis, ohne feste Obergrenze)
        var places = c.Places;
        int placeCount = places.Count;
        if (seenBuf.Length < placeCount) { seenBuf = new bool[placeCount * 2]; waterBuf = new int[placeCount * 2]; }
        var placeSeen = seenBuf;
        var waterPlaces = waterBuf;
        Array.Clear(placeSeen, 0, placeCount);
        int waterCount = 0;
        for (int k = 0; k < placeCount; k++)
            if (places[k].Kind == PlaceKind.Water) waterPlaces[waterCount++] = k;
        p.SeenPlaces = placeSeen;
        // Die Umgebung, die das Tier kennt (Vorrat, Artgenossen): Sichtweite bei Tag rundum, wie vor Phase 2
        int known = Math.Max(1, (int)MathF.Round(dayRange));
        int radius = Math.Max(known, (int)MathF.Ceiling(hear));
        var table = SightTable.Get(radius, row0 & 1);
        var markCover = CreatureProbe.Begin();
        var cover = animal ? CoverMap(world) : null;
        CreatureProbe.End(CreaturePart.PerceiveCoverMap, markCover);
        int n = table.Steps.Length;
        CreatureProbe.Count(CreatureCounter.PerceiveCells, n);
        if (occBuf.Length < n) { occBuf = new float[n]; covBuf = new float[n]; }
        occBuf[0] = covBuf[0] = 0f; // eigenes Feld: keine Deckung dazwischen
        var occ = occBuf; var cov = covBuf;
        float coverCost = CoverCost;

        // Spirale von innen nach außen, gleich als Rasterversatz (siehe HexCoord.SpiralSteps)
        var markSpiral = CreatureProbe.Begin();
        for (int k = 0; k < n; k++)
        {
            var step = table.Steps[k];
            int col = col0 + step.DCol, row = row0 + step.DRow;
            int j = (uint)col < (uint)width && (uint)row < (uint)height ? row * width + col : -1;
            int dist = step.Distance;
            bool inReach = dist <= reach; // weiter draußen nur noch hören (die Spirale geht nach außen)
            // Deckung zwischen dem Tier und diesem Feld (in Feldern Sichtweite), über die inneren Nachbarn aufsummiert
            float hidden = 0f;
            if (cover != null && k > 0 && inReach)
            {
                int a = table.InnerA[k], b = table.InnerB[k];
                hidden = b < 0 ? occ[a] + cov[a] : 0.5f * (occ[a] + cov[a] + occ[b] + cov[b]);
                occ[k] = hidden;
                cov[k] = j >= 0 ? cover[j] * coverCost : 0f;
            }
            if (j < 0 || layers[j] <= TerrainGrid.WaterLayer) continue;
            bool knows = dist <= known;
            bool seen = dist <= 1 || (inReach && dist + hidden <= reach && (!cone || MathF.Abs(AngleDiff(table.Angle[k], facing)) <= half));
            if (seen) for (int w = 0; w < waterCount; w++) if (places[waterPlaces[w]].Field == j) placeSeen[waterPlaces[w]] = true;

            if (eatsPlants && (knows || seen))
            {
                float onField = foodMap![j];
                if (knows) p.FoodSupply += onField * nutrition / life;
                float food = seen && onField > minFood ? onField / (1f + 0.25f * dist) : 0f;
                if (food > p.FoodScore) { p.FoodScore = food; p.FoodField = j; p.FoodYield = onField; }
            }
            if (seen)
            {
                if (carcass != null && p.CarcassField < 0 && carcass[j] >= Carcasses.Scraps) p.CarcassField = j;
                if (p.WaterField < 0 && drinkable[j] && (s.Swims || water[j] <= wade)) { p.WaterField = j; p.WaterDistance = dist; }
            }

            var here = creatures.At(j);
            if (here == null) continue;
            for (int oi = 0; oi < here.Count; oi++)
            {
                CreatureProbe.Count(CreatureCounter.PerceiveCreaturesChecked);
                var o = here[oi];
                if (o == c || !o.Alive) continue;
                var os = o.Species;
                bool same = ReferenceEquals(os, s);
                if (same && knows) p.Crowding++;
                // hinter dem Zaun ist es weder Beute noch Partner (ADR 0026)
                bool kept = o.Pen != null || o.LedBy != null;
                bool isPrey = !kept && eats != null && Array.IndexOf(eats, os.Id) >= 0;
                if (isPrey && knows) p.FoodSupply += os.PreyNutrition * renewal / life;
                // gesehen oder gehört: Bewegte Tiere sind rundum und durch Deckung hörbar, rennende weiter als gehende.
                // Wer unter dem Schnee lebt, ist dort unsichtbar und nur gedämpft zu hören (ADR 0022).
                bool buried = os.UnderSnow && snow[j] >= snowFrom;
                // Ansitzjäger (Waldkauz) streichen lautlos (ADR 0022)
                float loud = os.HuntStyle == HuntStyle.Ambush ? 0f : (o.Ran ? 1f : WalkLoudness) * (buried ? snowMuffle : 1f);
                if (!(seen && !buried) && !(o.MoveProgress < 1f && dist <= hear * loud)) continue;
                if (p.Threat == null && os.Diet.Prey is { } prey && Array.IndexOf(prey, s.Id) >= 0)
                { p.Threat = o; p.ThreatDistance = dist; }
                if (isPrey && p.Prey == null) { p.Prey = o; p.PreyDistance = dist; }
                if (villager && p.Livestock == null && os.Livestock && !kept) p.Livestock = o;
                if (p.Mate == null && same && !kept && o.Female != c.Female && o.IsAdult
                    && !(o.Female ? o.IsPregnant : c.IsPregnant) && o.FatherlessCooldown <= 0 && breeding)
                { p.Mate = o; p.MateDistance = dist; }
            }
        }
        CreatureProbe.End(CreaturePart.PerceiveSpiral, markSpiral);
        var markSmell = CreatureProbe.Begin();
        if (animal && c.Senses.Smell > 0f) Smell(world, c, ref p);
        CreatureProbe.End(CreaturePart.PerceiveSmell, markSmell);
        return p;
    }

    // ---------- Snapshot-Wahrnehmung (P1a, Option A) ----------

    /// <summary>Tiere, die diesen Tick entscheiden (Snapshot-Menge); je Tick neu gefüllt, ohne Allokation.</summary>
    private readonly List<Creature> _snapshotSet = new();
    /// <summary>Arten der Snapshot-Menge, zum Vorwärmen der Futterkarten (Cache-Fehlschläge seriell).</summary>
    private readonly HashSet<CreatureSpecies> _snapshotSpecies = new(ReferenceEqualityComparer.Instance);
    /// <summary>Deckungs-Summen und Trinkstellen-Indices, je Worker-Thread wiederverwendet.</summary>
    [ThreadStatic] private static float[]? _wOcc, _wCov;
    [ThreadStatic] private static int[]? _wWater;

    /// <summary>
    /// Wahrnimmt alle Tiere, die diesen Tick entscheiden (Cooldown passt), zu Tickbeginn parallel. Decide und
    /// Act bleiben seriell in alter Reihenfolge. Förmlinge bleiben am seriellen Pfad (PerceiveVillage schreibt
    /// unter anderem in die Dorfschronik). Die Wahrnehmung ist RNG-frei und je Tier unabhängig, das Ergebnis
    /// ist damit unabhängig von der Threadzahl und von der Verteilung der Tiere auf die Helfer.
    /// </summary>
    private void PerceiveSnapshot(World world, float timeOfDay)
    {
        var cs = world.Creatures;
        _snapshotSet.Clear();
        _snapshotSpecies.Clear();
        foreach (var c in cs.All)
        {
            c.HasSnapshot = false; // alte Snapshots verwerfen; nur frische aus dieser Phase zählen
            if (!c.Alive || c is Dorf.Foermling || c.DecisionCooldown > 1) continue;
            _snapshotSet.Add(c);
            _snapshotSpecies.Add(c.Species);
        }
        if (_snapshotSet.Count == 0) return;
        // Karten seriell vorwärmen: der Neuaufbau läuft auf gemeinsamen Caches und darf nicht parallel
        CoverMap(world);
        foreach (var s in _snapshotSpecies)
            if (s.Diet.Grazes) FoodMap(world, s);
        FieldParallel.ForEach(_snapshotSet.Count, k =>
        {
            var c = _snapshotSet[k];
            c.Snapshot = PerceiveSnapshotOne(world, c, timeOfDay);
            c.HasSnapshot = true;
        });
    }

    /// <summary>Ein Tier wahrnehmen mit je-Tier- und je-Worker-Puffern (ohne die geteilten Felder).</summary>
    private Perception PerceiveSnapshotOne(World world, Creature c, float timeOfDay)
    {
        int placeCount = c.Places.Count;
        bool[] seen = c.SeenBuffer ?? Array.Empty<bool>();
        if (seen.Length < placeCount) { seen = new bool[Math.Max(placeCount * 2, 16)]; c.SeenBuffer = seen; }
        int[] water = _wWater ?? Array.Empty<int>();
        if (water.Length < placeCount) water = new int[Math.Max(placeCount * 2, 16)];
        float[] occ = _wOcc ?? Array.Empty<float>();
        float[] cov = _wCov ?? Array.Empty<float>();
        var p = PerceiveCore(world, c, timeOfDay, ref seen, ref water, ref occ, ref cov);
        _wWater = water; _wOcc = occ; _wCov = cov;
        return p;
    }

    /// <summary>Riechschwelle bei Riechweite 0 (Konzentration, Einheit siehe <see cref="ScentField"/>).</summary>
    public float ScentUnit { get; set; } = 0.16f;
    /// <summary>
    /// Je so viele Felder Riechweite sinkt die Schwelle auf 1/e. Abgestimmt an einer Fahne bei mäßigem Wind (4 m/s): Ein
    /// Tier mit Riechweite 8 riecht ein mittelgroßes Tier etwa 8 Felder im Lee, eins mit Riechweite 4 etwa 3 Felder.
    /// </summary>
    public float ScentFalloff { get; set; } = 2.9f;

    /// <summary>Kleinste Konzentration, die dieses Lebewesen riecht.</summary>
    public float SmellThreshold(Creature c) => ScentUnit * MathF.Exp(-c.Senses.Smell * c.Senses.Practice / ScentFalloff);

    /// <summary>
    /// Riechen (Phase 4, ADR 0021): Beute, Gefahr und Aas auf dem eigenen Feld und den sechs Nachbarn, je über der eigenen
    /// Schwelle. Die vermutete Quelle liegt in Richtung der stärksten Nachbarn (Gefälle); ist das eigene Feld am stärksten,
    /// gegen den Wind. Der Abstand ist aus der Stärke geschätzt (schwach = weit) und darf falsch sein (Grundregel 2).
    /// </summary>
    private void Smell(World world, Creature c, ref Perception p)
    {
        var scent = world.Scent;
        if (scent.Channels == 0) return;
        float threshold = SmellThreshold(c);
        var s = c.Species;
        if (p.Prey == null && s.Diet.Hunts)
            (p.PreyScentField, p.PreyScent) = Source(world, c, scent.PreyChannels(s), threshold);
        if (p.Threat == null)
            (p.ThreatScentField, p.ThreatScent) = Source(world, c, scent.ThreatChannels(s), threshold);
        if (p.CarcassField < 0 && s.Diet.Hunts)
            (p.CarrionScentField, p.CarrionScent) = Source(world, c, scent.CarrionChannels, threshold);
        if (s.Marks) (p.ForeignMarkField, p.ForeignMark) = ForeignMark(world, c);
    }

    private (int Field, float Strength) Source(World world, Creature c, int[] channels, float threshold)
    {
        if (channels.Length == 0) return (-1, 0f);
        var scent = world.Scent;
        var t = world.Terrain;
        var nb = t.NeighborIndices;
        float here = scent.Sum(c.Field, channels), best = here;
        int dir = -1;
        for (int d = 0; d < 6; d++)
        {
            int j = nb[c.Field * 6 + d];
            if (j < 0) continue;
            float v = scent.Sum(j, channels);
            if (v > best) { best = v; dir = d; }
        }
        if (best < threshold) return (-1, 0f);
        if (dir < 0)
        {
            // eigenes Feld am stärksten: gegen den Wind, bei Stille ist die Quelle hier
            if (world.Ecology.Wind[c.Field] < 0.5f) return (c.Field, best);
            float from = world.Ecology.Weather.WindDirection + MathF.PI;
            dir = ((int)MathF.Round(from / (MathF.PI / 3f)) % 6 + 6) % 6;
        }
        int steps = Math.Clamp((int)MathF.Round(ScentFalloff * MathF.Log(ScentUnit / best)), 1, Math.Max(1, (int)MathF.Round(c.Senses.Smell)));
        var at = t.CoordOf(c.Field);
        int field = c.Field;
        for (int k = 0; k < steps; k++)
        {
            at = at.Neighbor(dir);
            var (col, row) = at.ToOffset();
            if (!t.InBounds(col, row)) break;
            int j = row * t.Width + col;
            if (t.Layers[j] <= TerrainGrid.WaterLayer) break;
            field = j;
        }
        return (field, best);
    }

    private float[] _occ = Array.Empty<float>(), _cov = Array.Empty<float>();

    /// <summary>Sinne eines Lebewesens in diesem Augenblick (Phase 2): Sicht bei Tag und jetzt, Gehör, Kegel.</summary>
    private readonly record struct SenseView(bool Animal, float DayRange, float Reach, float Hear, float Half)
    {
        public bool Cone => Half < MathF.PI;
    }

    private SenseView ViewOf(Creature c, float timeOfDay)
    {
        bool animal = c is not Dorf.Foermling;
        var sn = c.Senses;
        float dayRange = sn.SightRange(c.Species);
        float reach = animal ? dayRange * LightFactor(c.Species.Activity, Daylight(timeOfDay)) : dayRange;
        return new SenseView(animal, dayRange, reach, animal ? sn.HearingRange : 0f, animal ? sn.HalfAngle : MathF.PI);
    }

    /// <summary>
    /// Nimmt <paramref name="o"/> ein Geschehen auf <paramref name="field"/> wahr? Nach denselben Regeln wie
    /// <see cref="Perceive"/>: Sichtweite nach Licht, Kegel um die Blickrichtung, Deckung dazwischen; ist es laut (Kampf,
    /// Rennen), auch gehört, rundum und durch Deckung. Für Ereignisse wie einen Riss (Gefahrenort, Grundregel 1, ADR 0020).
    /// </summary>
    internal bool Perceives(World world, Creature o, int field, float timeOfDay, bool loud)
    {
        var t = world.Terrain;
        int dist = t.CoordOf(o.Field).DistanceTo(t.CoordOf(field));
        if (dist <= 1) return true;
        var view = ViewOf(o, timeOfDay);
        if (loud && dist <= view.Hear) return true;
        return SeesField(world, o, field, timeOfDay, view);
    }

    /// <summary>
    /// Sieht <paramref name="c"/> das Feld <paramref name="field"/> jetzt? Sichtweite nach Licht, Kegel um die
    /// Blickrichtung, Deckung dazwischen (wie in <see cref="Perceive"/>).
    /// </summary>
    private bool SeesField(World world, Creature c, int field, float timeOfDay, in SenseView view)
    {
        var t = world.Terrain;
        int dist = t.CoordOf(c.Field).DistanceTo(t.CoordOf(field));
        if (dist <= 1) return true;
        if (dist > view.Reach) return false;
        int width = t.Width, col0 = c.Field % width, row0 = c.Field / width;
        int tcol = field % width, trow = field / width;
        var table = SightTable.Get(dist, row0 & 1);
        var cover = view.Animal ? CoverMap(world) : null;
        int n = table.Steps.Length;
        if (_occW.Length < n) { _occW = new float[n]; _covW = new float[n]; }
        var occ = _occW; var cov = _covW;
        occ[0] = cov[0] = 0f;
        for (int k = 0; k < n; k++)
        {
            var step = table.Steps[k];
            int col = col0 + step.DCol, row = row0 + step.DRow;
            int j = (uint)col < (uint)width && (uint)row < (uint)t.Height ? row * width + col : -1;
            float hidden = 0f;
            if (cover != null && k > 0)
            {
                int a = table.InnerA[k], b = table.InnerB[k];
                hidden = b < 0 ? occ[a] + cov[a] : 0.5f * (occ[a] + cov[a] + occ[b] + cov[b]);
                occ[k] = hidden;
                cov[k] = j >= 0 ? cover[j] * CoverCost : 0f;
            }
            if (col != tcol || row != trow) continue;
            return dist + hidden <= view.Reach && (!view.Cone || MathF.Abs(AngleDiff(table.Angle[k], c.Facing)) <= view.Half);
        }
        return false;
    }

    /// <summary>
    /// Nimmt <paramref name="c"/> das Lebewesen <paramref name="o"/> jetzt wahr (ADR 0024, Grundregel 1)? Nach denselben
    /// Sinnen wie <see cref="Perceive"/>: eigenes Feld und Nachbarn, Sichtkegel nach Licht und Deckung, Gehör nach
    /// Lautstärke (unter Schnee gedämpft, Ansitzjäger lautlos), Geruch an der Nase (eigenes Feld und Nachbarn). Ein totes
    /// Lebewesen ist nicht mehr da. Zwischen zwei Entscheidungen prüfen Verfolger und Fliehende so vor jedem Schritt.
    /// </summary>
    internal bool PerceivesCreature(World world, Creature c, Creature o, float timeOfDay)
    {
        if (o == c || !o.Alive) return false;
        var t = world.Terrain;
        int dist = t.CoordOf(c.Field).DistanceTo(t.CoordOf(o.Field));
        if (dist <= 1) return true;
        var view = ViewOf(c, timeOfDay);
        var os = o.Species;
        bool buried = os.UnderSnow && world.Ecology.Snow[o.Field] >= HiddenUnderSnowFrom;
        float loud = os.HuntStyle == HuntStyle.Ambush ? 0f : (o.Ran ? 1f : WalkLoudness) * (buried ? SnowMuffle : 1f);
        if (o.MoveProgress < 1f && dist <= view.Hear * loud) return true;
        if (!buried && view.Reach > 1f && SeesField(world, c, o.Field, timeOfDay, view)) return true;
        // Geruch an der Nase: Der Kanal der Art von o liegt über der eigenen Schwelle; Tiere riechen nur ihre Beute und
        // ihre Fressfeinde (wie in Smell)
        if (c is not Dorf.Foermling && c.Senses.Smell > 0f && world.Scent.Channels > 0)
        {
            var scent = world.Scent;
            int ch = scent.ChannelOf(os);
            if (ch < 0) return false;
            bool prey = c.Species.Diet.Prey is { } eats && Array.IndexOf(eats, os.Id) >= 0;
            bool threat = os.Diet.Prey is { } hunts && Array.IndexOf(hunts, c.Species.Id) >= 0;
            if (!prey && !threat) return false;
            float threshold = SmellThreshold(c), best = scent.At(c.Field, ch);
            var nb = t.NeighborIndices;
            for (int d = 0; d < 6 && best < threshold; d++)
            {
                int j = nb[c.Field * 6 + d];
                if (j >= 0) best = Math.Max(best, scent.At(j, ch));
            }
            if (best >= threshold) return true;
        }
        return false;
    }

    private float[] _occW = Array.Empty<float>(), _covW = Array.Empty<float>();

    /// <summary>Ein Feld voll dichtem Wald kostet so viele Felder Sichtweite (Phase 2).</summary>
    public float CoverCost { get; set; } = 1f;
    /// <summary>Ein gehendes Tier ist so weit hörbar wie ein rennendes mal diesem Anteil; ein ruhendes gar nicht.</summary>
    public float WalkLoudness { get; set; } = 0.5f;
    /// <summary>Ab dieser Schneedecke ist ein Tier, das unter dem Schnee lebt, nicht mehr zu sehen (ADR 0022).</summary>
    public float HiddenUnderSnowFrom { get; set; } = 0.3f;
    /// <summary>So viel der Hörweite bleibt für ein Tier, das sich unter dem Schnee bewegt.</summary>
    public float SnowMuffle { get; set; } = 0.7f;
    /// <summary>Sicht bei Nacht als Anteil der Tagsicht: Tagtiere, Dämmerungstiere; Nachttiere sehen tags so viel.</summary>
    public float DayAnimalNightSight { get; set; } = 1f / 3f;
    public float DuskAnimalNightSight { get; set; } = 0.6f;
    public float NightAnimalDaySight { get; set; } = 0.8f;
    /// <summary>So oft schaut sich ein stehendes Tier bei einer Entscheidung um (neue Blickrichtung).</summary>
    public float LookAroundChance { get; set; } = 0.5f;
    /// <summary>Streuung der Sinneswerte je Lebewesen (±, Anteil des Artwerts).</summary>
    public float SenseSpread { get; set; } = 0.1f;

    /// <summary>Helligkeit 0 (Nacht) .. 1 (Tag), mit Dämmerung um 6 und 18 Uhr.</summary>
    public static float Daylight(float timeOfDay)
    {
        float sun = MathF.Sin((timeOfDay - 0.25f) * 2 * MathF.PI); // 1 Mittag, -1 Mitternacht
        return Math.Clamp(0.5f + 1.5f * sun, 0f, 1f);
    }

    /// <summary>Anteil der Tagsicht, den eine Art bei dieser Helligkeit hat.</summary>
    public float LightFactor(ActivityTime activity, float daylight) => activity switch
    {
        ActivityTime.Day => DayAnimalNightSight + (1f - DayAnimalNightSight) * daylight,
        ActivityTime.Dusk => DuskAnimalNightSight + (1f - DuskAnimalNightSight) * daylight,
        ActivityTime.Night => 1f - (1f - NightAnimalDaySight) * daylight,
        _ => 1f,
    };

    /// <summary>Winkelunterschied a − b, gefaltet auf −π..π.</summary>
    internal static float AngleDiff(float a, float b)
    {
        float d = a - b;
        return d - 2f * MathF.PI * MathF.Round(d / (2f * MathF.PI));
    }

    private float[] _cover = Array.Empty<float>();
    private long _coverTick = long.MinValue;

    /// <summary>
    /// <see cref="Cover(World, int)"/> für alle Felder (Dichte der Gehölze, wie beim Verstecken vor Jägern), für das Sehen
    /// (Phase 2). Alle <see cref="FoodMapTicks"/> Ticks neu berechnet.
    /// </summary>
    public float[] CoverMap(World world)
    {
        CreatureProbe.Count(CreatureCounter.CoverMapCalls);
        int n = world.Terrain.FieldCount;
        if (_cover.Length == n && world.Tick - _coverTick < FoodMapTicks && world.Tick >= _coverTick) return _cover;
        var mark = CreatureProbe.Begin();
        if (_cover.Length != n) _cover = new float[n];
        var cover = _cover;
        var plants = world.Ecology.Plants;
        var weight = plants.Select(pl => pl.Species.Stratum == Oekosystem.Stratum.Canopy ? 1f : 0f).ToArray();
        FieldParallel.For(n, (start, end) =>
        {
            for (int i = start; i < end; i++)
            {
                float sum = 0f;
                for (int k = 0; k < weight.Length; k++) if (weight[k] > 0f) sum += weight[k] * plants[k].Density[i];
                cover[i] = Math.Min(1f, sum);
            }
        });
        _coverTick = world.Tick;
        CreatureProbe.End(CreaturePart.CoverMapCompute, mark);
        CreatureProbe.Count(CreatureCounter.CoverMapRebuilds);
        return cover;
    }

    // Arten sind Records: Schlüssel nach Referenz, sonst hasht jeder Zugriff alle Felder samt Listen
    private readonly Dictionary<CreatureSpecies, float[]> _prefs = new(ReferenceEqualityComparer.Instance);

    /// <summary>Vorliebe der Art je Pflanzenart geteilt durch deren Fraßverlust, in der Reihenfolge von <c>Ecology.Plants</c> (einmal nachgeschlagen).</summary>
    private CreatureSpecies? _lastPrefsSpecies;
    private float[]? _lastPrefs;

    private float[] PrefsOf(World world, CreatureSpecies s)
    {
        var plants = world.Ecology.Plants;
        // Viele Aufrufe hintereinander für dieselbe Art: das Nachschlagen im Wörterbuch sparen
        if (ReferenceEquals(s, _lastPrefsSpecies) && _lastPrefs!.Length == plants.Count) return _lastPrefs;
        _lastPrefsSpecies = s;
        return _lastPrefs = PrefsLookup(plants, s);
    }

    private float[] PrefsLookup(List<Oekosystem.PlantPopulation> plants, CreatureSpecies s)
    {
        if (_prefs.TryGetValue(s, out var a) && a.Length == plants.Count) return a;
        a = new float[plants.Count];
        // Gehölze bieten je Dichte über der Fraßgrenze mehr Futter, als sie an Bestand verlieren (BrowseLoss)
        for (int k = 0; k < a.Length; k++) a[k] = (s.Diet.Plants?.GetValueOrDefault(plants[k].Species.Id) ?? 0f) / plants[k].Species.BrowseLoss;
        return _prefs[s] = a;
    }

    private readonly Dictionary<CreatureSpecies, (float[] Map, long Tick)> _foodMaps = new(ReferenceEqualityComparer.Instance);

    /// <summary>Wie viel Nahrung jedes Feld für eine Art bietet; alle <see cref="FoodMapTicks"/> Ticks neu berechnet.</summary>
    private float[] FoodMap(World world, CreatureSpecies s)
    {
        CreatureProbe.Count(CreatureCounter.FoodMapCalls);
        int n = world.Terrain.FieldCount;
        if (_foodMaps.TryGetValue(s, out var e) && e.Map.Length == n && world.Tick - e.Tick < FoodMapTicks && world.Tick >= e.Tick)
            return e.Map;
        var mark = CreatureProbe.Begin();
        var map = e.Map?.Length == n ? e.Map : new float[n];
        var prefs = PrefsOf(world, s);
        var plants = world.Ecology.Plants;
        FieldParallel.For(n, (start, end) => FillFoodMap(plants, prefs, map, start, end));
        if (s.Diet.EatsFish) AddFishFood(world, s, map);
        _foodMaps[s] = (map, world.Tick);
        CreatureProbe.End(CreaturePart.FoodMapCompute, mark);
        CreatureProbe.Count(CreatureCounter.FoodMapRebuilds);
        return map;
    }

    private float[] _fishValue = Array.Empty<float>();

    private readonly Dictionary<CreatureSpecies, float[]> _fishPrefs = new(ReferenceEqualityComparer.Instance);

    /// <summary>Vorliebe der Art je Fischart, in der Reihenfolge von <c>Ecology.Fish</c> (einmal nachgeschlagen).</summary>
    private float[] FishPrefs(Oekosystem.EcologyState eco, CreatureSpecies s)
    {
        if (_fishPrefs.TryGetValue(s, out var a) && a.Length == eco.Fish.Count) return a;
        a = new float[eco.Fish.Count];
        if (s.Diet.Fish != null)
            for (int k = 0; k < a.Length; k++) a[k] = s.Diet.Fish.GetValueOrDefault(eco.Fish[k].Species.Id);
        return _fishPrefs[s] = a;
    }

    /// <summary>Fisch (Vorliebe × Dichte über der Fanggrenze) in einem Feld.</summary>
    private static float FishValueAt(List<Oekosystem.FishPopulation> fish, float[] prefs, int i)
    {
        float sum = 0f;
        for (int k = 0; k < prefs.Length; k++)
        {
            if (prefs[k] <= 0f) continue;
            float above = fish[k].Density[i] - fish[k].Species.CatchFloor;
            if (above > 0f) sum += prefs[k] * above;
        }
        return sum;
    }

    /// <summary>
    /// Fische zur Nahrungskarte: Ein Feld, auf dem das Lebewesen stehen kann, bietet den Fisch des besten Felds
    /// unter sich selbst und seinen Nachbarn (fischen vom Ufer aus oder schwimmend).
    /// </summary>
    private void AddFishFood(World world, CreatureSpecies s, float[] map)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        int n = t.FieldCount;
        var prefs = FishPrefs(eco, s);
        if (_fishValue.Length != n) _fishValue = new float[n];
        var value = _fishValue;
        var fish = eco.Fish;
        FieldParallel.For(n, (start, end) => { for (int i = start; i < end; i++) value[i] = FishValueAt(fish, prefs, i); });
        var nb = t.NeighborIndices;
        var layers = t.Layers;
        var water = eco.WaterDepth;
        bool swims = s.Swims;
        float wade = WadeDepth;
        FieldParallel.For(n, (start, end) =>
        {
            for (int i = start; i < end; i++)
            {
                if (layers[i] <= TerrainGrid.WaterLayer || (!swims && water[i] > wade)) continue;
                float best = value[i];
                for (int k = 0; k < 6; k++) { int j = nb[i * 6 + k]; if (j >= 0 && value[j] > best) best = value[j]; }
                map[i] += best;
            }
        });
    }

    /// <summary>Bestes Fischfeld (eigenes oder Nachbar) und Fischart für diese Art, oder (-1, null).</summary>
    private (int Field, Oekosystem.FishPopulation? Pop, float Value) BestFish(World world, CreatureSpecies s, int field)
    {
        if (!s.Diet.EatsFish) return (-1, null, 0f);
        var t = world.Terrain;
        var nb = t.NeighborIndices;
        int bestField = -1;
        Oekosystem.FishPopulation? bestPop = null;
        float bestValue = 0f;
        for (int k = -1; k < 6; k++)
        {
            int j = k < 0 ? field : nb[field * 6 + k];
            if (j < 0) continue;
            foreach (var pop in world.Ecology.Fish)
            {
                CreatureProbe.Count(CreatureCounter.BestFishChecks);
                if (!s.Diet.Fish!.TryGetValue(pop.Species.Id, out float pref) || pref <= 0f) continue;
                float v = pref * (pop.Density[j] - pop.Species.CatchFloor);
                if (v > bestValue) { bestValue = v; bestField = j; bestPop = pop; }
            }
        }
        return (bestField, bestPop, bestValue);
    }

    /// <summary>Wie <see cref="FoodOn"/>, für einen ganzen Bereich von Feldern (Arten außen, gleiche Summenreihenfolge).</summary>
    private static void FillFoodMap(List<Oekosystem.PlantPopulation> plants, float[] prefs, float[] map, int start, int end)
    {
        for (int i = start; i < end; i++) map[i] = 0f;
        for (int k = 0; k < prefs.Length; k++)
        {
            if (prefs[k] <= 0f) continue;
            var density = plants[k].Density;
            float pref = prefs[k], floor = plants[k].Species.GrazeFloor;
            for (int i = start; i < end; i++)
            {
                float above = density[i] - floor;
                if (above > 0f) map[i] += pref * above;
            }
        }
    }

    /// <summary>So lange gilt eine Nahrungskarte; auf dem eigenen Feld wird beim Fressen genau gerechnet.</summary>
    public int FoodMapTicks { get; set; } = 25;

    private float FoodOn(World world, CreatureSpecies s, int field)
    {
        var plants = world.Ecology.Plants;
        var prefs = PrefsOf(world, s);
        float sum = 0;
        for (int k = 0; k < prefs.Length; k++)
        {
            if (prefs[k] <= 0f) continue;
            var pop = plants[k];
            float above = pop.Density[field] - pop.Species.GrazeFloor;
            if (above > 0f) sum += prefs[k] * above;
        }
        if (s.Diet.EatsFish)
        {
            var eco = world.Ecology;
            var fishPrefs = FishPrefs(eco, s);
            var nb = world.Terrain.NeighborIndices;
            float best = FishValueAt(eco.Fish, fishPrefs, field);
            for (int k = 0; k < 6; k++) { int j = nb[field * 6 + k]; if (j >= 0) best = Math.Max(best, FishValueAt(eco.Fish, fishPrefs, j)); }
            sum += best;
        }
        return sum;
    }
}
