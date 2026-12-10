using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Allgemeine Regeln für alle Lebewesen (ADR 0006/0007): Bedürfnisse wachsen, Wahrnehmung der Umgebung,
/// Wahl der Handlung mit dem höchsten Nutzen, Ausführen (bewegen, fressen, trinken, schlafen, fliehen,
/// jagen, paaren), Altern, Geburt und Tod.
/// </summary>
public sealed partial class CreatureSystem : ISimSystem
{
    private readonly SimRandom _rng;
    private readonly List<Creature> _born = new();

    public CreatureSystem(SimRandom rng, IActionEvaluator? evaluator = null)
    {
        _rng = rng;
        Evaluator = evaluator ?? new UtilityEvaluator();
    }

    public IActionEvaluator Evaluator { get; set; }
    public int DecisionInterval { get; set; } = 10;
    /// <summary>Ab diesem Wasserstand ist ein Feld für Nichtschwimmer unpassierbar.</summary>
    public float WadeDepth { get; set; } = 0.3f;
    /// <summary>Ab diesem Wasserstand gibt es auf einem Feld etwas zu trinken (Süßwasser, nicht das Meer).</summary>
    public float DrinkDepth { get; set; } = 0.01f;
    /// <summary>So weit wird beim Durst-Tod für das Log nach der nächsten Trinkstelle gesucht.</summary>
    private const int DrinkSearchSteps = 40;
    /// <summary>So viele Schichten kann ein Tier in einem Schritt hinauf oder hinab.</summary>
    public int MaxClimb { get; set; } = 2;

    private static readonly ActionKind[] Actions = Enum.GetValues<ActionKind>();
    /// <summary>Lebenstage je Kalendertag (siehe <see cref="Calendar.LifeScale"/>), für den laufenden Tick.</summary>
    private float _life = 1f;
    /// <summary>Kalendertage, die eine volle Fettreserve trägt: sie ist für magere Jahreszeiten da und wächst mit ihnen.</summary>
    private float ReserveDays(CreatureSpecies s) => s.ReserveDays / _life;

    public void Tick(World world)
    {
        var cs = world.Creatures;
        float dt = world.Calendar.DayFraction;
        _life = world.Calendar.LifeScale;
        float tod = world.Calendar.TimeOfDay(world.Tick);
        cs.RebuildIndex();
        // Trinkstellen nur alle paar Ticks neu bestimmen; Wasser ändert sich langsam
        if (_drinkable.Length != world.Terrain.FieldCount || world.Tick % 10 == 0) UpdateDrinkable(world);

        foreach (var c in cs.All)
        {
            if (!c.Alive) continue;
            UpdateBody(world, c, dt);
            if (!c.Alive) continue;

            if (--c.DecisionCooldown <= 0)
            {
                Decide(world, c, tod);
                c.DecisionCooldown = DecisionInterval + c.Id % 4;
            }
            Act(world, c, dt);
            AdvanceStep(c);
        }

        // Tote entfernen, Neugeborene aufnehmen
        for (int i = cs.All.Count - 1; i >= 0; i--)
        {
            var c = cs.All[i];
            if (c.Alive) continue;
            cs.All.RemoveAt(i);
            cs.RecentDeaths.AddFirst(c);
            var key = (c.Species.Id, c.Cause);
            cs.DeathCounts[key] = cs.DeathCounts.GetValueOrDefault(key) + 1;
            if (cs.RecentDeaths.Count > 50) cs.RecentDeaths.RemoveLast();
        }
        foreach (var b in _born) cs.BirthCounts[b.Species.Id] = cs.BirthCounts.GetValueOrDefault(b.Species.Id) + 1;
        cs.All.AddRange(_born);
        _born.Clear();
    }

    // ---------- Körper: Bedürfnisse, Gesundheit, Alter, Schwangerschaft ----------

