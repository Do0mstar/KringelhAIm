using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Welt;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Was Förmlinge über das Tierverhalten hinaus tun: aus Stapeln essen, Beeren sammeln, Stapel ins Lager
/// tragen, der Spielfigur auf Befehl folgen, und Wege um Hindernisse herum suchen.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>Daten der Förmlinge; ohne sie gibt es keine Förmlinge.</summary>
    public VillagerData? Villagers { get; set; }
    /// <summary>So viele Einheiten isst ein Förmling je Tag aus einem Stapel oder aus der Hand.</summary>
    public float StackEatRate { get; set; } = 40f;
    /// <summary>So viel Bewuchs-Dichte erntet ein Förmling je Tag.</summary>
    public float HarvestRate { get; set; } = 3f;
    /// <summary>Weiter als so viele Felder vom Lager ziehen Förmlinge nicht von sich aus umher.</summary>
    public int HomeRange { get; set; } = 10;
    /// <summary>So weit kennen Förmlinge die Sammelplätze um sich herum (in Feldern).</summary>
    public int GatherRange { get; set; } = 18;

    public Foermling SpawnFoermling(World world, int field, string name, bool player = false)
    {
        var s = Villagers?.Species ?? throw new InvalidOperationException("Keine Förmling-Daten geladen.");
        var f = new Foermling(world.Creatures.NextId++, s, field, _rng.NextDouble() < 0.5,
            s.Maturity + (float)_rng.NextDouble() * s.MaxAge * 0.3f, name, (FormShape)_rng.Range(0, 3))
        {
            LifeSpan = s.MaxAge * (0.8f + 0.4f * (float)_rng.NextDouble()),
            Hunger = 0.2f, Thirst = 0.2f, Reserve = 0.5f, Tiredness = (float)_rng.NextDouble() * 0.3f,
            DecisionCooldown = _rng.Range(0, DecisionInterval),
            Courage = (float)_rng.NextDouble(), Diligence = (float)_rng.NextDouble(), Sociability = (float)_rng.NextDouble(),
            IsPlayer = player,
        };
        f.Senses = Senses.Draw(s, _rng, SenseSpread);
        f.Capacity = f.Capacity.Draw(_rng, SenseSpread);
        f.Likings = LikingCatalog.Draw(world.Seed, f.Id);
        world.Creatures.All.Add(f);
        world.Village.Members.Add(f);
        if (player) world.Village.Player = f;
        return f;
    }

    /// <summary>Spielfigur zu einem Feld schicken; sie sucht sich selbst den Weg.</summary>
    public static void OrderMove(World world, int field)
    {
        if (world.Village.Player is not { Alive: true } p || field < 0) return;
        p.MoveOrder = field;
        p.DecisionCooldown = 0;
    }

    private void PerceiveVillage(World world, Foermling f, ref Perception p)
    {
        var v = world.Village;
        var t = world.Terrain;
        p.IsVillager = true;
        p.StorageField = v.NearestStorage(t, f.Field);
        p.StorageFoodPerHead = v.StorageFood / Math.Max(1, v.Members.Count);
        p.CarriesFood = f.Carried is { IsFood: true } && f.CarriedAmount > 0.5f;
        p.StackFoodField = -1;
        p.LooseStackField = -1;

        var origin = t.CoordOf(f.Field);
        foreach (var (offset, _) in HexCoord.SpiralOffsets(Math.Max(1, (int)MathF.Round(f.Senses.SightRange(f.Species)))))
        {
            if (p.StackFoodField >= 0 && p.LooseStackField >= 0) break;
            var (col, row) = (origin + offset).ToOffset();
            if (!t.InBounds(col, row)) continue;
            int j = row * t.Width + col;
            if (!world.Stacks.Any(j)) continue;
            foreach (var s in world.Stacks.On(j))
            {
                if (p.StackFoodField < 0 && s.Good.IsFood && s.Amount >= 0.5f) p.StackFoodField = j;
                if (p.LooseStackField < 0 && !v.Storage[j]) p.LooseStackField = j;
            }
        }
        // Sammelplätze kennen Förmlinge weiter, als sie sehen: das beste Fleckchen im Umkreis
        var foodMap = FoodMap(world, f.Species);
        float bestFood = 0f;
        foreach (var (offset, dist) in HexCoord.SpiralOffsets(GatherRange))
        {
            var (col, row) = (origin + offset).ToOffset();
            if (!t.InBounds(col, row)) continue;
            int j = row * t.Width + col;
            float food = foodMap[j];
            if (food <= MinFood) continue;
            float score = food / (1f + 0.15f * dist);
            if (score > bestFood) { bestFood = score; p.FoodField = j; }
        }

        (p.WorkField, p.WorkUrgency, p.WorkPlan, p.WorkBoat, p.WorkGoal, p.WorkForm) = ChooseWork(world, f);
        PerceiveBoats(world, f, ref p);

        // Was im Lager liegt, weiß jeder Förmling, auch wenn er es gerade nicht sieht
        if (p.StackFoodField < 0 && v.StorageFood >= 0.5f)
        {
            int bestD = int.MaxValue;
            foreach (int s in v.StorageFields)
            {
                if (world.Stacks.Total(new[] { s }, g => g.IsFood) < 0.5f) continue;
                int d = origin.DistanceTo(t.CoordOf(s));
                if (d < bestD) { bestD = d; p.StackFoodField = s; }
            }
        }
        RecallLeftCamps(world, f, ref p);
        PerceiveFire(world, f, ref p);
        PerceiveSpots(world, f, ref p);
        PerceivePottery(world, f, ref p);
        PerceivePens(world, f, ref p);
    }

    /// <summary>Was im überfluteten Lager zurückblieb, weiß jeder: Er holt es nach, sobald das Wasser flach genug sein könnte.</summary>
    private static void RecallLeftCamps(World world, Foermling f, ref Perception p)
    {
        if (p.StackFoodField >= 0 && p.LooseStackField >= 0) return;
        var t = world.Terrain;
        int best = int.MaxValue;
        bool needsFood = p.StackFoodField < 0;
        bool needsLoad = p.LooseStackField < 0;
        foreach (var camp in world.Village.LeftCamps)
        {
            // zu tief: erst nach einem Tag wieder nachsehen
            if (camp.Deep && world.Tick - camp.SeenTick < world.Calendar.TicksPerDay) continue;
            int d = t.CoordOf(f.Field).DistanceTo(t.CoordOf(camp.Field));
            if (d >= best) continue;
            best = d;
            if (needsLoad) p.LooseStackField = camp.Field;
            if (needsFood && world.Stacks.On(camp.Field).Any(s => s.Good.IsFood && s.Amount >= 0.5f)) p.StackFoodField = camp.Field;
        }
    }

    // ---------- Treffpunkt am Feuer (M1 Schritt 6) ----------

    /// <summary>So viel Freude je Tag am brennenden Feuer (voll nach gut 2 Stunden).</summary>
    public float JoyPerDay { get; set; } = 10f;
    /// <summary>So viel Freude klingt je Tag ab.</summary>
    public float JoyDecayPerDay { get; set; } = 0.5f;
    /// <summary>So viel Müdigkeit je Tag baut Sitzen am Feuer ab (Schlafen: 3).</summary>
    public float RestAtFirePerDay { get; set; } = 1.5f;

    /// <summary>
    /// Feuer wahrnehmen (ADR 0020): nur ein brennendes, das in Sicht ist (sein Licht reicht <see cref="FireSightRange"/>);
    /// es wird gemerkt. Steht er nah an der gemerkten Stelle und sieht dort kein Feuer, vergisst er sie.
    /// </summary>
    private static void PerceiveFire(World world, Foermling f, ref Perception p)
    {
        p.FireField = -1;
        float tod = world.Calendar.TimeOfDay(world.Tick) * 24f;
        p.Evening = tod < 17f ? 0f : tod < 18f ? tod - 17f : tod < 22f ? 1f : (24f - tod) / 2f;
        var fires = world.Building.Fires;
        if (fires.Count == 0 && f.KnownFire < 0) return;
        var t = world.Terrain;
        var origin = t.CoordOf(f.Field);
        int range = Math.Max(FireSightRange, (int)MathF.Round(f.Senses.SightRange(f.Species)));
        int best = int.MaxValue;
        foreach (var fire in fires)
        {
            if (!fire.Lit) continue;
            int d = origin.DistanceTo(t.CoordOf(fire.Field));
            if (d <= range && d < best) { best = d; p.FireField = fire.Field; p.FireDistance = d; }
        }
        if (p.FireField >= 0) f.KnownFire = p.FireField;
        else if (f.KnownFire >= 0 && origin.DistanceTo(t.CoordOf(f.KnownFire)) <= 1) f.KnownFire = -1; // dort brennt nichts mehr
    }

    /// <summary>Ein brennendes Feuer sieht man so weit, auch wenn die Sicht sonst kürzer ist (sein Licht).</summary>
    public const int FireSightRange = 6;

    /// <summary>Ans Feuer gehen und sich dort wärmen; am brennenden Feuer wächst die Freude.</summary>
    private void WarmAtFire(World world, Foermling f, float dt)
    {
        if (f.TargetField < 0) { f.DecisionCooldown = 0; return; }
        var t = world.Terrain;
        if (t.CoordOf(f.Field).DistanceTo(t.CoordOf(f.TargetField)) > 1) { Step(world, f, f.TargetField, false); return; }
        Fire? burning = null;
        foreach (var fire in world.Building.Fires)
            if (fire.Field == f.TargetField && fire.Lit && (burning == null || fire.PlotId == f.SeatFire)) burning = fire;
        if (burning == null) { f.KnownFire = -1; f.DecisionCooldown = 0; return; } // erinnert, aber aus
        TakeSeat(world, f, burning);
        f.Joy = MathF.Min(1f, f.Joy + dt * JoyPerDay);
        f.Tiredness = MathF.Max(0f, f.Tiredness - RestAtFirePerDay * dt); // am Feuer sitzen ist auch ausruhen
    }
    /// <returns>true, wenn die Handlung hier erledigt ist; sonst gilt das allgemeine Verhalten.</returns>
    private bool ActVillager(World world, Foermling f, float dt)
    {
        if (f.Joy > 0f) f.Joy = MathF.Max(0f, f.Joy - dt * JoyDecayPerDay); // Freude klingt ab
        if (f.Talk != null && f.Action == ActionKind.Wander) return true; // bleibt zum Reden stehen
        switch (f.Action)
        {
            case ActionKind.Eat: return EatFromStacks(world, f, dt);
            case ActionKind.Gather: Gather(world, f, dt * JoySpeed(f)); return true;
            case ActionKind.Haul: Haul(world, f); return true;
            case ActionKind.Walk:
                if (f.MoveOrder < 0 || f.Field == f.MoveOrder) { f.MoveOrder = -1; f.DecisionCooldown = 0; }
                else Step(world, f, f.MoveOrder, false);
                return true;
            case ActionKind.Idle: return true;
            case ActionKind.Work: Work(world, f, dt * JoySpeed(f)); return true;
            case ActionKind.Fish: BoatFish(world, f, dt); return true;
            case ActionKind.Wander: return WanderNearVillage(world, f);
            case ActionKind.Warm: WarmAtFire(world, f, dt); return true;
            case ActionKind.Kindle: Kindle(world, f); return true;
            case ActionKind.Dry: HangFish(world, f); return true;
            case ActionKind.Catch: Catch(world, f, dt); return true;
            case ActionKind.Tend: Tend(world, f, dt); return true;
            case ActionKind.Adorn: Adorn(world, f, dt); return true;
            case ActionKind.Potter: Potter(world, f, dt); return true;
            default: return false;
        }
    }

    private bool EatFromStacks(World world, Foermling f, float dt)
    {
        float bite = StackEatRate * dt;
        if (f.Carried is { IsFood: true } carried && f.CarriedAmount > 0f)
        {
            float n = Math.Min(f.CarriedAmount, bite);
            f.CarriedAmount -= n;
            if (f.CarriedAmount <= 0.001f) { f.Carried = null; f.CarriedAmount = 0f; }
            Feed(f, n * carried.Nutrition);
            Taste(world, f, carried, n);
            if (f.Hunger <= 0.02f) f.DecisionCooldown = 0;
            return true;
        }
        // Gegartes zuerst (M1 Schritt 5): sättigt mehr; sonst in der Reihenfolge der Stapel wie bisher
        Good? food = null;
        foreach (var s in world.Stacks.On(f.Field))
        {
            if (!s.Good.IsFood) continue;
            if (s.Good.Cooked) { food = s.Good; break; }
            food ??= s.Good;
        }
        if (food != null)
        {
            var good = food;
            float n = world.Stacks.Take(f.Field, good, bite);
            Feed(f, n * good.Nutrition);
            Taste(world, f, good, n);
            if (f.Hunger <= 0.02f) f.DecisionCooldown = 0;
            return true;
        }
        if (f.TargetField >= 0 && f.TargetField != f.Field && world.Stacks.Any(f.TargetField))
        {
            Step(world, f, f.TargetField, false);
            return true;
        }
        return false; // sonst Beeren direkt vom Strauch, wie ein Tier
    }

    /// <summary>Etwas zum Ernten: ein Bestand (Pflanze oder Fisch), das Feld, auf dem er liegt, und seine Untergrenze.</summary>
    private readonly record struct Harvestable(float[] Density, int Field, float Floor, HarvestRule Rule, bool IsFish);

    /// <summary>So viel Fisch-Dichte fängt ein Förmling je Tag mit der Angel (ADR 0015); langsamer als Beeren pflücken.</summary>
    public float FishRate { get; set; } = 0.6f;

    private Harvestable? HarvestAt(World world, int field, bool fishOnly = false)
    {
        if (Villagers == null) return null;
        foreach (var pop in world.Ecology.Plants)
            if (!fishOnly && Villagers.Harvest.TryGetValue(pop.Species.Id, out var rule) && pop.Density[field] - pop.Species.GrazeFloor > 0.02f)
                return new Harvestable(pop.Density, field, pop.Species.GrazeFloor, rule, false);
        // Angeln: im eigenen Feld oder vom Ufer aus im Nachbarfeld, der beste Fang
        var nb = world.Terrain.NeighborIndices;
        Harvestable? best = null;
        float bestAbove = 0.02f;
        for (int k = -1; k < 6; k++)
        {
            int j = k < 0 ? field : nb[field * 6 + k];
            if (j < 0) continue;
            foreach (var pop in world.Ecology.Fish)
            {
                if (!Villagers.Harvest.TryGetValue(pop.Species.Id, out var rule)) continue;
                float above = pop.Density[j] - pop.Species.CatchFloor;
                if (above > bestAbove) { bestAbove = above; best = new Harvestable(pop.Density, j, pop.Species.CatchFloor, rule, true); }
            }
        }
        return best;
    }

    private bool IsHarvestGood(Good g) => Villagers != null && Villagers.Harvest.Values.Any(r => r.Good == g.Id);

    /// <summary>Saatgut für eine Art: eigenes Saatgut, oder was die Art bei der Ernte hergibt (Korn, Beeren mit Kernen).</summary>
    private bool IsSeedFor(Good g, Oekosystem.PlantSpecies crop) =>
        g == GoodsCatalog.SeedOf(crop) || (Villagers != null && Villagers.Harvest.TryGetValue(crop.Id, out var r) && r.Good == g.Id);

    private void Gather(World world, Foermling f, float dt)
    {
        if (f.Carried != null && !IsHarvestGood(f.Carried)) { Haul(world, f); return; }
        if (AngleFromJetty(world, f, dt)) return;
        var here = HarvestAt(world, f.Field);
        // nur ein Gut auf einmal tragen: wer schon Beeren trägt, angelt nicht nebenbei
        if (here is { } other && f.Carried != null && f.CarriedAmount > 0f && GoodsCatalog.Get(other.Rule.Good) != f.Carried) here = null;
        var good = here is { } h ? GoodsCatalog.Get(h.Rule.Good) : f.Carried;
        int cap = good?.Carry ?? 10;
        if (f.CarriedAmount >= cap - 0.01f) { Deliver(world, f); return; }

        if (here is { } found)
        {
            var rule = found.Rule;
            float above = found.Density[found.Field] - found.Floor;
            float take = Math.Min(Math.Min(above, (found.IsFish ? FishRate : HarvestRate) * dt), (cap - f.CarriedAmount) / rule.PerDensity);
            found.Density[found.Field] -= take;
            f.Carried = good;
            f.CarriedAmount += take * rule.PerDensity;
            if (above - take <= 0.02f) f.DecisionCooldown = 0; // Strauch leer: nächsten suchen oder heimbringen
            return;
        }
        if (f.TargetField >= 0 && f.TargetField != f.Field) Step(world, f, f.TargetField, false);
        else if (f.CarriedAmount > 0f) Deliver(world, f);
        else f.DecisionCooldown = 0;
    }

    private void Haul(World world, Foermling f)
    {
        if (f.Carried != null && f.CarriedAmount > 0f) { Deliver(world, f); return; }
        var v = world.Village;
        if (f.TargetField < 0) { f.DecisionCooldown = 0; return; }
        if (f.Field != f.TargetField) { Step(world, f, f.TargetField, false); return; }
        if (!v.Storage[f.Field])
            foreach (var s in world.Stacks.On(f.Field))
            {
                var good = s.Good;
                f.Carried = good;
                f.CarriedAmount = world.Stacks.Take(f.Field, good, good.Carry);
                return;
            }
        f.DecisionCooldown = 0;
    }

    /// <summary>Getragenes zum nächsten Lager bringen und dort ablegen.</summary>
    private void Deliver(World world, Foermling f)
    {
        var v = world.Village;
        int storage = v.NearestStorage(world.Terrain, f.Field);
        if (storage < 0 || f.Carried == null) { f.DecisionCooldown = 0; return; }
        if (f.Field != storage) { Step(world, f, storage, false); return; }
        world.Stacks.Put(storage, f.Carried, f.CarriedAmount);
        f.Carried = null;
        f.CarriedAmount = 0f;
        f.DecisionCooldown = 0;
    }

    /// <summary>Umherziehen in der Nähe des Dorfs; gesellige Förmlinge gehen zu anderen.</summary>
    private bool WanderNearVillage(World world, Foermling f)
    {
        if (f.IsPlayer || f.StepCooldown > 0) return f.IsPlayer;
        var t = world.Terrain;
        var v = world.Village;
        int storage = v.NearestStorage(t, f.Field);
        if (storage >= 0 && t.CoordOf(f.Field).DistanceTo(t.CoordOf(storage)) > HomeRange)
        {
            Step(world, f, storage, false);
            return true;
        }
        if (_rng.NextDouble() < f.Sociability * 0.3)
        {
            Foermling? near = null;
            int bestD = int.MaxValue;
            foreach (var m in v.Members)
            {
                if (m == f || !m.Alive) continue;
                int d = t.CoordOf(m.Field).DistanceTo(t.CoordOf(f.Field));
                if (d < bestD) { bestD = d; near = m; }
            }
            if (near != null && bestD > 2) { Step(world, f, near.Field, false); return true; }
        }
        return false;
    }

    // ---------- Arbeit an Bauplänen (Äcker) ----------

    /// <summary>So viele Tage dauert es, ein Feld zu roden (ohne Gehölz); Gehölz verlängert es.</summary>
    public float TillDays { get; set; } = 0.25f;
    /// <summary>Holz je Gehölz-Dichte beim Roden.</summary>
    public float WoodPerCanopy { get; set; } = 12f;
    /// <summary>Dichte, mit der eine Saat aufgeht.</summary>
    public float SownDensity { get; set; } = 0.1f;

    /// <summary>
    /// Der Bauplan, an dem sich die Arbeit am meisten lohnt: dringlich und nah; einer, an dem schon jemand anderes
    /// arbeitet, nicht. Äcker und Bauteile stehen gleichberechtigt nebeneinander.
    /// </summary>
    private (int Field, int Urgency, int Plan, int Boat, int GatherGoal, int Form) ChooseWork(World world, Foermling f)
    {
        var v = world.Village;
        var b = world.Building;
        if (v.Farms.Count == 0 && b.Plans.Count == 0 && v.Boats.Count == 0 && v.GatherGoals.Count == 0 && b.FormPlots.Count == 0) return (-1, 0, -1, -1, -1, -1);
        var t = world.Terrain;
        var here = t.CoordOf(f.Field);
        int best = -1, bestUrgency = 0, bestPlan = -1;
        float bestScore = float.MinValue;
        foreach (var plot in v.Farms.Values)
        {
            if (!plot.NeedsWork(world.Tick)) continue;
            // gesät wird erst, wenn es warm genug zum Keimen ist
            if (plot.Stage == FarmStage.Tilled && world.Ecology.MeanTemperature[plot.Field] < world.Ecology.Plant(plot.Crop)!.Species.MinTemp) continue;
            if (!(plot.Field == f.WorkPlot && f.WorkPlan < 0) && v.Members.Exists(m => m != f && m.Alive && m.Action == ActionKind.Work && m.WorkPlan < 0 && m.WorkPlot == plot.Field)) continue;
            float score = plot.Urgency * 10f - here.DistanceTo(t.CoordOf(plot.Field));
            if (score > bestScore) { bestScore = score; best = plot.Field; bestUrgency = plot.Urgency; bestPlan = -1; }
        }
        foreach (var plan in b.Plans)
        {
            if (!plan.NeedsWork(world.Tick)) continue;
            int field = plan.Site.WorkField(t, plan.Key);
            if (field < 0) continue;
            if (plan.Id != f.WorkPlan && v.Members.Exists(m => m != f && m.Alive && m.Action == ActionKind.Work && m.WorkPlan == plan.Id)) continue;
            // ein wenig lieber dort weiter, wo schon gebaut wird: Bauteile mit Material zuerst
            float score = plan.Urgency * 10f - here.DistanceTo(t.CoordOf(field)) + (plan.HasMaterial ? 2f : 0f);
            if (score > bestScore) { bestScore = score; best = field; bestUrgency = plan.Urgency; bestPlan = plan.Id; }
        }
        int bestBoat = -1;
        foreach (var boat in v.Boats)
        {
            if (!boat.NeedsWork(world.Tick)) continue;
            if (boat.Id != f.WorkBoat && v.Members.Exists(m => m != f && m.Alive && m.Action == ActionKind.Work && m.WorkBoat == boat.Id)) continue;
            float score = boat.Urgency * 10f - here.DistanceTo(t.CoordOf(boat.Dock)) + (boat.HasMaterial ? 2f : 0f);
            if (score > bestScore) { bestScore = score; best = boat.Dock; bestUrgency = boat.Urgency; bestPlan = -1; bestBoat = boat.Id; }
        }
        // Sammelziele: gesammelt wird zum Lager; mehrere dürfen für dasselbe Sammelziel sammeln. Ein wenig hinter
        // Bauplänen gleicher Dringlichkeit, damit Gesammeltes nicht die Arbeit am Bau verdrängt.
        int bestGoal = -1;
        // Die Spielfigur sammelt nicht von selbst für Sammelziele (plan-m1-lagerfeuer.md: ohne Auftrag nur dringende Bedürfnisse).
        if (v.GatherGoals.Count > 0 && !f.IsPlayer)
        {
            int storage = v.NearestStorage(t, f.Field);
            if (storage >= 0)
                foreach (var goal in v.GatherGoals)
                {
                    if (!goal.NeedsWork(world)) continue;
                    float score = goal.Urgency * 10f - here.DistanceTo(t.CoordOf(storage)) - 1f;
                    if (score > bestScore) { bestScore = score; best = storage; bestUrgency = goal.Urgency; bestPlan = -1; bestBoat = -1; bestGoal = goal.Id; }
                }
        }
        // Bauräume aus Formen (M1 Schritt 3): fertig geplant, ein Block wartet auf Material oder Arbeit. Mehrere dürfen
        // am selben Bauraum helfen; Blöcke mit Material ein wenig lieber, wie bei Bauplänen. Der Vorsprung von 3 sorgt dafür,
        // dass Sammelziele gleicher Dringlichkeit (gemessen am Weg zum Lager) den Bau nicht verdrängen.
        int bestForm = -1;
        foreach (var plot in b.FormPlots)
        {
            var block = plot.NextBlock(world.Tick);
            if (block == null) continue;
            float score = plot.Urgency * 10f - here.DistanceTo(t.CoordOf(plot.Field)) + 3f + (block.HasMaterial ? 2f : 0f);
            if (score > bestScore) { bestScore = score; best = plot.Field; bestUrgency = plot.Urgency; bestPlan = -1; bestBoat = -1; bestGoal = -1; bestForm = plot.Id; }
        }
        if (bestForm >= 0) return (best, bestUrgency, -1, -1, -1, bestForm);
        if (bestBoat >= 0) return (best, bestUrgency, -1, bestBoat, -1, -1);
        if (bestGoal >= 0) return (best, bestUrgency, -1, -1, bestGoal, -1);
        return (best, bestUrgency, bestPlan, -1, -1, -1);
    }

    private void Work(World world, Foermling f, float dt)
    {
        var v = world.Village;
        if (f.WorkForm >= 0) { FormWork(world, f, dt); return; }
        if (f.WorkGoal >= 0) { GatherGoalWork(world, f, dt); return; }
        if (f.WorkBoat >= 0) { BoatWork(world, f, dt); return; }
        if (f.WorkPlan >= 0)
        {
            var plan = world.Building.Plan(f.WorkPlan);
            if (plan == null || !plan.NeedsWork(world.Tick)) { f.DecisionCooldown = 0; return; }
            BuildWork(world, f, plan, dt);
            return;
        }
        if (f.WorkPlot < 0 || !v.Farms.TryGetValue(f.WorkPlot, out var plot) || !plot.NeedsWork(world.Tick)) { f.DecisionCooldown = 0; return; }
        var crop = world.Ecology.Plant(plot.Crop)!;
        switch (plot.Stage)
        {
            case FarmStage.Planned:
                if (f.Field != plot.Field) { Step(world, f, plot.Field, false); return; }
                float canopy = 0f;
                foreach (var pop in world.Ecology.Plants)
                    if (pop.Species.Stratum == Oekosystem.Stratum.Canopy) canopy += pop.Density[plot.Field];
                f.WorkProgress += dt;
                if (f.WorkProgress < TillDays * (1f + 2f * canopy)) return;
                // gerodet: Bewuchs weg, aus Gehölz wird Holz, das liegen bleibt, bis es jemand ins Lager trägt
                foreach (var pop in world.Ecology.Plants) pop.Density[plot.Field] = 0f;
                if (canopy > 0.05f) world.Stacks.Put(plot.Field, GoodsCatalog.Get("holz"), MathF.Round(canopy * WoodPerCanopy));
                if (world.Log.On(LogTopic.Acker)) world.Log.Write(world, LogTopic.Acker, $"{Who(f)} hat Acker {plot.Field} gerodet und gepflügt ({plot.Crop})");
                plot.Stage = FarmStage.Tilled;
                v.FarmVersion++;
                f.WorkProgress = 0f;
                f.DecisionCooldown = 0;
                return;

            case FarmStage.Tilled:
                var seed = GoodsCatalog.SeedOf(crop.Species);
                if (f.Carried != null && !IsSeedFor(f.Carried, crop.Species)) { Deliver(world, f); return; }
                if (f.Carried != null && f.CarriedAmount >= 1f)
                {
                    if (f.Field != plot.Field) { Step(world, f, plot.Field, false); return; }
                    f.CarriedAmount -= 1f;
                    if (f.CarriedAmount < 0.5f) { f.Carried = null; f.CarriedAmount = 0f; }
                    crop.Density[plot.Field] = Math.Max(crop.Density[plot.Field], SownDensity);
                    plot.Stage = FarmStage.Sown;
                    if (world.Log.On(LogTopic.Acker)) world.Log.Write(world, LogTopic.Acker, $"{Who(f)} sät {crop.Species.Name} auf Acker {plot.Field}");
                    v.FarmVersion++;
                    f.DecisionCooldown = 0;
                    return;
                }
                FetchSeed(world, f, plot, crop, seed, dt);
                return;
        }
    }

    /// <summary>Saatgut holen: aus einem Stapel, sonst von wilden Pflanzen der Art im bekannten Gebiet.</summary>
    private void FetchSeed(World world, Foermling f, FarmPlot plot, Oekosystem.PlantPopulation crop, Good seed, float dt)
    {
        var v = world.Village;
        var t = world.Terrain;
        int needed = Math.Max(1, v.Farms.Values.Count(p => p.Crop == plot.Crop && p.Stage == FarmStage.Tilled));
        float want = Math.Min(needed, seed.Carry);

        // schon an einer Quelle?
        var stackSeed = world.Stacks.On(f.Field).FirstOrDefault(s => IsSeedFor(s.Good, crop.Species))?.Good;
        if (stackSeed != null && (f.Carried == null || f.Carried == stackSeed))
        {
            f.CarriedAmount += world.Stacks.Take(f.Field, stackSeed, want - f.CarriedAmount);
            f.Carried = stackSeed;
            return;
        }
        if ((f.Carried == null || f.Carried == seed) && crop.Density[f.Field] >= SeedSourceDensity && !v.Farms.ContainsKey(f.Field))
        {
            f.WorkProgress += dt;
            if (f.WorkProgress < SeedDays) return;
            f.WorkProgress = 0f;
            float units = Math.Min(want, (crop.Density[f.Field] - SeedSourceDensity * 0.5f) / 0.02f);
            crop.Density[f.Field] -= units * 0.02f;
            f.Carried = seed;
            f.CarriedAmount += Math.Max(1f, MathF.Floor(units));
            return;
        }

        // nächste Quelle suchen: Stapel mit Saatgut, sonst ein Fleck der Art (nicht auf einem Acker)
        int source = -1, bestD = int.MaxValue;
        var here = t.CoordOf(f.Field);
        foreach (var s in world.Stacks.All)
        {
            if (!IsSeedFor(s.Good, crop.Species) || (f.Carried != null && f.Carried != s.Good)) continue;
            int d = here.DistanceTo(t.CoordOf(s.Field));
            if (d < bestD) { bestD = d; source = s.Field; }
        }
        if (source < 0)
            foreach (var (offset, dist) in HexCoord.SpiralOffsets(SeedSearchRange))
            {
                var (col, row) = (here + offset).ToOffset();
                if (!t.InBounds(col, row)) continue;
                int j = row * t.Width + col;
                if (!v.IsKnown(j) || v.Farms.ContainsKey(j) || crop.Density[j] < SeedSourceDensity) continue;
                source = j;
                break;
            }
        if (source < 0)
        {
            // nirgends Saatgut: der Acker wartet einen Tag
            plot.NoSeedUntil = world.Tick + world.Calendar.TicksPerDay;
            v.FarmVersion++;
            f.DecisionCooldown = 0;
            return;
        }
        f.TargetField = source;
        Step(world, f, source, false);
    }

    /// <summary>Ab dieser Dichte gibt ein wilder Fleck Saatgut her.</summary>
    public float SeedSourceDensity { get; set; } = 0.25f;
    /// <summary>So lange dauert es, Saatgut zu sammeln (Tage).</summary>
    public float SeedDays { get; set; } = 0.05f;
    /// <summary>So weit suchen Förmlinge nach Saatgut (Felder).</summary>
    public int SeedSearchRange { get; set; } = 25;

    // ---------- Wegsuche ----------

    private readonly PriorityQueue<int, int> _open = new();
    private readonly Dictionary<int, int> _cameFrom = new();
    private readonly Dictionary<int, int> _costSoFar = new();

    /// <summary>Höchstens so viele Felder untersucht die Wegsuche.</summary>
    public int PathSearchLimit { get; set; } = 4000;

    /// <summary>Ein Schritt entlang eines geplanten Wegs; geplant wird neu, wenn sich das Ziel ändert oder der Weg versperrt ist.</summary>
    private void StepOnPath(World world, Foermling f, int target, bool run)
    {
        if (f.StepCooldown > 0) return;
        if (f.PathGoal != target || f.PathIndex >= f.Path.Count)
        {
            FindPath(world, f, f.Field, target, f.Path);
            f.PathGoal = target;
            f.PathIndex = 0;
        }
        if (f.PathIndex >= f.Path.Count)
        {
            // kein Weg (oder schon so nah wie möglich): aufgeben
            if (f.MoveOrder == target) f.MoveOrder = -1;
            f.PathGoal = -1;
            f.DecisionCooldown = 0;
            Wander(world, f);
            return;
        }
        int next = f.Path[f.PathIndex];
        if (!CanEnter(world, f, f.Field, next)) { f.PathGoal = -1; return; } // versperrt: nächstes Mal neu planen
        f.PathIndex++;
        MoveTo(f, next, run);
    }

    /// <summary>
    /// A*-Suche über Felder. Ist das Ziel nicht erreichbar, führt der Weg zum Feld, das ihm am nächsten kommt.
    /// Der Weg enthält das Startfeld nicht.
    /// </summary>
    public void FindPath(World world, Creature c, int from, int to, List<int> path)
    {
        path.Clear();
        if (from == to) return;
        var t = world.Terrain;
        var goal = t.CoordOf(to);
        int H(int i) => t.CoordOf(i).DistanceTo(goal);
        _open.Clear();
        _cameFrom.Clear();
        _costSoFar.Clear();
        _costSoFar[from] = 0;
        _open.Enqueue(from, H(from));
        int best = from, bestH = H(from), expanded = 0;
        while (_open.TryDequeue(out int cur, out _) && expanded++ < PathSearchLimit)
        {
            if (cur == to) { best = cur; break; }
            int hc = H(cur);
            if (hc < bestH) { bestH = hc; best = cur; }
            int g = _costSoFar[cur];
            for (int d = 0; d < 6; d++)
            {
                int j = t.NeighborIndices[cur * 6 + d];
                if (!CanEnter(world, c, cur, j)) continue;
                int ng = g + 2 + Math.Abs(t.Layers[j] - t.Layers[cur]); // Steigungen kosten etwas mehr
                if (_costSoFar.TryGetValue(j, out int old) && old <= ng) continue;
                _costSoFar[j] = ng;
                _cameFrom[j] = cur;
                _open.Enqueue(j, ng + 2 * H(j));
            }
        }
        for (int n = best; n != from; n = _cameFrom[n]) path.Add(n);
        path.Reverse();
    }
}
