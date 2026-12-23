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
            f.NoticedSpot = s.Kind;
            f.NoticedUntil = world.Tick + world.Calendar.TicksPerDay / 48; // eine halbe Stunde
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"{Who(f)} entdeckt: {s.Name} auf Feld {s.Field}");
        }
        k.Field = s.Field;
        k.Cover = s.Shape.Cover;
        k.Usable = s.Shape.Problem == null;
        k.Sticks = FireSystem.SticksIn(s);
        k.Fuel = fires?.FireOfSpot(s.Id)?.Fuel ?? 0f;
        k.Free = s.Capacity - s.HangingAmount;
        k.Taken = s.Kind == SpotKind.Bed && Sleeper(world, s, f) != null;
    }

    /// <summary>Wer (außer <paramref name="not"/>) in diesem Bett liegt.</summary>
    private static Foermling? Sleeper(World world, Spot s, Foermling not) =>
        world.Village.Members.Find(m => m != not && m.Alive && m.Action == ActionKind.Sleep && m.UseSpot == s.Id && m.AtSpot);

    private void PerceiveSpots(World world, Foermling f, ref Perception p)
    {
        p.BedSpot = p.KindleSpot = p.DrySpot = -1;
        if (world.Building.Crafts.Count == 0 && f.Spots.Count == 0) return;
        var t = world.Terrain;
        var here = t.CoordOf(f.Field);
        int sight = Math.Max(1, (int)MathF.Round(f.Senses.SightRange(f.Species)));
        foreach (var s in world.Building.Spots)
            if (here.DistanceTo(t.CoordOf(s.Field)) <= sight) See(world, f, s, Fires);
        // steht er daneben und da ist nichts mehr: vergessen
        f.Spots.RemoveAll(k => here.DistanceTo(t.CoordOf(k.Field)) <= 1 && world.Building.SpotById(k.SpotId) == null);

        float rain = Spot.RainAt(world);
        float wood = world.Stacks.Total(world.Village.StorageFields, g => g.Id == FireSystem.FuelGood);
        float fish = world.Stacks.Total(world.Village.StorageFields, g => g.Id == CraftSystem.RawFish);
        bool hasWood = wood >= 1f || f.Carried?.Id == FireSystem.FuelGood && f.CarriedAmount >= 1f;
        bool hasFish = fish >= 1f || f.Carried?.Id == CraftSystem.RawFish && f.CarriedAmount >= 1f;
        int bed = int.MaxValue, fire = int.MaxValue, rack = int.MaxValue;
        // Brennt schon irgendwo eins, das er kennt, braucht es kein zweites; nur nachlegen
        bool burning = p.FireField >= 0 || f.KnownFire >= 0;
        foreach (var k in f.Spots)
        {
            if (!k.Usable) continue;
            int d = here.DistanceTo(t.CoordOf(k.Field));
            bool dry = rain <= RainStops || k.Cover >= 0.5f;
            switch (k.Kind)
            {
                // im Regen lohnt sich ein Bett ohne Dach nicht
                case SpotKind.Bed when d < bed && d <= BedRange && !k.Taken && rain * (1f - k.Cover) < 0.4f:
                    (bed, p.BedSpot) = (d, k.SpotId);
                    break;
                case SpotKind.Fireplace when d < fire && dry && Fires != null && k.Fuel < RefuelBelow && (hasWood || k.Sticks > 0)
                        && (k.Fuel > 0.01f || !burning) && !Busy(world, f, ActionKind.Kindle, k.SpotId):
                    (fire, p.KindleSpot, p.KindleFeeds) = (d, k.SpotId, k.Fuel > 0.01f);
                    break;
                case SpotKind.DryingRack when d < rack && dry && k.Free >= 1f && hasFish && !Busy(world, f, ActionKind.Dry, k.SpotId):
                    (rack, p.DrySpot) = (d, k.SpotId);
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
            _ => -1,
        };
        if (spot != f.UseSpot || spot < 0) f.AtSpot = false;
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
        f.Spots.Remove(known);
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
        if (Sleeper(world, bed, f) == null) return false;
        // besetzt: er legt sich daneben auf den Boden und merkt sich das
        if (f.Spots.Find(k => k.SpotId == bed.Id) is { } known) known.Taken = true;
        f.UseSpot = -1;
        f.AtSpot = false;
        return false;
    }

    /// <summary>Wie gut er hier schläft, verglichen mit dem nackten Boden.</summary>
    private static float RestFactor(World world, Foermling f) =>
        f.UseSpot >= 0 && f.AtSpot && world.Building.SpotById(f.UseSpot) is { } bed ? MathF.Max(0.7f, bed.Rest(world)) : 1f;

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
        if (Fires.FireOfSpot(spot.Id) is { Lit: true }) f.KnownFire = spot.Field;
        f.DecisionCooldown = 0;
    }

    // ---------- Fisch trocknen ----------

    private void HangFish(World world, Foermling f)
    {
        if (f.UseSpot < 0 || f.Spots.Find(k => k.SpotId == f.UseSpot) is not { } known) { f.DecisionCooldown = 0; return; }
        bool fish = f.Carried?.Id == CraftSystem.RawFish && f.CarriedAmount >= 0.5f;
        if (f.Carried != null && !fish) { Deliver(world, f); return; }
        if (!fish && !Fetch(world, f, CraftSystem.RawFish, MathF.Floor(known.Free))) return;
        if (ReachSpot(world, f) is not { } rack) return;
        Use(f, CraftSystem.Hang(rack, f.CarriedAmount));
        See(world, f, rack, Fires);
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