    private void UpdateBody(World world, Creature c, float dt)
    {
        var s = c.Species;
        float temp = world.Ecology.Temperature[c.Field];
        // Kälte kostet Energie (mehr Hunger); unter der Kältegrenze der Art schadet sie direkt.
        float chill = Math.Max(0f, 0.3f - temp) * 0.5f;
        float cold = Math.Max(0f, s.ColdTolerance - temp) * 5f;

        float life = dt * world.Calendar.LifeScale; // Alter, Tragzeit und Erholung laufen auf der Lebensuhr
        c.Age += life;
        float burn = s.HungerRate * (1f + chill) * (c.Action == ActionKind.Sleep ? 0.5f : 1f) * dt;
        // Fettreserve: ist das Tier hungrig, zehrt es zuerst von ihr (über magere Zeiten wie den Spätwinter)
        if (c.Hunger >= ReserveUseFrom && c.Reserve > 0f)
        {
            float use = Math.Min(c.Reserve, burn / (s.HungerRate * ReserveDays(s)));
            c.Reserve -= use;
            burn -= use * s.HungerRate * ReserveDays(s);
        }
        c.Hunger = Math.Min(1f, c.Hunger + burn);
        c.Thirst = Math.Min(1f, c.Thirst + s.ThirstRate * dt);
        if (c.Action != ActionKind.Sleep) c.Tiredness = Math.Min(1f, c.Tiredness + s.TirednessRate * dt);
        if (c.FatherlessCooldown > 0) c.FatherlessCooldown -= life;
        if (c.HuntCooldown > 0) c.HuntCooldown -= dt;

        float damage = 0;
        if (c.Hunger >= 1f) damage += 0.8f;
        if (c.Thirst >= 1f) damage += 1.2f;
        damage += cold;
        c.Health = damage > 0 ? c.Health - damage * dt : Math.Min(1f, c.Health + 0.3f * dt);

        if (c.Health <= 0f)
        {
            var cause = c.Thirst >= 1f ? DeathCause.Thirst : c.Hunger >= 1f ? DeathCause.Hunger : DeathCause.Cold;
            // Die Suche nach Wasser liest nur und läuft nur, wenn das Log das Thema schreibt
            string? note = null;
            if (cause == DeathCause.Thirst && world.Log.On(c is Dorf.Foermling ? LogTopic.Dorf : LogTopic.Tiere))
            {
                int distance = DrinkDistance(world, c.Field, DrinkSearchSteps);
                note = distance < 0 ? $"kein Wasser im Umkreis von {DrinkSearchSteps} Feldern" : $"nächstes Wasser {distance} Felder";
            }
            Kill(world, c, cause, note: note);
            return;
        }
        if (c.Age >= c.LifeSpan) { Kill(world, c, DeathCause.Age); return; }

        if (c.IsPregnant)
        {
            c.PregnantDays += life;
            if (c.PregnantDays >= s.Gestation)
            {
                int n = _rng.Range(s.Litter[0], s.Litter[1] + 1);
                for (int k = 0; k < n; k++)
                {
                    var young = Spawn(world, s, c.Field, 0f);
                    young.KnownWater = c.KnownWater; // Junge kennen das Wasser der Mutter
                    _born.Add(young);
                }
                c.PregnantDays = -1f;
                c.FatherlessCooldown = s.Gestation; // Erholung nach der Geburt
            }
        }
    }

    private static void Kill(World world, Creature c, DeathCause cause, Creature? by = null, string? note = null)
    {
        // Das Boot treibt zurück an seinen Liegeplatz (vereinfacht), damit andere es weiter benutzen können
        if (c is Dorf.Foermling { Boat: not null } inBoat) LeaveBoat(world, inBoat);
        c.Cause = cause;
        c.DiedAtTick = world.Tick;
        var topic = c is Dorf.Foermling ? LogTopic.Dorf : LogTopic.Tiere;
        if (world.Log.On(topic)) world.Log.Write(world, topic, $"{Who(c)} {CauseText(cause)}{(by != null ? $" von {Who(by)}" : "")} · {State(c)}{(note != null ? $" · {note}" : "")}");
    }

    /// <summary>Name und Nummer für das Log, z. B. "Feldhase #812" oder "Förmling Kip #3".</summary>
    internal static string Who(Creature c) => c is Dorf.Foermling f ? $"Förmling {f.Name} #{c.Id}" : $"{c.Species.Name} #{c.Id}";

    private static string CauseText(DeathCause cause) => cause switch
    {
        DeathCause.Hunger => "verhungert", DeathCause.Thirst => "verdurstet", DeathCause.Cold => "erfroren",
        DeathCause.Age => "an Altersschwäche gestorben", DeathCause.Eaten => "gefressen", _ => "gestorben",
    };

    /// <summary>Zustand eines Lebewesens in einer Zeile: Alter, Bedürfnisse, Reserve, Ort, Handlung.</summary>
    internal static string State(Creature c) =>
        $"Alter {EventLog.Num(c.Age, "0.0")} LT ({(c.Female ? "w" : "m")}), Hunger {EventLog.Num(c.Hunger)}, Durst {EventLog.Num(c.Thirst)}, " +
        $"Müdigkeit {EventLog.Num(c.Tiredness)}, Reserve {EventLog.Num(c.Reserve)}, Gesundheit {EventLog.Num(c.Health)}, Feld {c.Field}, tat {c.Action}";

    /// <summary>Erzeugt ein Lebewesen; Lebensdauer individuell um ±20 % gestreut.</summary>
    public Creature Spawn(World world, CreatureSpecies s, int field, float ageDays)
    {
        var c = new Creature(world.Creatures.NextId++, s, field, _rng.NextDouble() < 0.5, ageDays)
        {
            LifeSpan = s.MaxAge * (0.8f + 0.4f * (float)_rng.NextDouble()),
            Hunger = 0.2f, Thirst = 0.2f, Reserve = 0.5f, Tiredness = (float)_rng.NextDouble() * 0.5f,
            DecisionCooldown = _rng.Range(0, DecisionInterval),
        };
        return c;
    }

    /// <summary>
    /// Höchstens so viele Schritte liegt das Startfeld eines Tiers von der nächsten Trinkstelle entfernt.
    /// Gibt es für eine Art kein solches Feld, startet sie wie früher auf allen passenden Feldern.
    /// </summary>
    public int StartWaterSteps { get; set; } = 6;

