using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Töpfern ohne Aufträge (Adrian, 23.12.2026): Der Spieler baut Lehmplatz und Töpfertisch, die Förmlinge sorgen selbst
/// dafür, dass ein paar Schalen da sind. Sie stechen Lehm, formen am Tisch, brennen im Feuer, füllen die Schalen am
/// Süßwasser und stellen sie ins Lager. Wer Durst hat und kein Wasser in Sicht, trinkt dort daraus, auch wenn die
/// Trinkstellen trocken sind. Was gerade dran ist, entscheidet jeder nach dem, was er weiß: seine gemerkten Plätze, das
/// Lager und was er sieht. Fehlt ein Ort, sagt es einer.
/// </summary>
public sealed partial class CreatureSystem
{
    public const string ClayGood = "lehm";

    /// <summary>Töpferei; ohne sie töpfert niemand.</summary>
    public PotterySystem? Pottery { get; set; }
    /// <summary>So viele Gefäße will das Dorf je Kopf haben.</summary>
    public float VesselsPerHead { get; set; } = 1f;
    /// <summary>So viel Lehm (Einheiten) soll im Lager liegen.</summary>
    public float ClayStock { get; set; } = 3f;
    /// <summary>Tage für eine Einheit Lehm am Lehmplatz, für eine Schale am Tisch.</summary>
    public float DigDays { get; set; } = 0.04f;
    public float FormDays { get; set; } = 0.06f;
    /// <summary>Ohne Trittfläche bleibt er so oft beim Stechen stecken und braucht so lange (Tage), um wieder freizukommen.</summary>
    public float StuckChance { get; set; } = 0.3f;
    public float StuckDays { get; set; } = 0.05f;
    /// <summary>So viele Gefäße trägt er auf einmal.</summary>
    public int CarryVessels { get; set; } = 3;
    /// <summary>So viel Durst stillt ein Schluck aus einem Gefäß.</summary>
    public float ThirstPerSip { get; set; } = 0.35f;
    /// <summary>So oft (Tage) sagt höchstens einer im Dorf, was zum Töpfern fehlt.</summary>
    public float PotteryNoteDays { get; set; } = 2f;

    // ---------- Wahrnehmen ----------

