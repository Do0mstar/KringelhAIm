using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Bauen (Meilenstein 2, Schritt 2): Förmlinge arbeiten an Bauplänen in drei Schritten. Erst ebnen sie das Gelände
/// unter dem Bauteil ein, dann tragen sie Material heran (aus Stapeln oder aus der Natur), dann bauen sie.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>So lange dauert es, ein Feld um eine Schicht abzutragen oder aufzuschütten (Tage).</summary>
    public float LevelDays { get; set; } = 0.2f;
    /// <summary>So weit suchen Förmlinge nach Baumaterial (Felder).</summary>
    public int MaterialSearchRange { get; set; } = 25;

    private static bool Reaches(TerrainGrid t, int from, int to) => from == to || t.CoordOf(from).DistanceTo(t.CoordOf(to)) <= 1;

    private void BuildWork(World world, Foermling f, BuildPlan plan, float dt)
    {
        var t = world.Terrain;
        var site = plan.Site;
        int work = site.WorkField(t, plan.Key);

        // 1. Einebnen: jedes Feld unter dem Bauteil auf die Schicht des Bauplatzes
        foreach (int i in site.FieldsUnder(t, plan.Key))
        {
            if (i < 0 || t.Layers[i] == site.Layer) continue;
            if (!Reaches(t, f.Field, i)) { Step(world, f, i, false); return; }
            f.WorkProgress += dt;
            if (f.WorkProgress < LevelDays) return;
            f.WorkProgress = 0f;
            BuildingState.LevelStep(world, i, site.Layer);
            return;
        }

        // 2. Material heranschaffen
        if (!plan.HasMaterial)
        {
            var good = GoodsCatalog.Get(plan.Material.Good);
            float need = plan.Cost - plan.Delivered;
            if (f.Carried != null && f.Carried != good) { Deliver(world, f); return; }
            if (f.Carried == good && f.CarriedAmount >= Math.Min(need, good.Carry) - 0.01f)
            {
                if (!Reaches(t, f.Field, work)) { Step(world, f, work, false); return; }
                float put = Math.Min(need, f.CarriedAmount);
                plan.Delivered += put;
                f.CarriedAmount -= put;
                if (f.CarriedAmount < 0.01f) { f.Carried = null; f.CarriedAmount = 0f; }
                f.WorkSource = -1;
                return;
            }
            FetchMaterial(world, f, plan, work, good, Math.Min(need, good.Carry), dt);
            return;
        }

        // 3. Bauen
        if (!Reaches(t, f.Field, work)) { Step(world, f, work, false); return; }
        f.WorkProgress += dt;
        if (f.WorkProgress < plan.Material.WorkDays(plan.Key.Kind)) return;
        f.WorkProgress = 0f;
        // Gehölz unter dem Bauteil weicht; sein Holz bleibt liegen
        float canopy = 0f;
        foreach (int i in site.FieldsUnder(t, plan.Key))
        {
            if (i < 0) continue;
            foreach (var pop in world.Ecology.Plants)
                if (pop.Species.Stratum == Oekosystem.Stratum.Canopy) { canopy += pop.Density[i]; pop.Density[i] = 0f; }
        }
        if (world.Log.On(LogTopic.Bau))
            world.Log.Write(world, LogTopic.Bau, $"{Who(f)} baut {plan.Key.Kind} aus {plan.Material.Name} fertig (Bauplatz {site.Id}, Bauplan {plan.Id}, {plan.Key})");
        if (canopy > 0.05f) world.Stacks.Put(work, GoodsCatalog.Get("holz"), MathF.Round(canopy * WoodPerCanopy));
        world.Building.Complete(plan);
        f.DecisionCooldown = 0;
    }

    /// <summary>Material holen: aus einem Stapel, sonst aus der Natur im bekannten Gebiet; ohne Fundort wartet der Bauplan einen Tag.</summary>
    private void FetchMaterial(World world, Foermling f, IMaterialOrder plan, int work, Good good, float want, float dt) =>
        FetchMaterial(world, f, plan, plan.Material.Source, work, good, want, dt);

    /// <summary>
    /// Material holen für ein Bauteil, ein Boot oder ein Sammelziel. Für ein Sammelziel (<see cref="GatherGoal"/>) zählen Stapel im
    /// Lager nicht als Quelle, sonst trüge der Förmling das Lager in sich selbst.
    /// </summary>
    private void FetchMaterial(World world, Foermling f, IMaterialWait plan, MaterialSource src, int work, Good good, float want, float dt)
    {
        var t = world.Terrain;
        bool fromStorage = plan is not GatherGoal;

        // an einem Stapel?
        if ((fromStorage || !world.Village.Storage[f.Field]) && world.Stacks.On(f.Field).Any(s => s.Good == good))
        {
            f.CarriedAmount += world.Stacks.Take(f.Field, good, want - f.CarriedAmount);
            f.Carried = good;
            return;
        }
        // an einem Fundort?
        if ((f.WorkSource == f.Field || f.WorkSource < 0) && IsSource(world, src, f.Field))
        {
            f.WorkProgress += dt;
            if (f.WorkProgress < src.Days) return;
            f.WorkProgress = 0f;
            if (src.Kind == SourceKind.Tree)
            {
                // Holz schlagen: das dichteste Gehölz verliert an Dichte
                var tree = world.Ecology.Plants.Where(p => p.Species.Stratum == Oekosystem.Stratum.Canopy).OrderByDescending(p => p.Density[f.Field]).First();
                tree.Density[f.Field] = Math.Max(0f, tree.Density[f.Field] - src.DensityPerUnit);
            }
            f.Carried = good;
            f.CarriedAmount += 1f;
            if (f.CarriedAmount >= want - 0.01f) f.WorkSource = -1;
            else f.WorkSource = f.Field;
            return;
        }

        // Fundort suchen (nur, wenn der gemerkte nicht mehr taugt)
        if (f.WorkSource < 0 || f.WorkSource == f.Field
            || !((StackHas(world, f.WorkSource, good) && (fromStorage || !world.Village.Storage[f.WorkSource])) || IsSource(world, src, f.WorkSource)))
            f.WorkSource = FindMaterial(world, f, good, src, fromStorage);
        if (f.WorkSource < 0)
        {
            if (f.Carried != good || f.CarriedAmount <= 0f)
            {
                plan.NoMaterialUntil = world.Tick + world.Calendar.TicksPerDay;
                f.DecisionCooldown = 0;
                return;
            }
            // nichts mehr zu finden: getragenes Material abliefern, auch wenn es nicht ganz reicht
            if (plan is not IMaterialOrder order) { Deliver(world, f); return; } // Sammelziel: ins Lager
            if (!Reaches(t, f.Field, work)) { Step(world, f, work, false); return; }
            if (order is Bauen.FormBlock block)
            {
                // ein Block nimmt nur, was ihm fehlt; der Rest bleibt in der Hand für den nächsten Block
                float put = Math.Min(f.CarriedAmount, block.Cost - block.Delivered);
                block.Delivered += put;
                f.CarriedAmount -= put;
                if (f.CarriedAmount < 0.01f) { f.Carried = null; f.CarriedAmount = 0f; }
                return;
            }
            order.Delivered += f.CarriedAmount;
            f.Carried = null;
            f.CarriedAmount = 0f;
            return;
        }
        f.TargetField = f.WorkSource;
        Step(world, f, f.WorkSource, false);
    }

    /// <summary>
    /// Für ein Sammelziel sammeln (Meilenstein 1): das Gut von herumliegenden Stapeln oder aus der Natur holen, bis die Hände
    /// voll sind oder das Lager genug hat, und es ins Lager tragen. Sammeln und Tragen wie beim Material für Baupläne.
    /// </summary>
    private void GatherGoalWork(World world, Foermling f, float dt)
    {
        var v = world.Village;
        var goal = v.GatherGoalById(f.WorkGoal);
        var good = goal?.Good;
        if (goal == null || good?.Source == null)
        {
            f.WorkGoal = -1;
            if (f.Carried != null && f.CarriedAmount > 0f) Deliver(world, f); else f.DecisionCooldown = 0;
            return;
        }
        if (f.Carried != null && f.Carried != good) { Deliver(world, f); return; }
        bool carrying = f.Carried == good && f.CarriedAmount > 0f;
        float missing = goal.Target - goal.Stored(world);
        if (missing <= 0.01f || world.Tick < goal.NoMaterialUntil)
        {
            // genug im Lager oder nirgends ein Fundort: Getragenes abliefern, dann etwas anderes tun
            if (carrying) Deliver(world, f); else f.DecisionCooldown = 0;
            return;
        }
        float want = Math.Max(1f, Math.Min(good.Carry, MathF.Ceiling(missing)));
        if (carrying && f.CarriedAmount >= want - 0.01f) { Deliver(world, f); return; }
        int storage = v.NearestStorage(world.Terrain, f.Field);
        if (storage < 0) { f.DecisionCooldown = 0; return; }
        FetchMaterial(world, f, goal, good.Source, storage, good, want, dt);
    }

    private static bool StackHas(World world, int field, Good good) => world.Stacks.On(field).Any(s => s.Good == good);

    private int FindMaterial(World world, Foermling f, Good good, MaterialSource src, bool fromStorage = true)
    {
        var t = world.Terrain;
        var v = world.Village;
        var here = t.CoordOf(f.Field);
        int best = -1, bestD = int.MaxValue;
        foreach (var s in world.Stacks.All)
        {
            if (s.Good != good || !v.IsKnown(s.Field) || (!fromStorage && v.Storage[s.Field])) continue;
            int d = here.DistanceTo(t.CoordOf(s.Field));
            if (d < bestD) { bestD = d; best = s.Field; }
        }
        if (best >= 0) return best;
        foreach (var (offset, _) in HexCoord.SpiralOffsets(MaterialSearchRange))
        {
            var (col, row) = (here + offset).ToOffset();
            if (!t.InBounds(col, row)) continue;
            int j = row * t.Width + col;
            if (v.IsKnown(j) && IsSource(world, src, j)) return j;
        }
        return -1;
    }

    /// <summary>Gibt das Feld das Material in der Natur her? Nicht auf Äckern, Lagern oder unter Bauplätzen.</summary>
    private static bool IsSource(World world, MaterialSource src, int field)
    {
        var t = world.Terrain;
        var e = world.Ecology;
        if (t.Layers[field] <= TerrainGrid.WaterLayer || e.WaterDepth[field] > 0.3f) return false;
        if (world.Village.Farms.ContainsKey(field) || world.Village.Storage[field] || world.Building.Occupied[field]) return false;
        switch (src.Kind)
        {
            case SourceKind.Tree:
                float canopy = 0f;
                foreach (var p in e.Plants) if (p.Species.Stratum == Oekosystem.Stratum.Canopy) canopy += p.Density[field];
                return canopy >= src.MinDensity;
            case SourceKind.Wet:
                return e.Moisture[field] >= src.MinMoisture;
            case SourceKind.Field:
                // Feldsteine: am Bach oder Teich (ein Nachbar führt Süßwasser) …
                for (int d = 0; d < 6; d++)
                {
                    int j = t.NeighborIndices[field * 6 + d];
                    if (j >= 0 && t.Layers[j] > TerrainGrid.WaterLayer && e.WaterDepth[j] > 0.05f) return true;
                }
                // … oder auf ebenem, trockenem Boden: kein Nachbar mehr als eine Schicht höher oder tiefer
                if (e.Moisture[field] > src.MaxMoisture) return false;
                for (int d = 0; d < 6; d++)
                {
                    int j = t.NeighborIndices[field * 6 + d];
                    if (j >= 0 && Math.Abs(t.Layers[j] - t.Layers[field]) > 1) return false;
                }
                return true;
            default:
                if (t.Elevation(field) >= src.MinElevation) return true;
                // Felsstufe: ein Nachbar liegt mindestens zwei Schichten höher
                for (int d = 0; d < 6; d++)
                {
                    int j = t.NeighborIndices[field * 6 + d];
                    if (j >= 0 && t.Layers[j] - t.Layers[field] >= 2) return true;
                }
                return false;
        }
    }
}
