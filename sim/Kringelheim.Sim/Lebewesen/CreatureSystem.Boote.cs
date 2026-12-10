using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Boote (ADR 0015): Förmlinge bauen sie am Ufer aus Holz, steigen am Liegeplatz ein, fahren über tiefes Wasser
/// zum besten Fischgrund in Reichweite, fischen dort mit dem Netz und bringen den Fang zurück an Land.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>So weit (in Feldern über Wasser) fährt ein Förmling vom Liegeplatz hinaus.</summary>
    public int BoatRange { get; set; } = 10;
    /// <summary>So viel Fisch-Dichte fängt ein Förmling je Tag mit dem Netz vom Boot aus.</summary>
    public float NetRate { get; set; } = 2f;

    private readonly Queue<(int Field, int Dist)> _boatQueue = new();
    private readonly HashSet<int> _boatSeen = new();

    /// <summary>Freies Boot in der Nähe und der beste Fischgrund, den man damit erreicht.</summary>
    private void PerceiveBoats(World world, Foermling f, ref Perception p)
    {
        p.BoatDock = -1;
        p.BoatFishField = -1;
        p.BoatFishScore = 0f;
        var v = world.Village;
        if (v.Boats.Count == 0 || Villagers == null) return;
        var t = world.Terrain;
        var here = t.CoordOf(f.Field);
        Boat? boat = f.Boat;
        if (boat == null)
        {
            int bestD = GatherRange + 1;
            foreach (var b in v.Boats)
            {
                if (!b.IsFree) continue;
                int d = here.DistanceTo(t.CoordOf(b.Dock));
                if (d < bestD) { bestD = d; boat = b; }
            }
        }
        if (boat == null) return;
        p.BoatDock = boat.Dock;

        // Breitensuche über befahrbares Wasser ab dem Liegeplatz
        var prefs = FishPrefs(world.Ecology, f.Species);
        var fish = world.Ecology.Fish;
        var nb = t.NeighborIndices;
        _boatQueue.Clear();
        _boatSeen.Clear();
        _boatQueue.Enqueue((boat.Dock, 0));
        _boatSeen.Add(boat.Dock);
        while (_boatQueue.Count > 0)
        {
            var (i, dist) = _boatQueue.Dequeue();
            if (i != boat.Dock)
            {
                float score = FishValueAt(fish, prefs, i) / (1f + 0.1f * dist);
                if (score > p.BoatFishScore && score > MinFood * 0.5f) { p.BoatFishScore = score; p.BoatFishField = i; }
            }
            if (dist >= BoatRange) continue;
            for (int k = 0; k < 6; k++)
            {
                int j = nb[i * 6 + k];
                if (j < 0 || !_boatSeen.Add(j) || !Boat.IsWater(world, j)) continue;
                _boatQueue.Enqueue((j, dist + 1));
            }
        }
    }

    private void BoatFish(World world, Foermling f, float dt)
    {
        var v = world.Village;
        var fishGood = GoodsCatalog.Get("fisch");
        if (f.Boat == null)
        {
            if (f.Carried != null && f.CarriedAmount > 0f && f.Carried != fishGood) { Deliver(world, f); return; }
            var boat = v.BoatAt(f.FishDock);
            if (boat == null || !boat.IsFree || f.TargetField < 0) { f.DecisionCooldown = 0; return; }
            if (f.Field != boat.Dock) { Step(world, f, boat.Dock, false); return; }
            // einsteigen
            boat.UserId = f.Id;
            boat.Field = f.Field;
            f.Boat = boat;
            f.PathGoal = -1;
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} steigt am Ufer {boat.Dock} ins Boot {boat.Id}");
        }
        var b = f.Boat;
        b.Field = f.Field;
        bool full = f.Carried == fishGood && f.CarriedAmount >= fishGood.Carry - 0.01f;
        // Durst, Müdigkeit oder Hunger ohne Fang an Bord: heimfahren
        bool needsShore = f.Thirst > 0.6f || f.Tiredness > 0.85f || (f.Hunger > 0.6f && f.Carried != fishGood);
        if (full || needsShore || f.TargetField < 0)
        {
            if (f.Field != b.Dock) { Step(world, f, b.Dock, false); return; }
            LeaveBoat(world, f);
            f.DecisionCooldown = 0; // als Nächstes: Fang ins Lager tragen
            return;
        }
        if (f.Field != f.TargetField) { Step(world, f, f.TargetField, false); return; }

        // mit dem Netz fischen, auf dem Feld unter dem Boot
        Oekosystem.FishPopulation? best = null;
        HarvestRule? rule = null;
        float bestAbove = 0.02f;
        foreach (var pop in world.Ecology.Fish)
        {
            if (Villagers == null || !Villagers.Harvest.TryGetValue(pop.Species.Id, out var r)) continue;
            float above = pop.Density[f.Field] - pop.Species.CatchFloor;
            if (above > bestAbove) { bestAbove = above; best = pop; rule = r; }
        }
        if (best == null || rule == null)
        {
            f.DecisionCooldown = 0; // leergefischt: neuen Fischgrund suchen oder heimfahren
            return;
        }
        float take = Math.Min(Math.Min(bestAbove, NetRate * dt), (fishGood.Carry - f.CarriedAmount) / rule.PerDensity);
        best.Density[f.Field] -= take;
        f.Carried = fishGood;
        f.CarriedAmount += take * rule.PerDensity;
    }

    /// <summary>Aussteigen: das Boot liegt wieder am Liegeplatz.</summary>
    private static void LeaveBoat(World world, Foermling f)
    {
        if (f.Boat is not { } b) return;
        b.UserId = -1;
        b.Field = b.Dock;
        f.Boat = null;
        f.PathGoal = -1;
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} legt mit Boot {b.Id} am Ufer {b.Dock} an");
    }

    /// <summary>Am Boot bauen: Holz heranschaffen, dann zimmern.</summary>
    private void BoatWork(World world, Foermling f, float dt)
    {
        var v = world.Village;
        var t = world.Terrain;
        var boat = v.BoatById(f.WorkBoat);
        if (boat == null || !boat.NeedsWork(world.Tick)) { f.WorkBoat = -1; f.DecisionCooldown = 0; return; }
        if (!boat.HasMaterial)
        {
            var good = GoodsCatalog.Get(boat.Material.Good);
            float need = boat.Cost - boat.Delivered;
            if (f.Carried != null && f.Carried != good) { Deliver(world, f); return; }
            if (f.Carried == good && f.CarriedAmount >= Math.Min(need, good.Carry) - 0.01f)
            {
                if (!Reaches(t, f.Field, boat.Dock)) { Step(world, f, boat.Dock, false); return; }
                float put = Math.Min(need, f.CarriedAmount);
                boat.Delivered += put;
                f.CarriedAmount -= put;
                if (f.CarriedAmount < 0.01f) { f.Carried = null; f.CarriedAmount = 0f; }
                f.WorkSource = -1;
                v.BoatVersion++;
                return;
            }
            FetchMaterial(world, f, boat, boat.Dock, good, Math.Min(need, good.Carry), dt);
            return;
        }
        if (!Reaches(t, f.Field, boat.Dock)) { Step(world, f, boat.Dock, false); return; }
        // Fortschritt am Boot: wer unterbricht (schlafen, essen) oder wer mithilft, macht dort weiter
        boat.Progress += dt;
        if (boat.Progress < Boat.WorkDays) return;
        boat.Stage = BoatStage.Built;
        boat.Field = boat.Dock;
        v.BoatVersion++;
        v.Record(world.Tick, $"{f.Name} hat ein Boot gebaut.");
        if (world.Log.On(LogTopic.Bau)) world.Log.Write(world, LogTopic.Bau, $"{Who(f)} baut Boot {boat.Id} am Ufer {boat.Dock} fertig");
        f.WorkBoat = -1;
        f.DecisionCooldown = 0;
    }
}