    /// <summary>
    /// Startbestand gemäß "start" der Arten (Anzahl je 2000 Landfelder), auf zufälligen passenden Feldern in
    /// Wassernähe (<see cref="StartWaterSteps"/>). Ohne das verdursteten Tausende Tiere im ersten Sommer, meist mehr
    /// als 10 Felder vom Wasser entfernt (docs/messungen/2026-12-10-durst-sommer.md).
    /// </summary>
    public void Populate(World world, IEnumerable<CreatureSpecies> species)
    {
        var t = world.Terrain;
        float area = Enumerable.Range(0, t.FieldCount).Count(i => t.Layers[i] > 0) / 2000f;
        var distances = DrinkDistanceMap(world, StartWaterSteps);
        foreach (var s in species)
        {
            var fields = Enumerable.Range(0, t.FieldCount).Where(i => t.Layers[i] > 0 && s.LivesAt(t.Elevation(i)) && !world.Building.IsBlocked(t, i)).ToList();
            if (fields.Count == 0) continue;
            var nearWater = fields.Where(i => distances[i] >= 0).ToList();
            if (nearWater.Count > 0) fields = nearWater;
            for (int k = 0, count = (int)MathF.Round(s.Start * area); k < count; k++)
            {
                int f = fields[_rng.Range(0, fields.Count)];
                world.Creatures.All.Add(Spawn(world, s, f, s.Maturity + (float)_rng.NextDouble() * s.MaxAge * 0.4f));
            }
        }
    }

    // ---------- Wahrnehmen und Entscheiden ----------

    public Perception Perceive(World world, Creature c, float timeOfDay)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        var s = c.Species;
        var p = new Perception
        {
            FoodField = -1, WaterField = -1, ThreatDistance = int.MaxValue, PreyDistance = int.MaxValue,
            MateDistance = int.MaxValue, WaterDistance = int.MaxValue,
            Temperature = eco.Temperature[c.Field],
            // bei Kälte ruhen Tiere mehr (Winterruhe entsteht aus dieser Regel)
            Wakefulness = s.Wakefulness(timeOfDay) * (eco.Temperature[c.Field] < 0.2f ? 0.5f : 1f),
        };
        if (_drinkable.Length != t.FieldCount) UpdateDrinkable(world);
        bool eatsPlants = s.Diet.Grazes; // Bewuchs oder Fische
        var foodMap = eatsPlants ? FoodMap(world, s) : null;
        float nutrition = s.Diet.Nutrition, life = _life, wade = WadeDepth, minFood = MinFoodFor(c), renewal = PreyRenewal;
        var eats = s.Diet.Prey;
        bool breeding = Array.IndexOf(s.BreedingSeasons, world.Date.Season) >= 0; // ändert sich nicht während der Suche
        var water = eco.WaterDepth;
        var layers = t.Layers;
        var drinkable = _drinkable;
        int width = t.Width, height = t.Height;
        int col0 = c.Field % width, row0 = c.Field / width;
        var creatures = world.Creatures;

        // Spirale von innen nach außen, gleich als Rasterversatz (siehe HexCoord.SpiralSteps)
        foreach (var step in HexCoord.SpiralSteps(s.Perception, row0 & 1))
        {
            int col = col0 + step.DCol, row = row0 + step.DRow;
            if ((uint)col >= (uint)width || (uint)row >= (uint)height) continue;
            int j = row * width + col;
            if (layers[j] <= TerrainGrid.WaterLayer) continue;
            int dist = step.Distance;

            if (eatsPlants)
            {
                float onField = foodMap![j];
                p.FoodSupply += onField * nutrition / life;
                float food = onField > minFood ? onField / (1f + 0.25f * dist) : 0f;
                if (food > p.FoodScore) { p.FoodScore = food; p.FoodField = j; }
            }
            if (p.WaterField < 0 && drinkable[j] && (s.Swims || water[j] <= wade)) { p.WaterField = j; p.WaterDistance = dist; }

            var here = creatures.At(j);
            if (here == null) continue;
            for (int oi = 0; oi < here.Count; oi++)
            {
                var o = here[oi];
                if (o == c || !o.Alive) continue;
                var os = o.Species;
                bool same = ReferenceEquals(os, s);
                if (same) p.Crowding++;
                if (p.Threat == null && os.Diet.Prey is { } prey && Array.IndexOf(prey, s.Id) >= 0)
                { p.Threat = o; p.ThreatDistance = dist; }
                if (eats != null && Array.IndexOf(eats, os.Id) >= 0)
                {
                    if (p.Prey == null) { p.Prey = o; p.PreyDistance = dist; }
                    p.FoodSupply += os.PreyNutrition * renewal / life;
                }
                if (p.Mate == null && same && o.Female != c.Female && o.IsAdult
                    && !(o.Female ? o.IsPregnant : c.IsPregnant) && o.FatherlessCooldown <= 0 && breeding)
                { p.Mate = o; p.MateDistance = dist; }
            }
        }
        return p;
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
        int n = world.Terrain.FieldCount;
        if (_foodMaps.TryGetValue(s, out var e) && e.Map.Length == n && world.Tick - e.Tick < FoodMapTicks && world.Tick >= e.Tick)
            return e.Map;
        var map = e.Map?.Length == n ? e.Map : new float[n];
        var prefs = PrefsOf(world, s);
        var plants = world.Ecology.Plants;
        FieldParallel.For(n, (start, end) => FillFoodMap(plants, prefs, map, start, end));
        if (s.Diet.EatsFish) AddFishFood(world, s, map);
        _foodMaps[s] = (map, world.Tick);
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

