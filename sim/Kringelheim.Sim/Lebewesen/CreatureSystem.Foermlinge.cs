using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Welt;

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
        foreach (var (offset, _) in HexCoord.SpiralOffsets(f.Species.Perception))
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
    }

    /// <returns>true, wenn die Handlung hier erledigt ist; sonst gilt das allgemeine Verhalten.</returns>
    private bool ActVillager(World world, Foermling f, float dt)
    {
        switch (f.Action)
        {
            case ActionKind.Eat: return EatFromStacks(world, f, dt);
            case ActionKind.Gather: Gather(world, f, dt); return true;
            case ActionKind.Haul: Haul(world, f); return true;
            case ActionKind.Walk:
                if (f.MoveOrder < 0 || f.Field == f.MoveOrder) { f.MoveOrder = -1; f.DecisionCooldown = 0; }
                else Step(world, f, f.MoveOrder, false);
                return true;
            case ActionKind.Idle: return true;
            case ActionKind.Wander: return WanderNearVillage(world, f);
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
            if (f.Hunger <= 0.02f) f.DecisionCooldown = 0;
            return true;
        }
        foreach (var s in world.Stacks.On(f.Field))
        {
            if (!s.Good.IsFood) continue;
            var good = s.Good;
            float n = world.Stacks.Take(f.Field, good, bite);
            Feed(f, n * good.Nutrition);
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

    private (Oekosystem.PlantPopulation Pop, HarvestRule Rule)? HarvestAt(World world, int field)
    {
        if (Villagers == null) return null;
        foreach (var pop in world.Ecology.Plants)
            if (Villagers.Harvest.TryGetValue(pop.Species.Id, out var rule) && pop.Density[field] - pop.Species.GrazeFloor > 0.02f)
                return (pop, rule);
        return null;
    }

    private bool IsHarvestGood(Good g) => Villagers != null && Villagers.Harvest.Values.Any(r => r.Good == g.Id);

    private void Gather(World world, Foermling f, float dt)
    {
        if (f.Carried != null && !IsHarvestGood(f.Carried)) { Haul(world, f); return; }
        var here = HarvestAt(world, f.Field);
        var good = here is { } h ? GoodsCatalog.Get(h.Rule.Good) : f.Carried;
        int cap = good?.Carry ?? 10;
        if (f.CarriedAmount >= cap - 0.01f) { Deliver(world, f); return; }

        if (here is { } found)
        {
            var (pop, rule) = found;
            float above = pop.Density[f.Field] - pop.Species.GrazeFloor;
            float take = Math.Min(Math.Min(above, HarvestRate * dt), (cap - f.CarriedAmount) / rule.PerDensity);
            pop.Density[f.Field] -= take;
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
