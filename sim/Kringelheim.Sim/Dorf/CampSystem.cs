using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Dorf;

/// <summary>
/// Steht das Lager unter Wasser, zieht das Dorf um (ADR 0030). Alles, was Förmlinge tun, hängt am Lager: Sie bringen
/// Essen dorthin, holen Holz fürs Feuer von dort und streifen nur in seiner Nähe umher. Bliebe es im Hochwasser, blieben sie auch.
/// Jemand muss das Wasser gesehen haben. Das neue Lager kommt neben eine Feuerstelle, die sie kennen, sonst auf höheres oder
/// trockenes Land in der Nähe. Ob es dort wirklich trocken ist, wissen sie nur von Feldern, die gerade einer sieht (ADR 0020);
/// lagen sie falsch, ziehen sie noch einmal um.
/// </summary>
public sealed class CampSystem : ISimSystem
{
    private readonly CreatureSystem _creatures;
    private readonly Dictionary<int, long> _wetSince = new();

    public CampSystem(CreatureSystem creatures) => _creatures = creatures;

    /// <summary>Ab dieser Wassertiefe (m) taugt ein Lager nicht mehr.</summary>
    public float WetDepth { get; set; } = 0.1f;
    /// <summary>So lange (Tage) muss es nass sein, bevor sie aufbrechen; eine Pfütze nach dem Regen reicht nicht.</summary>
    public float Patience { get; set; } = 1f / 8f;
    /// <summary>So weit (Felder) ziehen sie höchstens.</summary>
    public int MoveRange { get; set; } = 25;
    /// <summary>So nah (Felder) an der Feuerstelle gilt das Lager als dort.</summary>
    public int AtFire { get; set; } = 3;

    public void Tick(World world)
    {
        if (world.Tick % 25 != 0 || !world.Village.HasArrived) return;
        var v = world.Village;
        var depth = world.Ecology.WaterDepth;

        for (int k = v.LeftCamps.Count - 1; k >= 0; k--)
        {
            var left = v.LeftCamps[k];
            if (!world.Stacks.Any(left.Field) || v.Storage[left.Field]) { v.LeftCamps.RemoveAt(k); continue; }
            if (!IsSeen(world, left.Field)) continue;
            left.Deep = depth[left.Field] > _creatures.WadeDepth;
            left.SeenTick = world.Tick;
        }
        if (v.MakeshiftCamp >= 0 && (v.StorageFields.Count != 1 || !v.Storage[v.MakeshiftCamp])) v.MakeshiftCamp = -1; // der Architekt hat selbst entschieden

        foreach (int camp in v.StorageFields.ToArray())
        {
            if (depth[camp] <= WetDepth) { _wetSince.Remove(camp); continue; }
            if (!IsSeen(world, camp)) continue;
            if (!_wetSince.TryGetValue(camp, out long since)) { _wetSince[camp] = world.Tick; continue; }
            if (world.Tick - since < Patience * world.Calendar.TicksPerDay) continue;
            if (v.StorageFields.Any(s => s != camp && depth[s] <= WetDepth && IsSeen(world, s)))
                Leave(world, camp, "Ein Lager steht unter Wasser. Sie tragen alles ins andere.");
            else if (NearFire(world, camp) is >= 0 and int atFire)
                Move(world, camp, atFire, false, "Das Lager steht unter Wasser. Sie ziehen zu einer anderen Feuerstelle um.");
            else if (HigherGround(world, camp) is >= 0 and int dry)
                Move(world, camp, dry, true, "Das Lager steht unter Wasser. Sie ziehen auf trockenes Land um.");
        }

        // Notlager: Sobald sie eine Feuerstelle kennen, ziehen sie dorthin
        if (v.MakeshiftCamp >= 0 && NearFire(world, v.MakeshiftCamp) is >= 0 and int fire)
            Move(world, v.MakeshiftCamp, fire, false, "Das Lager zieht zur neuen Feuerstelle um.");
    }