    private readonly float[] _scores = new float[Enum.GetValues<ActionKind>().Length];

    /// <summary>Wechsel der Handlung eines Förmlings mit den drei besten Nutzenwerten und dem, was er wahrnimmt.</summary>
    private void LogDecision(World world, Dorf.Foermling f, ActionKind best, in Perception p)
    {
        var top = Actions.Where(a => _scores[(int)a] > 0f).OrderByDescending(a => _scores[(int)a]).Take(3)
            .Select(a => $"{a} {EventLog.Num(_scores[(int)a])}");
        string seen = $"Futter {(p.FoodField >= 0 ? p.FoodField : "-")}, Wasser {(p.WaterField >= 0 ? p.WaterField : "-")}, " +
                      $"Lager {(p.StorageField >= 0 ? p.StorageField : "-")} ({EventLog.Num(p.StorageFoodPerHead, "0")} je Kopf), " +
                      $"Arbeit {(p.WorkField >= 0 ? p.WorkField : "-")}{(p.Threat != null ? $", Gefahr {Who(p.Threat)}" : "")}";
        world.Log.Write(world, LogTopic.Entscheidung,
            $"{Who(f)}: {f.Action} → {best} ({string.Join(", ", top)}) · Hunger {EventLog.Num(f.Hunger)}, Durst {EventLog.Num(f.Thirst)}, " +
            $"Müdigkeit {EventLog.Num(f.Tiredness)}, trägt {(f.Carried != null ? $"{EventLog.Num(f.CarriedAmount, "0.#")} {f.Carried.Name}" : "nichts")} · sieht {seen}");
    }

    private void Decide(World world, Creature c, float tod)
    {
        var p = Perceive(world, c, tod);
        var villager = c as Dorf.Foermling;
        if (villager != null) PerceiveVillage(world, villager, ref p);
        if (p.WaterField >= 0) c.KnownWater = p.WaterField;
        else if (c.KnownWater >= 0 && !CanDrinkAt(world, c.KnownWater) && c.KnownWater == c.Field) c.KnownWater = -1; // ausgetrocknet
        var best = ActionKind.Wander;
        float bestScore = float.MinValue;
        bool logIt = villager != null && world.Log.On(LogTopic.Entscheidung);
        foreach (var a in Actions)
        {
            float score = Evaluator.Score(c, a, p);
            if (logIt) _scores[(int)a] = score;
            if (score > bestScore) { bestScore = score; best = a; }
        }
        if (logIt && best != c.Action) LogDecision(world, villager!, best, p);
        c.Action = best;
        c.TargetCreature = null;
        c.TargetField = -1;
        switch (best)
        {
            case ActionKind.Flee: c.TargetCreature = p.Threat; break;
            case ActionKind.Hunt: c.TargetCreature = p.Prey; break;
            case ActionKind.Mate: c.TargetCreature = p.Mate; break;
            case ActionKind.Eat:
                // Förmlinge essen lieber frisch vom Strauch nebenan und schonen so das Lager
                bool bushNear = p.FoodField >= 0 && world.Terrain.CoordOf(p.FoodField).DistanceTo(world.Terrain.CoordOf(c.Field)) <= 3;
                c.TargetField = p.IsVillager && p.StackFoodField >= 0 && !bushNear ? p.StackFoodField : p.FoodField;
                break;
            case ActionKind.Gather: c.TargetField = p.FoodField; break;
            case ActionKind.Haul: c.TargetField = villager!.CarriedAmount > 0f ? p.StorageField : p.LooseStackField; break;
            case ActionKind.Walk: c.TargetField = villager!.MoveOrder; break;
            case ActionKind.Fish:
                c.TargetField = p.BoatFishField;
                villager!.FishDock = villager.Boat?.Dock ?? p.BoatDock;
                break;
            case ActionKind.Work:
                if (villager!.WorkPlot != p.WorkField || villager.WorkPlan != p.WorkPlan || villager.WorkBoat != p.WorkBoat) { villager.WorkProgress = 0f; villager.WorkSource = -1; }
                villager.WorkPlan = p.WorkPlan;
                villager.WorkBoat = p.WorkBoat;
                villager.WorkPlot = c.TargetField = p.WorkField;
                break;
            case ActionKind.Drink: c.TargetField = p.WaterField >= 0 ? p.WaterField : c.KnownWater; break;
        }
    }

