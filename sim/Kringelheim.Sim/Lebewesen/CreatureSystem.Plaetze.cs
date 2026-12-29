using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Förmlinge benutzen, was der Spieler frei gebaut hat (ADR 0026): im Bett schlafen, an der Feuerstelle Feuer machen und
/// nachlegen, Fisch ans Trockengestell hängen. Sie müssen den Platz gesehen haben (ADR 0020) und gehen nach dem, was sie
/// sich gemerkt haben; ob es noch stimmt, merken sie erst dort.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>Das Feuer-System, bei dem Förmlinge anzünden und nachlegen; ohne es macht niemand Feuer.</summary>
    public FireSystem? Fires { get; set; }

    /// <summary>So weit (Felder) geht ein Förmling für ein Bett.</summary>
    public int BedRange { get; set; } = 15;
    /// <summary>Unter so viel Brennstoff legt jemand nach.</summary>
    public float RefuelBelow { get; set; } = 3f;
    /// <summary>So viele Äste holt er dafür aus dem Lager.</summary>
    public float KindleWood { get; set; } = 12f;
    /// <summary>Ab diesem Regen (0..1) macht niemand mehr Feuer oder hängt Fisch auf, wenn der Platz offen ist.</summary>
    public float RainStops { get; set; } = 0.05f;

    /// <summary>Der Baumeister kennt, was er gebaut hat, sofort.</summary>
    public static void Remember(World world, Foermling f, CraftSite site)
    {
        foreach (var s in site.Spots) See(world, f, s, null);
    }

    private static void See(World world, Foermling f, Spot s, FireSystem? fires)
    {
        var k = f.Spots.Find(x => x.SpotId == s.Id);
        if (k == null)
        {
            f.Spots.Add(k = new KnownSpot { SpotId = s.Id, Kind = s.Kind });
            Enjoy(world, f, FunKind.Found, 0.1f);
            f.NoticedSpot = s.Kind;
            f.NoticedUntil = world.Tick + world.Calendar.TicksPerDay / 48; // eine halbe Stunde
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} entdeckt: {s.Name} auf Feld {s.Field}");
        }
        k.Field = s.Field;
        k.Cover = s.Shape.Cover;
        k.Usable = s.Shape.Problem == null;
        k.Sticks = FireSystem.SticksIn(s);
        k.Fuel = fires?.FireOf(s.Id)?.Fuel ?? 0f;
        k.Free = s.Kind == SpotKind.Pen ? s.Room : s.Kind == SpotKind.Jetty ? FishAround(world, s.Field) : s.Capacity - s.HangingAmount;
        k.SeenTick = world.Tick;
        if (s.Kind == SpotKind.Pen) (k.Animals, k.Trough) = (s.Herd.Count, s.Trough);
        k.Taken = s.Kind == SpotKind.Bed && Full(world, s, f);
        // ob es jemandem gehört, sieht man am Schmuck oder daran, dass der Besitzer darin liegt
        // im Doppelbett ist neben dem Besitzer noch Platz
        if (s.OwnerIn(world) is not { } owner || owner == f || s.Places > 1) k.Foreign = false;
        else if (s.Decor.Count > 0 || Sleeper(world, s, f) == owner) k.Foreign = true;
        k.Decor = s.Decor.Count;
    }

    /// <summary>Ist für <paramref name="f"/> kein Platz mehr in diesem Bett?</summary>
    private static bool Full(World world, Spot s, Foermling f) =>
        world.Village.Members.Count(m => m != f && m.Alive && m.Action == ActionKind.Sleep && m.UseSpot == s.Id && m.AtSpot) >= s.Places;

    /// <summary>Wer (außer <paramref name="not"/>) in diesem Bett liegt.</summary>
    private static Foermling? Sleeper(World world, Spot s, Foermling not) =>
        world.Village.Members.Find(m => m != not && m.Alive && m.Action == ActionKind.Sleep && m.UseSpot == s.Id && m.AtSpot);

    private void PerceiveSpots(World world, Foermling f, ref Perception p)
    {
        p.BedSpot = p.KindleSpot = p.DrySpot = p.AngleSpot = p.AdornSpot = -1;
        if (world.Building.Crafts.Count == 0 && f.Spots.Count == 0) return;
        var t = world.Terrain;
        var here = t.CoordOf(f.Field);
        int sight = Math.Max(1, (int)MathF.Round(f.Senses.SightRange(f.Species)));
        foreach (var s in world.Building.Spots)
            if (here.DistanceTo(t.CoordOf(s.Field)) <= sight) See(world, f, s, Fires);
        // steht er daneben und da ist nichts mehr: vergessen
        for (int i = f.Spots.Count - 1; i >= 0; i--)
            if (here.DistanceTo(t.CoordOf(f.Spots[i].Field)) <= 1 && world.Building.SpotById(f.Spots[i].SpotId) == null) Forget(world, f, f.Spots[i].SpotId);

        float rain = Spot.RainAt(world);
        float wood = world.Stacks.Total(world.Village.StorageFields, g => g.Id == FireSystem.FuelGood);
        float fish = world.Stacks.Total(world.Village.StorageFields, g => g.Id == CraftSystem.RawFish);
        bool hasWood = wood >= 1f || f.Carried?.Id == FireSystem.FuelGood && f.CarriedAmount >= 1f;
        bool hasFish = fish >= 1f || f.Carried?.Id == CraftSystem.RawFish && f.CarriedAmount >= 1f;
        int bed = int.MaxValue, fire = int.MaxValue, rack = int.MaxValue, jetty = int.MaxValue;
        // Brennt schon irgendwo eins, das er kennt, braucht es kein zweites; nur nachlegen
        bool burning = p.FireField >= 0 || f.KnownFire >= 0;
        foreach (var k in f.Spots)
        {
            if (!k.Usable) continue;
            int d = here.DistanceTo(t.CoordOf(k.Field));
            // wo es ihm gefallen hat, dorthin geht er auch etwas weiter
            int liked = d - (int)MathF.Round(LikedDetour * k.Fun);
            bool dry = rain <= RainStops || k.Cover >= 0.5f;
            switch (k.Kind)
            {
                // sein eigenes Bett geht vor, auch wenn ein anderes näher ist (ADR 0028)
                case SpotKind.Bed when k.SpotId == f.OwnBed && d <= OwnBedRange:
                    if (dry && k.Decor < Math.Min(f.GoodNights, TasteOf(f).Count)) p.AdornSpot = k.SpotId;
                    if (!k.Taken && rain * (1f - k.Cover) < 0.4f) (bed, p.BedSpot) = (int.MinValue, k.SpotId);
                    break;
                // im Regen lohnt sich ein Bett ohne Dach nicht
                case SpotKind.Bed when liked < bed && d <= BedRange && !k.Taken && !k.Foreign && rain * (1f - k.Cover) < 0.4f:
                    (bed, p.BedSpot) = (liked, k.SpotId);
                    break;
                case SpotKind.Fireplace when liked < fire && dry && Fires != null && k.Fuel < RefuelBelow && (hasWood || k.Sticks > 0)
                        && (k.Fuel > 0.01f || !burning) && !Busy(world, f, ActionKind.Kindle, k.SpotId):
                    (fire, p.KindleSpot, p.KindleFeeds, p.KindleFun) = (liked, k.SpotId, k.Fuel > 0.01f, k.Fun);
                    break;
                case SpotKind.DryingRack when liked < rack && dry && k.Free >= 1f && hasFish && !Busy(world, f, ActionKind.Dry, k.SpotId):
                    (rack, p.DrySpot, p.DryFun) = (liked, k.SpotId, k.Fun);
                    break;
                // leer gefischt: nach zwei Tagen versucht er es wieder
                case SpotKind.Jetty when liked < jetty && d <= GatherRange && (f.Carried == null || f.Carried.Id == CraftSystem.RawFish)
                        && (k.Free > 0.05f || world.Tick - k.SeenTick > 2 * world.Calendar.TicksPerDay) && !Busy(world, f, ActionKind.Gather, k.SpotId):
                    (jetty, p.AngleSpot, p.AngleField, p.AngleFun) = (liked, k.SpotId, k.Field, k.Fun);
                    break;
            }
        }
    }

    /// <summary>Kümmert sich schon ein anderer darum? Sie sprechen sich ab, wie beim Bauen.</summary>
    private static bool Busy(World world, Foermling f, ActionKind action, int spot) =>
        world.Village.Members.Exists(m => m != f && m.Alive && m.Action == action && m.UseSpot == spot);

    /// <summary>Beim Entscheiden: welchen Platz er für diese Handlung benutzt.</summary>
    private void ChooseSpot(World world, Foermling f, ActionKind best, in Perception p)
    {
        int spot = best switch
        {
            // wer schon liegt, bleibt liegen, solange es dort nicht zu nass wird; sonst wird das beste Bett gesucht
            ActionKind.Sleep when f.UseSpot >= 0 && f.AtSpot && world.Building.SpotById(f.UseSpot) is { Kind: SpotKind.Bed } bed && bed.Wet(world) < 0.4f => f.UseSpot,
            ActionKind.Sleep => p.BedSpot,
            ActionKind.Kindle => p.KindleSpot,
            ActionKind.Dry => p.DrySpot,
            ActionKind.Gather => p.AngleSpot,
            ActionKind.Adorn => p.AdornSpot,
            ActionKind.Potter => p.PotterySpot,
            ActionKind.Catch => p.CatchPen,
            ActionKind.Tend => p.TendSpot,
            _ => -1,
        };
        if (spot != f.UseSpot || spot < 0) { LeaveBed(world, f); f.AtSpot = false; }
        f.UseSpot = spot;
    }

    /// <summary>Der gewählte Platz, wenn der Förmling dort ist; sonst geht er hin. Ist er weg, vergisst er ihn.</summary>
    private Spot? ReachSpot(World world, Foermling f)
    {
        if (f.Spots.Find(k => k.SpotId == f.UseSpot) is not { } known) { f.UseSpot = -1; f.DecisionCooldown = 0; return null; }
        if (f.Field != known.Field)
        {
            f.AtSpot = false;
            int before = f.DecisionCooldown;
            Step(world, f, known.Field, false);
            // kein Weg dorthin: für jetzt nicht mehr versuchen
            if (f.PathGoal < 0 && f.DecisionCooldown == 0 && before != 0) known.Usable = false;
            return null;
        }
        var s = world.Building.SpotById(f.UseSpot);
        if (s != null) { f.AtSpot = true; return s; }
        Forget(world, f, known.SpotId);
        f.UseSpot = -1;
        f.AtSpot = false;
        f.DecisionCooldown = 0;
        return null;
    }

    // ---------- Bett ----------

    /// <returns>true, solange er noch zum Bett unterwegs ist.</returns>
    private bool GoToBed(World world, Foermling f)
    {
        if (f.UseSpot < 0 || f.AtSpot) return false;
        if (ReachSpot(world, f) is not { } bed) return f.UseSpot >= 0;
        if (!Full(world, bed, f))
        {
            // im Doppelbett nimmt er die freie Seite
            f.BedSide = Sleeper(world, bed, f) is { } other ? 1 - other.BedSide : 0;
            return false;
        }
        // besetzt: er legt sich daneben auf den Boden und merkt sich das
        if (f.Spots.Find(k => k.SpotId == bed.Id) is { } known) known.Taken = true;
        f.UseSpot = -1;
        f.AtSpot = false;
        return false;
    }

    /// <summary>Wie gut er hier schläft, verglichen mit dem nackten Boden.</summary>
    private static float RestFactor(World world, Foermling f) =>
        f.UseSpot >= 0 && f.AtSpot && world.Building.SpotById(f.UseSpot) is { } bed
            ? MathF.Max(0.7f, bed.Rest(world) + (bed.Owner == f.Id ? OwnBedRest * (1 + bed.Decor.Count) : 0f)) : 1f;

    // ---------- Spaß ----------

    /// <summary>So viel Freude je Tag bringt Schlafen im besten Bett; in einem nassen, zugigen schwindet sie ebenso.</summary>
    public float BedJoyPerDay { get; set; } = 2f;
    /// <summary>Mit voller Freude sammelt und arbeitet er um diesen Anteil schneller …</summary>
    public float JoyWorkSpeed { get; set; } = 0.25f;
    /// <summary>… und ermüdet um diesen Anteil langsamer.</summary>
    public float JoyTireless { get; set; } = 0.25f;
    /// <summary>So viele Felder weiter geht er zu einem Platz, der ihm voll gefallen hat.</summary>
    public float LikedDetour { get; set; } = 4f;

    private float JoySpeed(Foermling f) => 1f + JoyWorkSpeed * f.Joy;

    /// <summary>
    /// Etwas macht ihm Spaß: Die Freude steigt, umso weniger, je größer sie schon ist, und man sieht es ihm eine Stunde lang
    /// an. War es an einem Platz, merkt er sich, wie es dort war (<paramref name="how"/>, -1..1).
    /// </summary>
    private static void Enjoy(World world, Foermling f, FunKind kind, float joy, int spot = -1, float how = 0f)
    {
        f.Joy = Math.Clamp(f.Joy + (joy > 0f ? joy * (1f - f.Joy) : joy), 0f, 1f);
        f.LastFun = kind;
        f.FunUntil = world.Tick + world.Calendar.TicksPerDay / 24;
        if (f.Spots.Find(k => k.SpotId == spot) is { } known) known.Fun += (how - known.Fun) * 0.5f;
    }

    /// <summary>Wie sich das Bett gerade anfühlt, -1..1 (0 = wie der nackte Boden).</summary>
    private static float Comfort(World world, Spot bed) => Math.Clamp((bed.Rest(world) - 1f) / 0.45f, -1f, 1f);

    private void EnjoyBed(World world, Foermling f, float dt)
    {
        if (!f.AtSpot || world.Building.SpotById(f.UseSpot) is not { Kind: SpotKind.Bed } bed) return;
        float c = Comfort(world, bed);
        f.Joy = Math.Clamp(f.Joy + BedJoyPerDay * c * dt * (c > 0f ? 1f - f.Joy : 1f), 0f, 1f);
    }

    /// <summary>Verlässt er ein Bett, weiß er, wie es war. Gut war es erst, wenn er ausgeruht ist; aus einem schlechten steht er auch müde auf.</summary>
    private static void LeaveBed(World world, Foermling f)
    {
        if (!f.AtSpot || world.Building.SpotById(f.UseSpot) is not { Kind: SpotKind.Bed } bed) return;
        float c = Comfort(world, bed);
        if (c >= 0f)
        {
            // ein Nickerchen danach ist keine neue gute Nacht
            if (f.Tiredness > 0.3f || world.Tick - f.GoodSleepTick < world.Calendar.TicksPerDay / 2) return;
            f.GoodSleepTick = world.Tick;
        }
        // die Freude selbst hat sich schon im Schlaf geändert (EnjoyBed)
        Enjoy(world, f, c >= 0f ? FunKind.Bed : FunKind.BadBed, 0f, bed.Id, c);
        JudgeBed(world, f, bed, c);
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} hat im Bett {bed.Id} {(c >= 0.5f ? "herrlich" : c >= 0f ? "ganz gut" : "schlecht")} geschlafen, Freude {EventLog.Num(f.Joy)}");
    }

    /// <summary>Gegartes und Getrocknetes schmeckt.</summary>
    private static void Taste(World world, Foermling f, Good good, float amount)
    {
        // für die gemeinsame Mahlzeit (SocialSystem): wann und was
        f.MealTick = world.Tick;
        f.MealFood = good.Id.StartsWith("fisch", StringComparison.Ordinal) ? "fisch" : good.Id == "beeren" ? "beeren" : null;
        if (good.Cooked || good.Id == CraftSystem.DriedFish) Enjoy(world, f, FunKind.Taste, 0.05f * amount);
    }

    // ---------- Feuer machen ----------

    private void Kindle(World world, Foermling f)
    {
        if (f.UseSpot < 0 || Fires == null || f.Spots.Find(k => k.SpotId == f.UseSpot) is not { } known) { f.DecisionCooldown = 0; return; }
        bool wood = f.Carried?.Id == FireSystem.FuelGood && f.CarriedAmount >= 1f;
        if (f.Carried != null && !wood) { Deliver(world, f); return; }
        // liegen Stöcke im Ring, braucht er kein Holz zu holen
        if (!wood && known.Sticks == 0 && !Fetch(world, f, FireSystem.FuelGood, KindleWood)) return;
        if (ReachSpot(world, f) is not { } spot) return;
        float used = Fires.Kindle(world, spot, wood ? f.CarriedAmount : 0f);
        if (wood) Use(f, used);
        See(world, f, spot, Fires);
        if (Fires.FireOf(spot.Id) is { Lit: true })
        {
            f.KnownFire = spot.Field;
            Enjoy(world, f, FunKind.Fire, 0.15f, spot.Id, 1f);
        }
        f.DecisionCooldown = 0;
    }

    // ---------- Angeln vom Steg ----------

    /// <summary>Vom Steg aus kommt die Angel ins tiefe Wasser: so viel schneller als vom Ufer fängt er dort.</summary>
    public float JettyFishing { get; set; } = 2f;

    /// <summary>Fisch über der Fanggrenze, den die Angel von diesem Feld aus erreicht (Dichte, eigenes Feld und Nachbarn).</summary>
    private static float FishAround(World world, int field)
    {
        var nb = world.Terrain.NeighborIndices;
        float sum = 0f;
        for (int k = -1; k < 6; k++)
        {
            int j = k < 0 ? field : nb[field * 6 + k];
            if (j < 0) continue;
            foreach (var pop in world.Ecology.Fish) sum += MathF.Max(0f, pop.Density[j] - pop.Species.CatchFloor);
        }
        return sum;
    }

    /// <returns>true, solange er hier angelt oder zum Steg unterwegs ist; false: wie sonst sammeln.</returns>
    private bool AngleFromJetty(World world, Foermling f, float dt)
    {
        if (f.UseSpot < 0) return false;
        var fish = GoodsCatalog.Get(CraftSystem.RawFish);
        if (f.CarriedAmount >= fish.Carry - 0.01f) { Deliver(world, f); return true; }
        if (ReachSpot(world, f) is not { } jetty) return f.UseSpot >= 0;
        if (HarvestAt(world, f.Field, fishOnly: true) is not { } found)
        {
            See(world, f, jetty, Fires); // hier beißt nichts mehr
            f.DecisionCooldown = 0;
            return true;
        }
        float above = found.Density[found.Field] - found.Floor;
        float take = Math.Min(Math.Min(above, FishRate * JettyFishing * dt), (fish.Carry - f.CarriedAmount) / found.Rule.PerDensity);
        found.Density[found.Field] -= take;
        f.Carried = fish;
        f.CarriedAmount += take * found.Rule.PerDensity;
        if (f.CarriedAmount < fish.Carry - 0.01f) return true;
        Enjoy(world, f, FunKind.Angled, 0.2f, jetty.Id, 1f);
        See(world, f, jetty, Fires);
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} hat am Angelsteg {jetty.Id} {EventLog.Num(f.CarriedAmount)} Fische geangelt");
        return true;
    }

    // ---------- Fisch trocknen ----------

    private void HangFish(World world, Foermling f)
    {
        if (f.UseSpot < 0 || f.Spots.Find(k => k.SpotId == f.UseSpot) is not { } known) { f.DecisionCooldown = 0; return; }
        bool fish = f.Carried?.Id == CraftSystem.RawFish && f.CarriedAmount >= 0.5f;
        if (f.Carried != null && !fish) { Deliver(world, f); return; }
        if (!fish && !Fetch(world, f, CraftSystem.RawFish, MathF.Floor(known.Free))) return;
        if (ReachSpot(world, f) is not { } rack) return;
        float hung = CraftSystem.Hang(rack, f.CarriedAmount);
        Use(f, hung);
        See(world, f, rack, Fires);
        if (hung > 0f) Enjoy(world, f, FunKind.Rack, 0.15f, rack.Id, 1f);
        f.DecisionCooldown = 0;
    }

    private static void Use(Foermling f, float amount)
    {
        f.CarriedAmount -= amount;
        if (f.CarriedAmount <= 0.01f) { f.Carried = null; f.CarriedAmount = 0f; }
    }

    /// <summary>Holt ein Gut aus dem nächsten Lagerfeld, auf dem es liegt.</summary>
    /// <returns>true, wenn er es hat; sonst ist er unterwegs, oder es gibt keins mehr und er überlegt neu.</returns>
    private bool Fetch(World world, Foermling f, string goodId, float want)
    {
        var good = GoodsCatalog.Get(goodId);
        var t = world.Terrain;
        var here = t.CoordOf(f.Field);
        int from = -1, best = int.MaxValue;
        foreach (int s in world.Village.StorageFields)
        {
            if (world.Stacks.Total(new[] { s }, g => g == good) < 0.5f) continue;
            int d = here.DistanceTo(t.CoordOf(s));
            if (d < best) (best, from) = (d, s);
        }
        if (from < 0) { f.DecisionCooldown = 0; return false; }
        if (f.Field != from) { Step(world, f, from, false); return false; }
        f.CarriedAmount = world.Stacks.Take(from, good, MathF.Min(good.Carry, MathF.Max(1f, want)));
        f.Carried = good;
        return true;
    }
}
