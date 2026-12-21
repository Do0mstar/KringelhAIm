using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Blöcke bauen (M1 Schritt 3, ADR 0023/0025): Förmlinge arbeiten an fertig geplanten Bauräumen Block für Block, von
/// unten nach oben. Material und Arbeit liegen am Block, nicht beim Förmling: Wer unterbricht (essen, schlafen), trägt
/// sein Material weiter oder liefert es ab, und wer weitermacht, setzt dort fort. So wird nichts doppelt verbraucht.
/// </summary>
public sealed partial class CreatureSystem
{
    private void FormWork(World world, Foermling f, float dt)
    {
        var t = world.Terrain;
        var plot = world.Building.FormPlotById(f.WorkForm);
        var block = plot?.NextBlock(world.Tick);
        if (plot == null || block == null) { f.WorkForm = -1; f.DecisionCooldown = 0; return; }
        int work = plot.Field;

        // 1. Material heranschaffen
        if (!block.HasMaterial)
        {
            var good = GoodsCatalog.Get(block.Material.Good);
            float need = block.Cost - block.Delivered;
            if (f.Carried != null && f.Carried != good) { Deliver(world, f); return; }
            // so viel holen, wie die Blöcke aus diesem Material noch brauchen, höchstens eine Traglast
            float open = plot.Shapes.Where(x => !x.Built && x.Material == block.Material).Sum(x => x.Cost - x.Delivered);
            float want = Math.Min(Math.Max(need, open), good.Carry);
            if (f.Carried == good && f.CarriedAmount >= want - 0.01f)
            {
                if (!Reaches(t, f.Field, work)) { Step(world, f, work, false); return; }
                // auf die Blöcke verteilen, die noch Material brauchen: erst der nächste, dann die übrigen in Bauordnung
                foreach (var s in plot.Shapes.Where(x => !x.Built && x.Material == block.Material).OrderBy(x => x.K0).ThenBy(x => x.Id).Prepend(block))
                {
                    float put = Math.Min(s.Cost - s.Delivered, f.CarriedAmount);
                    if (put <= 0f) continue;
                    s.Delivered += put;
                    f.CarriedAmount -= put;
                    if (f.CarriedAmount < 0.01f) break;
                }
                if (f.CarriedAmount < 0.01f) { f.Carried = null; f.CarriedAmount = 0f; }
                f.WorkSource = -1;
                return;
            }
            FetchMaterial(world, f, block, work, good, want, dt);
            return;
        }

        // 2. Bauen
        if (!Reaches(t, f.Field, work)) { Step(world, f, work, false); return; }
        block.Progress += dt;
        if (block.Progress < block.WorkDays) return;
        world.Building.CompleteForm(world, plot, block);
        if (world.Log.On(LogTopic.Bau))
            world.Log.Write(world, LogTopic.Bau, $"{Who(f)} baut {block.Kind} aus {block.Material.Name} (Bauraum {plot.Id}, Block {block.Id})");
        f.DecisionCooldown = 0;
    }
}