    /// <summary>
    /// Süßwasser auf oder neben dem Feld: offenes Wasser auf Land (Rinnsal, Teich), oder sehr nasser Boden
    /// (Pfütze, Quellgrund). Am Teichufer trinkt ein Tier, ohne hineinzuwaten.
    /// </summary>
    public bool CanDrinkAt(World world, int field)
    {
        var t = world.Terrain;
        if (t.Layers[field] <= TerrainGrid.WaterLayer) return false;
        if (HasFreshWater(world, field) || world.Ecology.Moisture[field] >= WetSoil) return true;
        for (int d = 0; d < 6; d++)
        {
            int j = t.NeighborIndices[field * 6 + d];
            if (j >= 0 && t.Layers[j] > TerrainGrid.WaterLayer && HasFreshWater(world, j)) return true;
        }
        return false;
    }

    private bool HasFreshWater(World world, int field) => world.Ecology.WaterDepth[field] > DrinkDepth;

    /// <summary>
    /// Breitensuche über Landfelder: 0, wenn auf dem Feld selbst getrunken werden kann, sonst die kleinste
    /// Schrittzahl zu einem Feld mit <see cref="CanDrinkAt"/>, -1, wenn keines innerhalb von
    /// <paramref name="maxSteps"/> liegt. Nur lokale Daten, damit Tiere parallel gerechnet werden können.
    /// </summary>
    internal int DrinkDistance(World world, int field, int maxSteps)
    {
        if (CanDrinkAt(world, field)) return 0;
        var t = world.Terrain;
        var seen = new HashSet<int> { field };
        var queue = new Queue<int>();
        queue.Enqueue(field);
        for (int steps = 1; steps <= maxSteps && queue.Count > 0; steps++)
        {
            for (int n = queue.Count; n > 0; n--)
            {
                int current = queue.Dequeue();
                for (int d = 0; d < 6; d++)
                {
                    int next = t.NeighborIndices[current * 6 + d];
                    if (next < 0 || !seen.Add(next) || t.Layers[next] <= TerrainGrid.WaterLayer) continue; // nur über Land
                    if (CanDrinkAt(world, next)) return steps;
                    queue.Enqueue(next);
                }
            }
        }
        return -1;
    }

    /// <summary>
    /// Wie <see cref="DrinkDistance"/>, aber für alle Felder in einer Breitensuche mit allen Trinkstellen als Start:
    /// 0 auf Trinkfeldern, -1 auf Meer und weiter als <paramref name="maxSteps"/>. Gelaufen wird nur über Land.
    /// </summary>
    internal int[] DrinkDistanceMap(World world, int maxSteps)
    {
        var t = world.Terrain;
        var distances = new int[t.FieldCount];
        Array.Fill(distances, -1);
        var queue = new Queue<int>();
        for (int field = 0; field < t.FieldCount; field++)
        {
            if (!CanDrinkAt(world, field)) continue; // Meer ist nie Trinkstelle
            distances[field] = 0;
            queue.Enqueue(field);
        }
        for (int steps = 1; steps <= maxSteps && queue.Count > 0; steps++)
        {
            for (int n = queue.Count; n > 0; n--)
            {
                int current = queue.Dequeue();
                for (int d = 0; d < 6; d++)
                {
                    int next = t.NeighborIndices[current * 6 + d];
                    if (next < 0 || distances[next] >= 0 || t.Layers[next] <= TerrainGrid.WaterLayer) continue;
                    distances[next] = steps;
                    queue.Enqueue(next);
                }
            }
        }
        return distances;
    }

    private bool[] _drinkable = Array.Empty<bool>();

    private void UpdateDrinkable(World world)
    {
        int n = world.Terrain.FieldCount;
        if (_drinkable.Length != n) _drinkable = new bool[n];
        var drinkable = _drinkable;
        FieldParallel.For(n, (start, end) => { for (int i = start; i < end; i++) drinkable[i] = CanDrinkAt(world, i); });
    }

    /// <summary>So viel Nahrung (Vorliebe × Dichte) muss auf einem Feld sein, damit Förmlinge dort sammeln.</summary>
    public float MinFood { get; set; } = 0.15f;

    /// <summary>
    /// So viel Hunger muss ein Feld stillen können, damit ein Tier dort frisst. Kleine Tiere werden von wenig satt:
    /// dünnes Wintergras reicht einer Maus, einem Reh nicht.
    /// </summary>
    public float MinMeal { get; set; } = 0.3f;

    /// <summary>Mindestnahrung (Vorliebe × Dichte) auf einem Feld, ab der es sich für dieses Lebewesen lohnt.</summary>
    private float MinFoodFor(Creature c) =>
        c is Dorf.Foermling || c.Species.Diet.Nutrition <= 0f ? MinFood : MinMeal * _life / c.Species.Diet.Nutrition;

    /// <summary>Beutetiere vermehren sich nach: ein gesehenes Beutetier zählt so oft als Nahrung.</summary>
    public float PreyRenewal { get; set; } = 3f;