    private void Move(World world, int from, int to, bool makeshift, string text)
    {
        var v = world.Village;
        if (!v.SetStorage(world.Terrain, to, true)) return;
        v.MakeshiftCamp = makeshift ? to : -1;
        Leave(world, from, text);
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"Lager zieht von Feld {from} nach {to}");
    }

    private void Leave(World world, int camp, string text)
    {
        var v = world.Village;
        v.SetStorage(world.Terrain, camp, false);
        _wetSince.Remove(camp);
        v.LeftCamps.Add(new LeftCamp { Field = camp, Deep = world.Ecology.WaterDepth[camp] > _creatures.WadeDepth, SeenTick = world.Tick });
        v.Record(world.Tick, text);
        foreach (var m in v.Members) m.DecisionCooldown = 0;
    }

    /// <summary>Platz neben der nächsten brauchbaren Feuerstelle, die einer kennt; -1, wenn es keine gibt oder das Lager schon dort ist.</summary>
    private int NearFire(World world, int camp)
    {
        var t = world.Terrain;
        var origin = t.CoordOf(camp);
        var fires = world.Village.Members.Where(m => m.Alive)
            .SelectMany(m => m.Spots.Where(k => k.Kind == SpotKind.Fireplace && k.Usable).Select(k => k.Field)
                .Concat(m.KnownFire >= 0 ? new[] { m.KnownFire } : Array.Empty<int>()))
            .Distinct().OrderBy(i => origin.DistanceTo(t.CoordOf(i))).ThenBy(i => i).ToList();
        bool wet = world.Ecology.WaterDepth[camp] > WetDepth;
        if (!wet && fires.Any(i => origin.DistanceTo(t.CoordOf(i)) <= AtFire)) return -1;
        foreach (int fire in fires)
        {
            if (origin.DistanceTo(t.CoordOf(fire)) > MoveRange || SeemsWet(world, fire)) continue;
            foreach (var h in t.CoordOf(fire).Spiral(2))
                if (t.InBounds(h) && Index(t, h) is var j && Fits(world, camp, j) && Math.Abs(t.Layers[j] - t.Layers[fire]) <= 1 && Reachable(world, camp, j)) return j;
        }
        return -1;
    }

    /// <summary>Nächstes höheres Feld im bekannten Gebiet, oder eins, das einer gerade trocken sieht; Höheres lieber, denn das Wasser steigt vielleicht noch.</summary>
    private int HigherGround(World world, int camp)
    {
        var t = world.Terrain;
        var origin = t.CoordOf(camp);
        var places = new List<(int Cost, int Field)>();
        foreach (var h in origin.Spiral(MoveRange))
        {
            if (!t.InBounds(h)) continue;
            int j = Index(t, h);
            bool higher = t.Layers[j] > t.Layers[camp];
            if (!Fits(world, camp, j) || !higher && !IsSeen(world, j)) continue;
            places.Add((origin.DistanceTo(h) + (higher ? 0 : 8), j));
        }
        foreach (var (_, j) in places.OrderBy(p => p.Cost).ThenBy(p => p.Field).Take(12))
            if (Reachable(world, camp, j)) return j;
        return -1;
    }

    private bool Fits(World world, int camp, int j) =>
        j != camp && world.Terrain.Layers[j] > TerrainGrid.WaterLayer && world.Building.IsFree(world, j) && !SeemsWet(world, j);

    /// <summary>Sieht gerade einer, dass dort Wasser steht? Von anderen Feldern nehmen sie an, dass sie trocken sind.</summary>
    private static bool SeemsWet(World world, int j) => world.Ecology.WaterDepth[j] > 0.02f && IsSeen(world, j);

    private static bool IsSeen(World world, int j)
    {
        var t = world.Terrain;
        var at = t.CoordOf(j);
        foreach (var m in world.Village.Members)
            if (m.Alive && t.CoordOf(m.Field).DistanceTo(at) <= Math.Max(1, (int)MathF.Round(m.Senses.SightRange(m.Species)))) return true;
        return false;
    }

    /// <summary>Kommt der, der dem Lager am nächsten ist, zu Fuß dorthin?</summary>
    private bool Reachable(World world, int camp, int to)
    {
        var t = world.Terrain;
        var scout = world.Village.Members.Where(m => m.Alive).MinBy(m => t.CoordOf(m.Field).DistanceTo(t.CoordOf(camp)));
        if (scout == null) return false;
        if (scout.Field == to) return true;
        var path = new List<int>();
        _creatures.FindPath(world, scout, scout.Field, to, path);
        return path.Count > 0 && path[^1] == to;
    }

    private static int Index(TerrainGrid t, HexCoord h)
    {
        var (col, row) = h.ToOffset();
        return row * t.Width + col;
    }
}
