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
    /// <summary>So viele Schichten kann ein Tier in einem Schritt hinauf oder hinab.</summary>
    public int MaxClimb { get; set; } = 2;

    /// <summary>Nur für den Teststand: aus = niemand findet einen Partner, es gibt keine neuen Trächtigkeiten.</summary>
    public bool BreedingEnabled { get; set; } = true;
    /// <summary>Zähler je Jägerart (Runner-Modi jaeger und teststand); null = aus, dann wird nichts gezählt.</summary>
    public HunterStats? Hunters { get; set; }
    /// <summary>Zähler zum Trinken (Runner-Modus durst); null = aus.</summary>
    public ThirstStats? Thirst { get; set; }

    private static readonly ActionKind[] Actions = Enum.GetValues<ActionKind>();
    /// <summary>Lebenstage je Kalendertag (siehe <see cref="Calendar.LifeScale"/>), für den laufenden Tick.</summary>
    private float _life = 1f;
    private int _width; // Breite des Rasters, für die Blickrichtung beim Gehen
    /// <summary>Kalendertage, die eine volle Fettreserve trägt: sie ist für magere Jahreszeiten da und wächst mit ihnen.</summary>
    private float ReserveDays(CreatureSpecies s) => s.ReserveDays / _life;

    public void Tick(World world)
    {
        var cs = world.Creatures;
        float dt = world.Calendar.DayFraction;
        _life = world.Calendar.LifeScale;
        _width = world.Terrain.Width;
        float tod = world.TimeOfDay;
        cs.RebuildIndex();
        Hunters?.BeginTick(world.Date.Season);
        cs.Carcasses.Spoil(dt);
        Thirst?.BeginTick(world.Date);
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
            Hunters?.Tick(c);
            Thirst?.Tick(this, world, c);
        }

        // Tote entfernen, Neugeborene aufnehmen
        for (int i = cs.All.Count - 1; i >= 0; i--)
        {
            var c = cs.All[i];
            if (c.Alive) continue;
            cs.All.RemoveAt(i);
            cs.RecentDeaths.AddFirst(c);
            Hunters?.Died(c);
            Thirst?.Died(this, world, c);
            var key = (c.Species.Id, c.Cause);
            cs.DeathCounts[key] = cs.DeathCounts.GetValueOrDefault(key) + 1;
            if (cs.RecentDeaths.Count > 50) cs.RecentDeaths.RemoveLast();
        }
        foreach (var b in _born) { cs.BirthCounts[b.Species.Id] = cs.BirthCounts.GetValueOrDefault(b.Species.Id) + 1; Hunters?.Born(b); }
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
        bool animal = c is not Dorf.Foermling; // Phase 1 gilt für Tiere; Förmlinge kommen nach dem Ökosystem dran
        bool running = animal && c.Ran && c.StepCooldown > 0;
        float burn = s.HungerRate * (1f + chill) * (c.Action == ActionKind.Sleep ? 0.5f : running ? RunCost : 1f) * dt;
        Hunters?.Need(c, burn);
        // Fettreserve: ist das Tier hungrig, zehrt es zuerst von ihr (über magere Zeiten wie den Spätwinter)
        if (c.Hunger >= (animal ? ReserveUseFrom : VillagerReserveUseFrom) && c.Reserve > 0f)
        {
            float use = Math.Min(c.Reserve, burn / (s.HungerRate * ReserveDays(s)));
            c.Reserve -= use;
            burn -= use * s.HungerRate * ReserveDays(s);
        }
        c.Hunger = Math.Min(1f, c.Hunger + burn);
        c.Thirst = Math.Min(1f, c.Thirst + s.ThirstRate * dt);
        if (c.Action != ActionKind.Sleep) c.Tiredness = Math.Min(1f, c.Tiredness + s.TirednessRate * (running ? RunTiring : 1f) * dt);
        if (c.FatherlessCooldown > 0) c.FatherlessCooldown -= life;
        if (c.HuntCooldown > 0) c.HuntCooldown -= dt;

        float damage = 0;
        if (c.Hunger >= 1f) damage += 0.8f;
        if (c.Thirst >= 1f) damage += 1.2f;
        damage += cold;
        c.Health = damage > 0 ? c.Health - damage * dt : Math.Min(1f, c.Health + 0.3f * dt);

        if (c.Health <= 0f)
        {
            Kill(world, c, c.Thirst >= 1f ? DeathCause.Thirst : c.Hunger >= 1f ? DeathCause.Hunger : DeathCause.Cold);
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
                    Inherit(c, young); // Junge kennen die Orte der Mutter
                    _born.Add(young);
                }
                c.PregnantDays = -1f;
                c.FatherlessCooldown = s.Gestation; // Erholung nach der Geburt
            }
        }
    }

    private static void Kill(World world, Creature c, DeathCause cause, Creature? by = null)
    {
        // Das Boot treibt zurück an seinen Liegeplatz (vereinfacht), damit andere es weiter benutzen können
        if (c is Dorf.Foermling { Boat: not null } inBoat) LeaveBoat(world, inBoat);
        c.Cause = cause;
        c.DiedAtTick = world.Tick;
        var topic = c is Dorf.Foermling ? LogTopic.Dorf : LogTopic.Tiere;
        if (world.Log.On(topic)) world.Log.Write(world, topic, $"{Who(c)} {CauseText(cause)}{(by != null ? $" von {Who(by)}" : "")} · {State(c)}");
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
        c.Senses = Senses.Draw(s, _rng, SenseSpread);
        c.Capacity = c.Capacity.Draw(_rng, SenseSpread);
        c.Facing = AngleDiff((float)_rng.NextDouble() * 2f * MathF.PI, 0f);
        return c;
    }

    /// <summary>
    /// Höchstens so viele Schritte über Land liegt das Startfeld eines Tiers von einem Ufer mit offenem Wasser. Beim Start
    /// führen nur die Teiche Wasser; nasser Boden zählt nicht, er trocknet im ersten Sommer aus (Entscheidung Adrian 15.12.2026).
    /// </summary>
    public int StartWaterSteps { get; set; } = 8;

    /// <summary>
    /// Startbestand gemäß "start" der Arten (Anzahl je 2000 Landfelder), auf zufälligen passenden Feldern in der Nähe von
    /// offenem Wasser (<see cref="StartWaterSteps"/>). Jedes Tier kennt das nächste Ufer als Trinkstelle. Gibt es für eine
    /// Art kein solches Feld, startet sie auf allen Feldern ihres Lebensraums.
    /// </summary>
    public void Populate(World world, IEnumerable<CreatureSpecies> species)
    {
        var t = world.Terrain;
        float area = Enumerable.Range(0, t.FieldCount).Count(i => t.Layers[i] > 0) / 2000f;
        var (steps, shore) = ShoreMap(world, StartWaterSteps);
        foreach (var s in species)
        {
            var fields = Enumerable.Range(0, t.FieldCount).Where(i => t.Layers[i] > 0 && s.LivesAt(t.Elevation(i)) && !world.Building.IsBlocked(t, i)).ToList();
            if (fields.Count == 0) continue;
            var nearWater = fields.Where(i => steps[i] >= 0).ToList();
            if (nearWater.Count > 0) fields = nearWater;
            for (int k = 0, count = (int)MathF.Round(s.Start * area); k < count; k++)
            {
                int f = fields[_rng.Range(0, fields.Count)];
                var c = Spawn(world, s, f, s.Maturity + (float)_rng.NextDouble() * s.MaxAge * 0.4f);
                if (shore[f] >= 0) { c.Places.Add(new Place(PlaceKind.Water, shore[f], world.Tick, 1f, 1f)); c.KnownWater = shore[f]; }
                world.Creatures.All.Add(c);
            }
        }
    }

    /// <summary>
    /// Breitensuche über Land von allen Ufern aus: Felder, die ein Tier ohne Schwimmen betreten kann und an denen es offenes
    /// Wasser trinkt (auf dem Feld oder daneben). Je Feld die Schritte bis zum nächsten Ufer und dieses Ufer, -1 = weiter als
    /// <paramref name="maxSteps"/>.
    /// </summary>
    internal (int[] Steps, int[] Shore) ShoreMap(World world, int maxSteps)
    {
        var t = world.Terrain;
        var water = world.Ecology.WaterDepth;
        var steps = new int[t.FieldCount];
        var shore = new int[t.FieldCount];
        Array.Fill(steps, -1);
        Array.Fill(shore, -1);
        var queue = new Queue<int>();
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer || water[i] > WadeDepth) continue;
            bool open = HasFreshWater(world, i);
            for (int d = 0; d < 6 && !open; d++)
            {
                int j = t.NeighborIndices[i * 6 + d];
                open = j >= 0 && t.Layers[j] > TerrainGrid.WaterLayer && HasFreshWater(world, j);
            }
            if (!open) continue;
            steps[i] = 0; shore[i] = i;
            queue.Enqueue(i);
        }
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            if (steps[i] >= maxSteps) continue;
            for (int d = 0; d < 6; d++)
            {
                int j = t.NeighborIndices[i * 6 + d];
                if (j < 0 || steps[j] >= 0 || t.Layers[j] <= TerrainGrid.WaterLayer || water[j] > WadeDepth) continue;
                steps[j] = steps[i] + 1; shore[j] = shore[i];
                queue.Enqueue(j);
            }
        }
        return (steps, shore);
    }

    // ---------- Wahrnehmen und Entscheiden ----------

    public Perception Perceive(World world, Creature c, float timeOfDay)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        var s = c.Species;
        var p = new Perception
        {
            FoodField = -1, CarcassField = -1, WaterField = -1, ThreatDistance = int.MaxValue, PreyDistance = int.MaxValue,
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
        bool breeding = BreedingEnabled && Array.IndexOf(s.BreedingSeasons, world.Date.Season) >= 0; // ändert sich nicht während der Suche
        var water = eco.WaterDepth;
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
        Span<int> waterFields = stackalloc int[16];
        Span<int> waterIndex = stackalloc int[16];
        int waterCount = 0;
        for (int k = 0; k < c.Places.Count && k < 64 && waterCount < 16; k++)
            if (c.Places[k].Kind == PlaceKind.Water) { waterFields[waterCount] = c.Places[k].Field; waterIndex[waterCount++] = k; }
        // Die Umgebung, die das Tier kennt (Vorrat, Artgenossen): Sichtweite bei Tag rundum, wie vor Phase 2
        int known = Math.Max(1, (int)MathF.Round(dayRange));
        int radius = Math.Max(known, (int)MathF.Ceiling(hear));
        var table = SightTable.Get(radius, row0 & 1);
        var cover = animal ? CoverMap(world) : null;
        int n = table.Steps.Length;
        if (_occ.Length < n) { _occ = new float[n]; _cov = new float[n]; }
        _occ[0] = _cov[0] = 0f; // eigenes Feld: keine Deckung dazwischen
        var occ = _occ; var cov = _cov;
        float coverCost = CoverCost;

        // Spirale von innen nach außen, gleich als Rasterversatz (siehe HexCoord.SpiralSteps)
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
            if (seen) for (int w = 0; w < waterCount; w++) if (waterFields[w] == j) p.SeenPlaces |= 1UL << waterIndex[w];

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
                var o = here[oi];
                if (o == c || !o.Alive) continue;
                var os = o.Species;
                bool same = ReferenceEquals(os, s);
                if (same && knows) p.Crowding++;
                bool isPrey = eats != null && Array.IndexOf(eats, os.Id) >= 0;
                if (isPrey && knows) p.FoodSupply += os.PreyNutrition * renewal / life;
                // gesehen oder gehört: Bewegte Tiere sind rundum und durch Deckung hörbar, rennende weiter als gehende
                if (!seen && !(o.MoveProgress < 1f && dist <= hear * (o.Ran ? 1f : WalkLoudness))) continue;
                if (p.Threat == null && os.Diet.Prey is { } prey && Array.IndexOf(prey, s.Id) >= 0)
                { p.Threat = o; p.ThreatDistance = dist; }
                if (isPrey && p.Prey == null) { p.Prey = o; p.PreyDistance = dist; }
                if (p.Mate == null && same && o.Female != c.Female && o.IsAdult
                    && !(o.Female ? o.IsPregnant : c.IsPregnant) && o.FatherlessCooldown <= 0 && breeding)
                { p.Mate = o; p.MateDistance = dist; }
            }
        }
        return p;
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
        if (dist > view.Reach) return false;
        int width = t.Width, col0 = o.Field % width, row0 = o.Field / width;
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
            return dist + hidden <= view.Reach && (!view.Cone || MathF.Abs(AngleDiff(table.Angle[k], o.Facing)) <= view.Half);
        }
        return false;
    }

    private float[] _occW = Array.Empty<float>(), _covW = Array.Empty<float>();

    /// <summary>Ein Feld voll dichtem Wald kostet so viele Felder Sichtweite (Phase 2).</summary>
    public float CoverCost { get; set; } = 1f;
    /// <summary>Ein gehendes Tier ist so weit hörbar wie ein rennendes mal diesem Anteil; ein ruhendes gar nicht.</summary>
    public float WalkLoudness { get; set; } = 0.5f;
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
        int n = world.Terrain.FieldCount;
        if (_cover.Length == n && world.Tick - _coverTick < FoodMapTicks && world.Tick >= _coverTick) return _cover;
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
        // Umschauen: Ein stehendes Tier dreht den Blick ab und zu in eine andere Richtung (Sichern)
        if (c is not Dorf.Foermling && c.MoveProgress >= 1f && _rng.NextDouble() < LookAroundChance)
            c.Facing = AngleDiff(c.Facing + MathF.PI * (0.5f + (float)_rng.NextDouble()), 0f);
        var p = Perceive(world, c, tod);
        var villager = c as Dorf.Foermling;
        if (villager != null) PerceiveVillage(world, villager, ref p);
        UpdateMemory(world, c, ref p);
        if (c.Hunger >= ForageStart) c.Foraging = true;
        else if (c.Hunger <= ForageStop) c.Foraging = false;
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
        Hunters?.Decided(c, best, p.Prey != null);
        Thirst?.Decided(c, p.WaterField >= 0);
        c.Action = best;
        c.TargetCreature = null;
        c.TargetField = -1;
        c.Chasing = false;
        switch (best)
        {
            case ActionKind.Flee:
                c.TargetCreature = p.Threat;
                if (p.Threat == null) c.TargetField = p.ThreatMemoryField ?? -1; // aus dem Blick: weg von der letzten Stelle
                break;
            case ActionKind.Hunt:
                c.TargetCreature = p.Prey;
                // aus dem Blick: dorthin, wo sie hinlief; sonst zum besten gemerkten Jagdort
                if (p.Prey == null) c.TargetField = p.PreyMemoryField ?? BestPlace(world, c, PlaceKind.Hunt);
                c.Chasing = p.Prey == null && p.PreyMemoryField != null; // frische Spur: rennen, gemerkter Jagdort: gehen
                break;
            case ActionKind.Mate: c.TargetCreature = p.Mate; break;
            case ActionKind.Eat:
                // Förmlinge essen lieber frisch vom Strauch nebenan und schonen so das Lager
                bool bushNear = p.FoodField >= 0 && world.Terrain.CoordOf(p.FoodField).DistanceTo(world.Terrain.CoordOf(c.Field)) <= 3;
                c.TargetField = p.CarcassField >= 0 ? p.CarcassField : p.IsVillager && p.StackFoodField >= 0 && !bushNear ? p.StackFoodField : p.FoodField;
                if (c.TargetField < 0) c.TargetField = BestPlace(world, c, PlaceKind.Food); // nichts in Sicht: zum besten gemerkten Futterort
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

    /// <summary>
    /// Schritte über Felder, die dieses Lebewesen betreten kann, bis zu einer Stelle, an der es trinken kann; 0 = hier,
    /// -1 = keine innerhalb von <paramref name="maxSteps"/>. Nur zum Auswerten: Die Tiere wissen das nicht.
    /// </summary>
    public int StepsToWater(World world, Creature c, int maxSteps)
    {
        var seen = new HashSet<int> { c.Field };
        var ring = new List<int> { c.Field };
        var nb = world.Terrain.NeighborIndices;
        for (int steps = 0; steps <= maxSteps && ring.Count > 0; steps++)
        {
            var next = new List<int>();
            foreach (int i in ring)
            {
                if (CanDrinkAt(world, i)) return steps;
                for (int d = 0; d < 6; d++)
                {
                    int j = nb[i * 6 + d];
                    if (j >= 0 && CanEnter(world, c, i, j) && seen.Add(j)) next.Add(j);
                }
            }
            ring = next;
        }
        return -1;
    }

    private bool HasFreshWater(World world, int field) => world.Ecology.WaterDepth[field] > DrinkDepth;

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
                else if (c.TargetField >= 0) { c.Heading = -1; Step(world, c, c.TargetField, false); }
                else SeekWater(world, c);
                break;

            case ActionKind.Eat:
                if (s.Diet.Hunts && world.Creatures.Carcasses.Food[c.Field] >= Carcasses.Scraps) EatCarcass(world, c, dt);
                else if (FoodOn(world, s, c.Field) > MinFoodFor(c)) Graze(world, c, dt);
                else if (c.TargetField >= 0 && c.TargetField != c.Field) { c.Heading = -1; Step(world, c, c.TargetField, false); }
                else Forage(world, c);
                break;

            case ActionKind.Flee:
                if (c.TargetCreature is { Alive: true } threat) StepAway(world, c, threat.Field);
                else if (c.TargetField >= 0) StepAway(world, c, c.TargetField);
                else c.DecisionCooldown = 0;
                break;

            case ActionKind.Hunt:
                if (c.TargetCreature is { Alive: true } prey)
                {
                    if (prey.Field == c.Field)
                    {
                        // Ein Zugriff pro Anlauf; Gehölz gibt der Beute Deckung. Misslingt er,
                        // entkommt die Beute und der Jäger muss sich erst erholen.
                        float chance = HuntChance(world, c, prey);
                        bool caught = _rng.NextDouble() < chance;
                        Hunters?.Strike(c, chance, caught);
                        if (caught)
                        {
                            Kill(world, prey, DeathCause.Eaten, c);
                            RememberCatch(world, c, c.Field);
                            RememberKill(world, prey);
                            // Die Beute bleibt als Kadaver liegen; der Jäger frisst gleich daran (eine Beute reicht für gleich viele Lebenstage)
                            float food = prey.Species.PreyNutrition / world.Calendar.LifeScale;
                            world.Creatures.Carcasses.Add(c.Field, food);
                            Hunters?.Caught(c, food);
                            c.Thirst = Math.Max(0f, c.Thirst - 0.3f);
                        }
                        else
                        {
                            c.HuntCooldown = HuntRecovery;
                            c.Tiredness = Math.Min(1f, c.Tiredness + 0.1f);
                            prey.DecisionCooldown = 0;
                            Remember(world, prey, PlaceKind.Danger, prey.Field, 1f, 1f); // knapp entkommen
                        }
                        c.DecisionCooldown = 0;
                    }
                    else Step(world, c, prey.Field, true);
                }
                else if (c.TargetField >= 0 && c.TargetField != c.Field) Step(world, c, c.TargetField, c.Chasing);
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
        float stood = density[c.Field];
        density[c.Field] = Math.Max(best.Species.GrazeFloor, stood - take * loss);
        best.Grazed += stood - density[c.Field];
        float fed = Feed(c, take * diet.Nutrition / life);
        c.Thirst = Math.Max(0f, c.Thirst - fed * 0.4f); // frische Pflanzen enthalten etwas Wasser
        if (c.Hunger <= 0.02f) c.DecisionCooldown = 0;
    }

    /// <summary>Hunger, ab dem ein Tier auf Nahrungssuche geht (Sättigung unter 40 %).</summary>
    public const float ForageStart = 0.6f;
    /// <summary>Hunger, bei dem die Nahrungssuche endet (Sättigung über 80 %).</summary>
    public const float ForageStop = 0.2f;
    /// <summary>So viele Hunger-Einheiten frisst ein Tier je Tag von einem Kadaver: eine Mahlzeit dauert Stunden, nicht Tage.</summary>
    public float CarcassBite { get; set; } = 6f;
    /// <summary>Rennen (Jagd, Flucht) verbraucht so viel mehr Nahrung als Gehen.</summary>
    public float RunCost { get; set; } = 2f;
    /// <summary>Rennen ermüdet so viel schneller als Gehen.</summary>
    public float RunTiring { get; set; } = 4f;
    /// <summary>Ab dieser Müdigkeit ist ein Tier erschöpft und kann nur noch gehen.</summary>
    public float Exhausted { get; set; } = 0.9f;

    /// <summary>
    /// Am Kadaver fressen. Ist der Hunger gestillt, geht der Rest als Vorrat in die Reserve (wie bei Pflanzenfressern an
    /// Futter in Sicht), solange der Jäger dabei bleibt; was liegen bleibt, ist für die nächste Mahlzeit oder andere.
    /// </summary>
    private void EatCarcass(World world, Creature c, float dt)
    {
        float taken = world.Creatures.Carcasses.Take(c.Field, CarcassBite * dt);
        Feed(c, taken, prey: true);
        if (c.Hunger <= 0.02f) c.DecisionCooldown = 0;
    }

    /// <summary>
    /// Ab diesem Hunger zehrt ein Tier von seiner Fettreserve: erst, wenn die Nahrungssuche (ab <see cref="ForageStart"/>)
    /// nicht gleich etwas bringt, nicht schon im gewöhnlichen Auf und Ab dazwischen (Phase 1).
    /// </summary>
    public float ReserveUseFrom { get; set; } = ForageStart;
    /// <summary>Wie <see cref="ReserveUseFrom"/> für Förmlinge (Stand vor Phase 1).</summary>
    public float VillagerReserveUseFrom { get; set; } = 0.5f;

    /// <summary>Anteil überschüssiger Nahrung, der als Fett angesetzt wird.</summary>
    public float ReserveGain { get; set; } = 0.5f;

    /// <summary>Stillt Hunger; was darüber hinausgeht, wird zum Teil als Fettreserve angesetzt. Gibt den gestillten Hunger zurück.</summary>
    private float Feed(Creature c, float amount, bool prey = false)
    {
        float fed = Math.Min(c.Hunger, amount);
        c.Hunger -= fed;
        float before = c.Reserve;
        float extra = (amount - fed) * ReserveGain;
        if (extra > 0) c.Reserve = Math.Min(1f, c.Reserve + extra / (c.Species.HungerRate * ReserveDays(c.Species)));
        Hunters?.Fed(c, fed, (c.Reserve - before) * c.Species.HungerRate * ReserveDays(c.Species), prey);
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
    private void Forage(World world, Creature c, float? turnChance = null)
    {
        if (c.StepCooldown > 0) return;
        var nb = world.Terrain.NeighborIndices;
        if (c.Heading < 0 || _rng.NextDouble() < (turnChance ?? ForageTurn)) c.Heading = _rng.Range(0, 6);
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

    /// <summary>Wie oft (je Schritt) ein Tier auf Wassersuche abbiegt: seltener als bei der Futtersuche, denn Trinkstellen liegen weiter auseinander als Weiden.</summary>
    public float SeekTurn { get; set; } = 0.05f;

    /// <summary>
    /// Wassersuche ohne bekannte Trinkstelle: zügig in eine Richtung ziehen wie bei <see cref="Forage"/>, bei jeder
    /// neuen Richtung talwärts, denn Wasser sammelt sich unten. Die Richtung bleibt auch aus einer trockenen Mulde
    /// hinaus bestehen, sonst käme das Tier dort nicht mehr weg.
    /// </summary>
    private void SeekWater(World world, Creature c)
    {
        if (c.StepCooldown > 0) return;
        if (c.Heading < 0)
        {
            var nb = world.Terrain.NeighborIndices;
            var heights = world.Terrain.Heights;
            float lowest = heights[c.Field];
            for (int d = 0; d < 6; d++)
            {
                int j = nb[c.Field * 6 + d];
                if (j < 0 || heights[j] >= lowest || !CanEnter(world, c, c.Field, j)) continue;
                lowest = heights[j];
                c.Heading = d;
            }
        }
        Forage(world, c, SeekTurn);
    }

    private void MoveTo(Creature c, int field, bool run)
    {
        if (c is not Dorf.Foermling) run &= c.Tiredness < Exhausted; // erschöpft: nur noch gehen
        c.Ran = run;
        if (_width > 0)
        {
            var (x0, y0) = HexCoord.FromOffset(c.Field % _width, c.Field / _width).Center();
            var (x1, y1) = HexCoord.FromOffset(field % _width, field / _width).Center();
            c.Facing = MathF.Atan2(y1 - y0, x1 - x0); // Blick in Laufrichtung
        }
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