    /// <summary>Tage, die ein Jäger nach einem misslungenen Zugriff braucht, bevor er es wieder versucht.</summary>
    public float HuntRecovery { get; set; } = 0.15f;

    /// <summary>So stark senkt volle Deckung (dichtes Gehölz) die Erfolgschance eines Zugriffs.</summary>
    public float CoverHide { get; set; } = 0.6f;

    /// <summary>So stark senkt eine volle Schneedecke die Erfolgschance gegen Tiere, die unter dem Schnee leben.</summary>
    public float SnowHide { get; set; } = 0.8f;

    /// <summary>
    /// Erfolgschance eines Zugriffs: Geschick des Jägers, gemindert durch Gehölz als Deckung und, bei Tieren,
    /// die unter dem Schnee leben, durch die Schneedecke.
    /// </summary>
    public float HuntChance(World world, Creature hunter, Creature prey)
    {
        float chance = hunter.Species.HuntSkill * (1f - CoverHide * Cover(world, prey.Field));
        if (prey.Species.UnderSnow) chance *= 1f - SnowHide * world.Ecology.Snow[prey.Field];
        return chance;
    }

    /// <summary>Deckung eines Feldes 0..1: Dichte der Gehölze (Bäume, Sträucher).</summary>
    public static float Cover(World world, int field)
    {
        float sum = 0;
        foreach (var pop in world.Ecology.Plants)
            if (pop.Species.Stratum == Oekosystem.Stratum.Canopy) sum += pop.Density[field];
        return Math.Min(1f, sum);
    }

    /// <summary>Ab dieser Bodenfeuchte findet ein Tier genug zu trinken.</summary>
    public float WetSoil { get; set; } = 0.8f;

    // ---------- Handeln ----------

    private void Act(World world, Creature c, float dt)
    {
        if (c is Dorf.Foermling f && ActVillager(world, f, dt)) return;
        var s = c.Species;
        var eco = world.Ecology;
        switch (c.Action)
        {
            case ActionKind.Sleep:
                c.Tiredness = Math.Max(0f, c.Tiredness - 3f * dt);
                if (c.Tiredness <= 0f) c.DecisionCooldown = 0;
                break;

            case ActionKind.Drink:
                if (CanDrinkAt(world, c.Field))
                {
                    c.Thirst = Math.Max(0f, c.Thirst - 6f * dt);
                    if (c.Thirst <= 0.02f) c.DecisionCooldown = 0;
                }
                else if (c.TargetField >= 0) Step(world, c, c.TargetField, false);
                else SeekWater(world, c);
                break;

            case ActionKind.Eat:
                if (FoodOn(world, s, c.Field) > MinFoodFor(c)) Graze(world, c, dt);
                else if (c.TargetField >= 0 && c.TargetField != c.Field) { c.Heading = -1; Step(world, c, c.TargetField, false); }
                else Forage(world, c);
                break;

            case ActionKind.Flee:
                if (c.TargetCreature is { Alive: true } threat) StepAway(world, c, threat.Field);
                else c.DecisionCooldown = 0;
                break;

            case ActionKind.Hunt:
                if (c.TargetCreature is { Alive: true } prey)
                {
                    if (prey.Field == c.Field)
                    {
                        // Ein Zugriff pro Anlauf; Gehölz gibt der Beute Deckung. Misslingt er,
                        // entkommt die Beute und der Jäger muss sich erst erholen.
                        if (_rng.NextDouble() < HuntChance(world, c, prey))
                        {
                            Kill(world, prey, DeathCause.Eaten, c);
                            Feed(c, prey.Species.PreyNutrition / world.Calendar.LifeScale); // eine Beute reicht für gleich viele Lebenstage
                            c.Thirst = Math.Max(0f, c.Thirst - 0.3f);
                        }
                        else
                        {
                            c.HuntCooldown = HuntRecovery;
                            c.Tiredness = Math.Min(1f, c.Tiredness + 0.1f);
                            prey.DecisionCooldown = 0;
                        }
                        c.DecisionCooldown = 0;
                    }
                    else Step(world, c, prey.Field, true);
                }
                else Wander(world, c);
                break;

            case ActionKind.Mate:
                if (c.TargetCreature is { Alive: true } mate)
                {
                    if (mate.Field == c.Field || world.Terrain.CoordOf(mate.Field).DistanceTo(world.Terrain.CoordOf(c.Field)) <= 1)
                    {
                        var female = c.Female ? c : mate;
                        var male = c.Female ? mate : c;
                        if (!female.IsPregnant && female.FatherlessCooldown <= 0)
                        {
                            female.PregnantDays = 0f;
                            male.FatherlessCooldown = 2f;
                        }
                        c.DecisionCooldown = 0;
                    }
                    else Step(world, c, mate.Field, false);
                }
                else c.DecisionCooldown = 0;
                break;

            default:
                Wander(world, c);
                break;
        }
    }

