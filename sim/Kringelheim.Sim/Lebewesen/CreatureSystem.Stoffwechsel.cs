using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Körper und Stoffwechsel: Bedürfnisse, Gesundheit, Alter, Tod; Trinken, Grasen, Kadaver fressen, Fettreserve.
/// </summary>
public sealed partial class CreatureSystem
{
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
        if (c.Action != ActionKind.Sleep) c.Tiredness = Math.Min(1f, c.Tiredness + s.TirednessRate * (running ? RunTiring : 1f) * (c is Dorf.Foermling happy ? 1f - JoyTireless * happy.Joy : 1f) * dt);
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

        if (c.IsPregnant) UpdatePregnancy(world, c, life);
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

    /// <summary>So weit wird beim Durst-Tod für das Log nach der nächsten Trinkstelle gesucht.</summary>
    private const int DrinkSearchSteps = 40;

    /// <summary>
    /// Breitensuche über Landfelder, nur fürs Log: 0, wenn auf dem Feld selbst getrunken werden kann, sonst die
    /// kleinste Schrittzahl zu einem Feld mit <see cref="CanDrinkAt"/>, -1, wenn keines innerhalb von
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

    private bool[] _drinkable = Array.Empty<bool>();

    private void UpdateDrinkable(World world)
    {
        var mark = CreatureProbe.Begin();
        int n = world.Terrain.FieldCount;
        if (_drinkable.Length != n) _drinkable = new bool[n];
        var drinkable = _drinkable;
        FieldParallel.For(n, (start, end) => { for (int i = start; i < end; i++) drinkable[i] = CanDrinkAt(world, i); });
        CreatureProbe.End(CreaturePart.UpdateDrinkable, mark);
        CreatureProbe.Count(CreatureCounter.UpdateDrinkableRuns);
        CreatureProbe.Count(CreatureCounter.UpdateDrinkableCells, n);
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

    /// <summary>Ab dieser Bodenfeuchte findet ein Tier genug zu trinken.</summary>
    public float WetSoil { get; set; } = 0.8f;

    private void Graze(World world, Creature c, float dt)
    {
        var diet = c.Species.Diet;
        Oekosystem.PlantPopulation? best = null;
        float bestValue = 0;
        if (diet.Plants != null)
            foreach (var pop in world.Ecology.Plants)
            {
                CreatureProbe.Count(CreatureCounter.GrazePlantChecks);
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
}
