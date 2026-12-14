namespace Kringelheim.Sim.Bauen;

/// <summary>Richtungen im Bauraster, in die von einem Gitterpunkt aus eine Wand (oder Tür) läuft.</summary>
[Flags]
public enum WallArms { None = 0, East = 1, South = 2, West = 4, North = 8 }

/// <summary>Art eines Wandstoßes: freies Ende, gerade durchlaufend, Ecke (L), T-Stoß, Kreuz.</summary>
public enum WallJointKind { None, End, Straight, Corner, Tee, Cross }

/// <summary>
/// Wandstöße: An jedem Gitterpunkt des Bauraster treffen sich bis zu vier Kanten. Daraus folgt der Stoßtyp und wie weit
/// jede Wand über den Gitterpunkt hinausreicht oder davor endet, damit sie ohne Lücke und ohne Überlappung schließt.
/// </summary>
public static class WallJoints
{
    /// <summary>Wände, die am Gitterpunkt (x, z) ansetzen. <paramref name="hasWall"/>: steht auf der Kante eine Wand oder Tür?</summary>
    public static WallArms ArmsAt(Func<GridEdge, bool> hasWall, int x, int z) =>
        (hasWall(new GridEdge(x, z, true)) ? WallArms.East : 0)
        | (hasWall(new GridEdge(x, z, false)) ? WallArms.South : 0)
        | (hasWall(new GridEdge(x - 1, z, true)) ? WallArms.West : 0)
        | (hasWall(new GridEdge(x, z - 1, false)) ? WallArms.North : 0);

    public static WallJointKind KindOf(WallArms arms) => System.Numerics.BitOperations.PopCount((uint)arms) switch
    {
        0 => WallJointKind.None,
        1 => WallJointKind.End,
        2 => arms is AlongX or AlongZ ? WallJointKind.Straight : WallJointKind.Corner,
        3 => WallJointKind.Tee,
        _ => WallJointKind.Cross,
    };

    /// <summary>
    /// Überstand einer Wand am Gitterpunkt, in halben Wandstärken: +1 reicht bis zur Außenseite der Querwand, -1 endet an
    /// deren Seite, 0 endet genau auf dem Gitterpunkt (freies Ende oder die Wand läuft weiter). An Ecken und Kreuzen geht
    /// die Wand entlang X durch, am T-Stoß die durchlaufende; die andere stößt stumpf dagegen.
    /// </summary>
    public static int Extension(WallArms arms, bool alongX) => KindOf(arms) switch
    {
        WallJointKind.Corner => alongX ? 1 : -1,
        WallJointKind.Cross => alongX ? 0 : -1,
        WallJointKind.Tee => ((arms & AlongX) == AlongX) == alongX ? 0 : -1,
        _ => 0,
    };

    /// <summary>Alle Gitterpunkte, an denen mindestens eine der Kanten endet.</summary>
    public static IReadOnlyDictionary<(int X, int Z), WallArms> All(IEnumerable<GridEdge> edges)
    {
        var set = edges as IReadOnlySet<GridEdge> ?? new HashSet<GridEdge>(edges);
        var joints = new Dictionary<(int X, int Z), WallArms>();
        foreach (var e in set)
        {
            var (a, b) = EndsOf(e);
            joints.TryAdd(a, ArmsAt(set.Contains, a.X, a.Z));
            joints.TryAdd(b, ArmsAt(set.Contains, b.X, b.Z));
        }
        return joints;
    }

    /// <summary>Die beiden Gitterpunkte einer Kante, in Richtung wachsender Koordinaten.</summary>
    public static ((int X, int Z) Start, (int X, int Z) End) EndsOf(GridEdge e) =>
        ((e.X, e.Z), e.AlongX ? (e.X + 1, e.Z) : (e.X, e.Z + 1));

    private const WallArms AlongX = WallArms.East | WallArms.West;
    private const WallArms AlongZ = WallArms.North | WallArms.South;
}