    private void Graze(World world, Creature c, float dt)
    {
        var diet = c.Species.Diet;
        Oekosystem.PlantPopulation? best = null;
        float bestValue = 0;
        if (diet.Plants != null)
            foreach (var pop in world.Ecology.Plants)
            {
                if (!diet.Plants.TryGetValue(pop.Species.Id, out float pref)) continue;
                float v = pref / pop.Species.BrowseLoss * (pop.Density[c.Field] - pop.Species.GrazeFloor);
                if (v > bestValue) { bestValue = v; best = pop; }
            }
        var (fishField, fishPop, fishValue) = BestFish(world, c.Species, c.Field);
        if (fishPop != null && fishValue > bestValue)
        {
            // Fisch fangen, im eigenen Feld oder vom Ufer aus im Nachbarfeld (ADR 0015)
            var fd = fishPop.Density;
            float catchLife = world.Calendar.LifeScale;
            float caught = Math.Min(Math.Max(0f, fd[fishField] - fishPop.Species.CatchFloor), diet.EatRate * dt * catchLife);
            if (caught <= 0f) { c.DecisionCooldown = 0; return; }
            fd[fishField] -= caught;
            float fedFish = Feed(c, caught * diet.Nutrition / catchLife);
            c.Thirst = Math.Max(0f, c.Thirst - fedFish * 0.4f); // frischer Fisch enthält Wasser, wie frische Pflanzen
            if (c.Hunger <= 0.02f) c.DecisionCooldown = 0;
            return;
        }
        if (best == null) { c.DecisionCooldown = 0; return; }
        // Wurzeln, Stämme und Reste bleiben stehen, damit der Bewuchs nachwachsen kann
        var density = best.Density;
        // Bewuchs ist Lebensuhr-Menge: am Tag frisst das Tier gleich satt, nimmt aber nur den Anteil eines Lebenstags weg
        float life = world.Calendar.LifeScale;
        // Gehölze geben mehr her, als sie an Bestand verlieren (Knospen, Früchte, Nüsse): BrowseLoss < 1
        float loss = best.Species.BrowseLoss;
        float take = Math.Min(Math.Max(0f, density[c.Field] - best.Species.GrazeFloor) / loss, diet.EatRate * dt * life);
        if (take <= 0f) { c.DecisionCooldown = 0; return; }
        density[c.Field] = Math.Max(best.Species.GrazeFloor, density[c.Field] - take * loss);
        float fed = Feed(c, take * diet.Nutrition / life);
        c.Thirst = Math.Max(0f, c.Thirst - fed * 0.4f); // frische Pflanzen enthalten etwas Wasser
        if (c.Hunger <= 0.02f) c.DecisionCooldown = 0;
    }

    /// <summary>Ab diesem Hunger zehrt ein Tier von seiner Fettreserve.</summary>
    public float ReserveUseFrom { get; set; } = 0.5f;

    /// <summary>Anteil überschüssiger Nahrung, der als Fett angesetzt wird.</summary>
    public float ReserveGain { get; set; } = 0.5f;

    /// <summary>Stillt Hunger; was darüber hinausgeht, wird zum Teil als Fettreserve angesetzt. Gibt den gestillten Hunger zurück.</summary>
    private float Feed(Creature c, float amount)
    {
        float fed = Math.Min(c.Hunger, amount);
        c.Hunger -= fed;
        float extra = (amount - fed) * ReserveGain;
        if (extra > 0) c.Reserve = Math.Min(1f, c.Reserve + extra / (c.Species.HungerRate * ReserveDays(c.Species)));
        return fed;
    }

    // ---------- Bewegung ----------

    private bool CanEnter(World world, Creature c, int from, int to)
    {
        // Im Boot: nur befahrbares Wasser und zurück an den Liegeplatz (ADR 0015)
        if (c is Dorf.Foermling { Boat: { } boat }) return to >= 0 && (to == boat.Dock || Dorf.Boat.IsWater(world, to));
        var t = world.Terrain;
        if (to < 0 || t.Layers[to] <= TerrainGrid.WaterLayer) return false;
        var b = world.Building;
        bool villager = c is Dorf.Foermling;
        if (!villager && b.IsBlocked(t, to)) return false; // Tiere: um Häuser herum
        if (b.Sites.Count > 0)
            for (int d = 0; d < 6; d++)
            {
                if (t.NeighborIndices[from * 6 + d] != to) continue;
                byte cross = b.Crossing(from, d);
                // Wände versperren; Förmlinge gehen durch Türen, Tiere nicht
                if (cross != 0 && !(villager && (cross & Bauen.BuildingState.DoorBit) != 0)) return false;
                break;
            }
        if (!c.Species.Swims && world.Ecology.WaterDepth[to] > WadeDepth) return false;
        if (Math.Abs(t.Layers[to] - t.Layers[from]) > MaxClimb) return false;
        float e = t.Elevation(to);
        return e >= c.Species.Elevation[0] - 0.1f && e <= c.Species.Elevation[1] + 0.1f;
    }