    private void PerceivePottery(World world, Foermling f, ref Perception p)
    {
        p.PotteryStep = PotteryStep.None;
        p.PotterySpot = p.PotteryField = p.PotteryWater = p.VesselWaterField = -1;
        var v = world.Village;
        if (v.Vessels.Count == 0 && f.Spots.Count == 0) return;
        var t = world.Terrain;
        var here = t.CoordOf(f.Field);

        // Wasser in Schalen am Lager: das weiß jeder, wie was im Lager zu essen ist
        int best = int.MaxValue;
        foreach (var x in v.Vessels)
        {
            if (x.Carrier >= 0 || x.State != VesselState.Fired || x.Water < 0.5f || !v.Storage[x.Field]) continue;
            int d = here.DistanceTo(t.CoordOf(x.Field));
            if (d < best) (best, p.VesselWaterField, p.VesselWaterDistance) = (d, x.Field, d);
        }
        if (f.IsPlayer || Pottery == null) return;

        int sight = Math.Max(1, (int)MathF.Round(f.Senses.SightRange(f.Species)));
        bool Knows(Vessel x) => x.Carrier < 0 && (v.Storage[x.Field] || f.Spots.Exists(k => k.Field == x.Field) || here.DistanceTo(t.CoordOf(x.Field)) <= sight);
        KnownSpot? Nearest(SpotKind kind, Func<KnownSpot, bool>? ok = null)
        {
            KnownSpot? n = null;
            int nd = int.MaxValue;
            foreach (var k in f.Spots)
            {
                if (k.Kind != kind || !k.Usable || ok != null && !ok(k)) continue;
                int d = here.DistanceTo(t.CoordOf(k.Field));
                if (d < nd) (nd, n) = (d, k);
            }
            return n;
        }
        int Others(PotteryStep step) => v.Members.Count(m => m != f && m.Alive && m.Action == ActionKind.Potter && m.PotteryStep == step);
        Vessel? NearestVessel(Func<Vessel, bool> which)
        {
            Vessel? n = null;
            int nd = int.MaxValue;
            foreach (var x in v.Vessels)
            {
                if (!which(x) || !Knows(x)) continue;
                int d = here.DistanceTo(t.CoordOf(x.Field));
                if (d < nd) (nd, n) = (d, x);
            }
            return n;
        }
        int want = (int)MathF.Ceiling(VesselsPerHead * v.Members.Count(m => m.Alive));
        bool short_ = v.Vessels.Count < want;
        var clay = GoodsCatalog.Get(ClayGood);
        bool carriesClay = f.Carried == clay && f.CarriedAmount >= 0.99f;
        float stored = world.Stacks.Total(v.StorageFields, g => g == clay);

        // 1. Füllen: leere gebrannte Gefäße und Süßwasser, das er kennt; volle, die draußen stehen, ins Lager tragen
        int water = p.WaterField >= 0 && FreshWaterAt(world, p.WaterField) ? p.WaterField
            : f.KnownWater >= 0 && !SawDry(world, f, f.KnownWater) ? f.KnownWater : -1;
        int care = v.Vessels.Count(x => x.Carrier < 0 && NeedsCare(v, x));
        if (care > CarryVessels * Others(PotteryStep.Fill)
            && NearestVessel(x => NeedsCare(v, x) && (water >= 0 || x.Water >= x.Capacity * 0.5f)) is { } empty)
        {
            (p.PotteryStep, p.PotteryField, p.PotteryWater) = (PotteryStep.Fill, empty.Field, water);
            return;
        }
        // 2. Brennen: Rohlinge und eine Feuerstelle, an der Feuer brennt oder sich machen lässt
        bool wood = world.Stacks.Total(v.StorageFields, g => g.Id == FireSystem.FuelGood) >= 1f;
        int raws = v.Vessels.Count(x => x.State == VesselState.Raw && x.Carrier < 0);
        if (raws > CarryVessels * Others(PotteryStep.Fire)
            && NearestVessel(x => x.State == VesselState.Raw) is { } raw
            && Nearest(SpotKind.Fireplace, k => k.Fuel > 0.01f || k.Sticks > 0 || wood) is { } fire)
        {
            (p.PotteryStep, p.PotterySpot, p.PotteryField) = (PotteryStep.Fire, fire.SpotId, raw.Field);
            return;
        }
        // Gefäße stehen in einer Feuerstelle, die er aus gesehen hat: nachlegen, damit sie fertig werden
        if (wood && Others(PotteryStep.Fire) == 0 && Fires != null
            && Nearest(SpotKind.Fireplace, k => k.Fuel <= 0.01f && v.Vessels.Exists(x => x.State == VesselState.Firing && x.Field == k.Field && x.Carrier < 0)) is { } cold)
        {
            (p.PotteryStep, p.PotterySpot, p.PotteryField) = (PotteryStep.Fire, cold.SpotId, -1);
            return;
        }
        var table = Nearest(SpotKind.PotteryTable);
        var pit = Nearest(SpotKind.ClayPit);
        // 3. Formen: es fehlen Gefäße, der Tisch ist bekannt, Lehm ist da
        if (short_ && table != null && (carriesClay || stored >= 1f) && Others(PotteryStep.Form) == 0)
        {
            (p.PotteryStep, p.PotterySpot) = (PotteryStep.Form, table.SpotId);
            return;
        }
        // 4. Lehm holen, damit am Tisch etwas zu formen ist
        if (short_ && table != null && pit != null && stored < ClayStock && !carriesClay && Others(PotteryStep.Dig) == 0)
        {
            (p.PotteryStep, p.PotterySpot) = (PotteryStep.Dig, pit.SpotId);
            return;
        }
        // Es fehlen Gefäße, und er weiß schon von einem Töpferort: Er sagt, was fehlt
        if (short_ && (table != null || pit != null) && world.Tick - v.PotteryNoteTick >= PotteryNoteDays * world.Calendar.TicksPerDay)
        {
            string? missing = table == null ? "ein Töpfertisch: ein Tisch mit einem Lehmklumpen darauf"
                : pit == null && stored < 1f ? "ein Lehmplatz: Stöcke in einer Reihe an einem rotbraunen Ufer"
                : null;
            if (missing == null) return;
            v.PotteryNoteTick = world.Tick;
            Show(world, f, new Picture(Sign.Question), world.Calendar.TicksPerDay / 24);
            v.Record(world.Tick, $"{f.Name}: „Für Schalen fehlt noch {missing}.“");
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} sagt, zum Töpfern fehlt {missing}");
        }
    }

    /// <summary>Gebrannt und leer, oder voll, aber nicht im Lager.</summary>
    private static bool NeedsCare(VillageState v, Vessel x) => x.State == VesselState.Fired && (x.Water < x.Capacity * 0.5f || !v.Storage[x.Field]);

    /// <summary>Echtes Süßwasser auf oder neben dem Feld (kein bloß nasser Boden): dort lassen sich Schalen füllen.</summary>
    public bool FreshWaterAt(World world, int field)
    {
        var t = world.Terrain;
        if (field < 0 || t.Layers[field] <= Welt.TerrainGrid.WaterLayer) return false;
        if (HasFreshWater(world, field)) return true;
        for (int d = 0; d < 6; d++)
        {
            int j = t.NeighborIndices[field * 6 + d];
            if (j >= 0 && t.Layers[j] > Welt.TerrainGrid.WaterLayer && HasFreshWater(world, j)) return true;
        }
        return false;
    }

    // ---------- Handeln ----------

    private void Potter(World world, Foermling f, float dt)
    {
        if (Pottery == null) { f.DecisionCooldown = 0; return; }
        switch (f.PotteryStep)
        {
            case PotteryStep.Dig: DigClay(world, f, dt); break;
            case PotteryStep.Form: FormVessel(world, f, dt); break;
            case PotteryStep.Fire: FireVessels(world, f); break;
            case PotteryStep.Fill: FillVessels(world, f); break;
            default: f.DecisionCooldown = 0; break;
        }
    }

    private void DigClay(World world, Foermling f, float dt)
    {
        var clay = GoodsCatalog.Get(ClayGood);
        if (f.Carried != null && f.Carried != clay || f.Carried == clay && f.CarriedAmount >= clay.Carry - 0.01f) { Deliver(world, f); return; }
        if (ReachSpot(world, f) is not { } pit) return;
        f.PotteryProgress += dt * JoySpeed(f);
        if (f.PotteryProgress < DigDays) return;
        f.PotteryProgress = 0f;
        if (!pit.Footing && Pottery!.Chance(StuckChance))
        {
            // ohne Trittfläche: er steckt fest und kommt verdreckt zurück
            f.PotteryProgress = -StuckDays;
            f.MuddyUntil = world.Tick + world.Calendar.TicksPerDay / 2;
            Enjoy(world, f, FunKind.Stuck, -0.05f, pit.Id, -0.5f);
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} steckt am Lehmplatz {pit.Id} im Lehm fest");
            return;
        }
        f.Carried = clay;
        f.CarriedAmount += 1f;
        pit.Dug += 1f;
        world.Building.TouchSpot(pit);
        if (f.CarriedAmount >= clay.Carry - 0.01f && world.Log.On(LogTopic.Dorf))
            world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} hat am Lehmplatz {pit.Id} {EventLog.Num(f.CarriedAmount)} Lehm gestochen");
    }

    private void FormVessel(World world, Foermling f, float dt)
    {
        var clay = GoodsCatalog.Get(ClayGood);
        bool has = f.Carried == clay && f.CarriedAmount >= 0.99f;
        if (f.Carried != null && !has) { Deliver(world, f); return; }
        if (!has && !Fetch(world, f, ClayGood, ClayStock)) return;
        if (ReachSpot(world, f) is not { } table) return;
        f.PotteryProgress += dt * JoySpeed(f);
        if (f.PotteryProgress < FormDays) return;
        f.PotteryProgress = 0f;
        var x = Pottery!.Form(world, f, table.Field);
        Use(f, 1f);
        Enjoy(world, f, FunKind.Potted, 0.05f + 0.1f * x.Beauty, table.Id, 0.3f + 0.7f * x.Beauty);
        string text = $"{f.Name} hat am Töpfertisch eine {x.Look}e {x.Name} geformt.";
        world.Village.Record(world.Tick, text);
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{text} Können {EventLog.Num(f.PotterySkill)}");
        int want = (int)MathF.Ceiling(VesselsPerHead * world.Village.Members.Count(m => m.Alive));
        if (f.Carried == null || world.Village.Vessels.Count >= want) f.DecisionCooldown = 0;
    }

    private IEnumerable<Vessel> Held(World world, Foermling f) => world.Village.Vessels.Where(x => x.Carrier == f.Id);

    /// <summary>Hebt bis zu <see cref="CarryVessels"/> passende Gefäße auf seinem Feld auf; false, wenn keins da war.</summary>
    private bool PickUp(World world, Foermling f, Func<Vessel, bool> which)
    {
        int n = 0;
        foreach (var x in world.Village.Vessels)
        {
            if (n >= CarryVessels) break;
            if (x.Carrier >= 0 || x.Field != f.Field || !which(x)) continue;
            x.Carrier = f.Id;
            n++;
        }
        if (n > 0) world.Village.VesselVersion++;
        return n > 0;
    }

    private void FireVessels(World world, Foermling f)
    {
        bool wood = f.Carried?.Id == FireSystem.FuelGood && f.CarriedAmount >= 1f;
        if (f.Carried != null && !wood) { Deliver(world, f); return; }
        var held = Held(world, f).ToList();
        if (held.Count == 0 && f.PotteryField >= 0)
        {
            if (f.Field != f.PotteryField) { Step(world, f, f.PotteryField, false); return; }
            if (!PickUp(world, f, x => x.State == VesselState.Raw)) f.DecisionCooldown = 0;
            return;
        }
        // brennt dort nichts und liegen keine Stöcke im Ring, bringt er Holz mit
        if (f.Spots.Find(k => k.SpotId == f.UseSpot) is not { } known) { f.DecisionCooldown = 0; return; }
        if (!wood && known.Fuel <= 0.01f && known.Sticks == 0 && !Fetch(world, f, FireSystem.FuelGood, KindleWood)) return;
        if (ReachSpot(world, f) is not { } fire) return;
        foreach (var x in held) (x.Carrier, x.Field, x.State) = (-1, fire.Field, VesselState.Firing);
        world.Village.VesselVersion++;
        if (Fires != null && Fires.FireOfSpot(fire.Id) is not { Lit: true })
        {
            float used = Fires.Kindle(world, fire, wood ? f.CarriedAmount : 0f);
            if (wood) Use(f, used);
        }
        See(world, f, fire, Fires);
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} stellt {held.Count} Gefäße ins Feuer {fire.Id}");
        f.DecisionCooldown = 0;
    }

    private void FillVessels(World world, Foermling f)
    {
        if (f.Carried != null) { Deliver(world, f); return; }
        var held = Held(world, f).ToList();
        if (held.Count == 0)
        {
            if (f.Field != f.PotteryField) { Step(world, f, f.PotteryField, false); return; }
            if (!PickUp(world, f, x => NeedsCare(world.Village, x))) f.DecisionCooldown = 0;
            return;
        }
        if (f.PotteryWater >= 0 && held.Any(x => x.Water < x.Capacity * 0.5f))
        {
            if (f.Field != f.PotteryWater) { Step(world, f, f.PotteryWater, false); return; }
            if (!FreshWaterAt(world, f.Field))
            {
                // ausgetrocknet: er merkt es sich und überlegt neu
                f.DryWater[f.Field] = world.Tick;
                if (f.KnownWater == f.Field) f.KnownWater = -1;
                f.DecisionCooldown = 0;
                return;
            }
            foreach (var x in held) x.Water = x.Capacity;
            world.Village.VesselVersion++;
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} füllt {held.Count} Gefäße auf Feld {f.Field}");
            return;
        }
        int storage = world.Village.NearestStorage(world.Terrain, f.Field);
        if (storage < 0) { f.DecisionCooldown = 0; return; }
        if (f.Field != storage) { Step(world, f, storage, false); return; }
        foreach (var x in held) (x.Carrier, x.Field) = (-1, storage);
        world.Village.VesselVersion++;
        Enjoy(world, f, FunKind.Potted, 0.05f);
        f.DecisionCooldown = 0;
    }

    /// <summary>Trinkt aus Gefäßen auf seinem Feld; false, wenn dort keins mit Wasser steht.</summary>
    private bool DrinkFromVessels(World world, Foermling f, float dt)
    {
        var v = world.Village;
        float want = Math.Min(f.Thirst, 6f * dt);
        bool any = false;
        foreach (var x in v.Vessels)
        {
            if (want <= 0f) break;
            if (x.Carrier >= 0 || x.Field != f.Field || x.State != VesselState.Fired || x.Water <= 0.001f) continue;
            float sips = Math.Min(x.Water, want / ThirstPerSip);
            x.Water -= sips;
            want -= sips * ThirstPerSip;
            f.Thirst = Math.Max(0f, f.Thirst - sips * ThirstPerSip);
            v.VesselSips += sips;
            if (x.Water <= 0.001f) { x.Water = 0f; v.VesselVersion++; }
            any = true;
        }
        if (!any) return false;
        if (f.Thirst <= 0.02f)
        {
            f.DecisionCooldown = 0;
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} hat aus Schalen im Lager getrunken");
        }
        return true;
    }

    /// <summary>Trinken: Lieber zu Schalen im Lager als zu einer Trinkstelle, die weiter weg ist oder trocken sein könnte.</summary>
    private bool PreferVessels(World world, Foermling f, in Perception p)
    {
        if (p.VesselWaterField < 0) return false;
        if (f.KnownWater < 0 || SawDry(world, f, f.KnownWater)) return true;
        var t = world.Terrain;
        return t.CoordOf(f.Field).DistanceTo(t.CoordOf(f.KnownWater)) > p.VesselWaterDistance;
    }
}