    private void Step(World world, Creature c, int target, bool run)
    {
        if (c is Dorf.Foermling f) { StepOnPath(world, f, target, run); return; } // Förmlinge planen ihren Weg
        if (c.StepCooldown > 0) return;
        var t = world.Terrain;
        var goal = t.CoordOf(target);
        int best = -1, bestDist = int.MaxValue;
        int start = _rng.Range(0, 6);
        for (int k = 0; k < 6; k++)
        {
            int d = (start + k) % 6;
            int j = t.NeighborIndices[c.Field * 6 + d];
            if (!CanEnter(world, c, c.Field, j)) continue;
            int dist = t.CoordOf(j).DistanceTo(goal);
            if (dist < bestDist) { bestDist = dist; best = j; }
        }
        if (best >= 0 && bestDist <= t.CoordOf(c.Field).DistanceTo(goal)) MoveTo(c, best, run);
        else Wander(world, c); // Hindernis: seitlich ausweichen
    }

    private void StepAway(World world, Creature c, int danger)
    {
        if (c.StepCooldown > 0) return;
        var t = world.Terrain;
        var threat = t.CoordOf(danger);
        int best = -1, bestDist = -1;
        for (int d = 0; d < 6; d++)
        {
            int j = t.NeighborIndices[c.Field * 6 + d];
            if (!CanEnter(world, c, c.Field, j)) continue;
            int dist = t.CoordOf(j).DistanceTo(threat);
            if (dist > bestDist) { bestDist = dist; best = j; }
        }
        if (best >= 0) MoveTo(c, best, true);
    }

    private void Wander(World world, Creature c)
    {
        if (c.StepCooldown > 0) return;
        if (_rng.NextDouble() < 0.6) { c.StepCooldown = c.Species.StepTicks; c.LastStepTicks = c.StepCooldown; return; } // verweilen
        int j = world.Terrain.NeighborIndices[c.Field * 6 + _rng.Range(0, 6)];
        if (CanEnter(world, c, c.Field, j)) MoveTo(c, j, false);
    }

    /// <summary>Wie oft (je Schritt) ein suchendes Tier seine Richtung zufällig ändert.</summary>
    public float ForageTurn { get; set; } = 0.15f;

    /// <summary>
    /// Futtersuche ohne Futter in Sicht: zügig in eine Richtung ziehen, nur ab und zu abbiegen. So erreicht ein
    /// hungriges Tier neue Weiden, statt auf der abgefressenen Fläche umherzutappen.
    /// </summary>
    private void Forage(World world, Creature c)
    {
        if (c.StepCooldown > 0) return;
        var nb = world.Terrain.NeighborIndices;
        if (c.Heading < 0 || _rng.NextDouble() < ForageTurn) c.Heading = _rng.Range(0, 6);
        // geradeaus, sonst leicht links oder rechts, sonst eine neue Richtung
        int side = _rng.NextDouble() < 0.5 ? 1 : 5;
        foreach (int turn in stackalloc int[] { 0, side, 6 - side, 2, 4, 3 })
        {
            int d = (c.Heading + turn) % 6;
            int j = nb[c.Field * 6 + d];
            if (!CanEnter(world, c, c.Field, j)) continue;
            c.Heading = d;
            MoveTo(c, j, false);
            return;
        }
        c.Heading = -1;
        c.StepCooldown = c.Species.StepTicks; c.LastStepTicks = c.StepCooldown; // eingeschlossen: warten
    }

    /// <summary>
    /// Durst ohne bekanntes Wasser: bergab gehen, denn Wasser sammelt sich unten. Auf den niedrigsten betretbaren
    /// Nachbarn, der tiefer liegt (bei Gleichstand die erste Richtung); in Mulde oder Ebene weiter wie
    /// <see cref="Forage"/>. Vorher wanderten solche Tiere zufällig und fanden im Sommer kaum Wasser.
    /// </summary>
    internal void SeekWater(World world, Creature c)
    {
        if (c.StepCooldown > 0) return;
        var nb = world.Terrain.NeighborIndices;
        var heights = world.Terrain.Heights;
        float bestHeight = heights[c.Field];
        int best = -1, bestDir = -1;
        for (int d = 0; d < 6; d++)
        {
            int j = nb[c.Field * 6 + d];
            if (j < 0 || heights[j] >= bestHeight || !CanEnter(world, c, c.Field, j)) continue;
            bestHeight = heights[j];
            best = j;
            bestDir = d;
        }
        if (best < 0) { Forage(world, c); return; }
        c.Heading = bestDir;
        MoveTo(c, best, false);
    }

    private static void MoveTo(Creature c, int field, bool run)
    {
        c.PreviousField = c.Field;
        c.Field = field;
        c.StepCooldown = run ? Math.Max(1, c.Species.StepTicks / 2) : c.Species.StepTicks;
        c.LastStepTicks = c.StepCooldown;
        c.MoveProgress = 0f;
    }

    private static void AdvanceStep(Creature c)
    {
        if (c.StepCooldown > 0) c.StepCooldown--;
        c.MoveProgress = c.LastStepTicks > 0 ? 1f - (float)c.StepCooldown / c.LastStepTicks : 1f;
        if (c.MoveProgress >= 1f) c.PreviousField = c.Field;
    }
}
