using System.Numerics;

namespace Kringelheim.Sim.Bauen;

/// <summary>Eine Stelle, auf der ein Förmling stehen kann (m, relativ zur Mitte des Startfelds).</summary>
/// <param name="Deck">true auf Gebautem, false auf dem Boden.</param>
public readonly record struct WalkNode(Vector3 At, bool Deck);

/// <summary>
/// Begehbares an einem Bau: Stellen auf dem Boden und auf Gebautem im Raster von <see cref="WalkFinder.Cell"/> und wie man
/// von einer zur nächsten kommt. Über einer Stelle können mehrere liegen (Boden, Stockwerke).
/// </summary>
public sealed class WalkMap
{
    internal readonly List<WalkNode> NodeList = new();
    internal readonly List<List<int>> Links = new();
    public IReadOnlyList<WalkNode> Nodes => NodeList;
    public IReadOnlyList<int> Next(int node) => Links[node];

    /// <summary>Stelle, die diesem Punkt am nächsten liegt, höchstens <paramref name="within"/> entfernt, sonst -1.</summary>
    public int Nearest(Vector3 at, float within, bool deckOnly = false)
    {
        int best = -1;
        float bestD = within * within;
        for (int i = 0; i < NodeList.Count; i++)
        {
            if (deckOnly && !NodeList[i].Deck) continue;
            float d = Vector3.DistanceSquared(NodeList[i].At, at);
            if (d <= bestD) (best, bestD) = (i, d);
        }
        return best;
    }

    /// <summary>Kürzester Weg (mit beiden Enden), leer, wenn es keinen gibt.</summary>
    public List<Vector3> Path(int from, int to)
    {
        var path = new List<Vector3>();
        if (from < 0 || to < 0) return path;
        var cost = new Dictionary<int, float> { [from] = 0f };
        var back = new Dictionary<int, int>();
        var open = new PriorityQueue<int, float>();
        open.Enqueue(from, 0f);
        var done = new HashSet<int>();
        while (open.TryDequeue(out int n, out _))
        {
            if (!done.Add(n)) continue;
            if (n == to)
            {
                for (int k = to; ; k = back[k]) { path.Add(NodeList[k].At); if (k == from) break; }
                path.Reverse();
                return path;
            }
            foreach (int m in Links[n])
            {
                float c = cost[n] + Vector3.Distance(NodeList[n].At, NodeList[m].At);
                if (cost.TryGetValue(m, out float old) && old <= c) continue;
                (cost[m], back[m]) = (c, n);
                open.Enqueue(m, c + Vector3.Distance(NodeList[m].At, NodeList[to].At));
            }
        }
        return path;
    }
}

/// <summary>
/// Sucht in frei Gebautem, worauf Förmlinge laufen können: Stege, Brücken, Rampen, Stockwerke. Großzügig, denn sie sind aus
/// Knete: Lücken bis <see cref="Gap"/> überbrücken die Füße, Stufen bis <see cref="Step"/> steigen sie hinauf, und unter
/// Balken ducken sie sich. Reine Funktion der Teile und der Bodenhöhe.
/// </summary>
public static class WalkFinder
{
    public const float Cell = 0.1f;
    /// <summary>Größte Lücke (m) zwischen zwei Stöcken, über die ein Fuß noch trägt.</summary>
    public const float Gap = 0.2f;
    /// <summary>Höchste Stufe (m).</summary>
    public const float Step = 0.25f;
    /// <summary>Schmalster Weg (m).</summary>
    public const float MinWidth = 0.25f;
    /// <summary>So hoch (m) muss es über dem Weg mindestens frei sein: ganz geduckt.</summary>
    public const float Headroom = 0.45f;
    /// <summary>Steiler (Grad) trägt ein Stock niemanden.</summary>
    public const float MaxSlope = 40f;
    /// <summary>Oberflächen, die höchstens so weit (m) auseinander liegen, sind dieselbe Fläche.</summary>
    private const float Merge = 0.16f;

    /// <param name="ground">Bodenhöhe an einer Stelle (x, z), oder null, wo man nicht auf dem Boden gehen kann (tiefes Wasser).</param>
    /// <param name="margin">So weit (m) um den Bau herum gehört der Boden dazu.</param>
    public static WalkMap Find(IReadOnlyList<CraftPart> parts, Func<float, float, float?> ground, float margin = 0.6f)
    {
        var map = new WalkMap();
        var tops = new Dictionary<(int, int), List<float>>();
        foreach (var p in parts.OrderBy(p => p.Id)) Surface(p, tops);
        if (parts.Count == 0) return map;

        // jede Stelle trägt, was im Umkreis eines halben Fußes liegt
        int foot = (int)MathF.Round(Gap / 2f / Cell);
        var decks = new Dictionary<(int, int), List<float>>();
        foreach (var ((x, z), ys) in tops)
            for (int dx = -foot; dx <= foot; dx++)
            for (int dz = -foot; dz <= foot; dz++)
                foreach (float y in ys) AddHeight(decks, (x + dx, z + dz), y);
        // schmaler als MinWidth trägt nicht: nur Stellen, die zu einem ausgefüllten Quadrat dieser Breite gehören
        // (zwei Zellen mehr: der halbe Fuß auf jeder Seite; eine einzelne Stange zwischen zwei Zellen ist schon vier breit)
        int width = (int)MathF.Ceiling(MinWidth / Cell) + 2;
        float rise = MathF.Tan(MaxSlope * MathF.PI / 180f) * Cell * 1.1f; // so viel steigt eine Rampe je Zelle
        var wide = new HashSet<((int, int), float)>();
        foreach (var ((x, z), ys) in decks)
            foreach (float y in ys)
            {
                var square = new List<((int, int), float)>();
                for (int dx = 0; dx < width && square != null; dx++)
                    for (int dz = 0; dz < width; dz++)
                    {
                        if (HeightNear(decks, (x + dx, z + dz), y, MathF.Max(Step, 0.1f + rise * Math.Max(dx, dz))) is not { } h) { square = null; break; }
                        square!.Add(((x + dx, z + dz), h));
                    }
                if (square != null) wide.UnionWith(square);
            }

        var cells = new SortedDictionary<(int X, int Z), List<(float Y, bool Deck)>>();
        void Put((int, int) c, float y, bool deck)
        {
            if (!cells.TryGetValue(c, out var list)) cells[c] = list = new();
            list.Add((y, deck));
        }
        foreach (var (c, y) in wide) Put(c, y, true);
        int extra = (int)MathF.Ceiling(margin / Cell);
        int x0 = tops.Keys.Select(c => c.Item1).DefaultIfEmpty(0).Min() - extra, x1 = tops.Keys.Select(c => c.Item1).DefaultIfEmpty(0).Max() + extra;
        int z0 = tops.Keys.Select(c => c.Item2).DefaultIfEmpty(0).Min() - extra, z1 = tops.Keys.Select(c => c.Item2).DefaultIfEmpty(0).Max() + extra;
        for (int x = x0; x <= x1; x++)
        for (int z = z0; z <= z1; z++)
            if (ground(x * Cell, z * Cell) is { } g && !(cells.TryGetValue((x, z), out var here) && here.Any(h => MathF.Abs(h.Y - g) < Merge))) Put((x, z), g, false);

        // Kopffreiheit: was dicht darüber liegt, versperrt die Stelle
        var index = new Dictionary<(int, int), List<int>>();
        foreach (var (c, list) in cells)
        {
            list.Sort();
            foreach (var (y, deck) in list)
            {
                if (tops.TryGetValue(c, out var above) && above.Any(a => a > y + Merge && a < y + Headroom)) continue;
                if (!index.TryGetValue(c, out var ids)) index[c] = ids = new();
                ids.Add(map.NodeList.Count);
                map.NodeList.Add(new WalkNode(new Vector3(c.X * Cell, y, c.Z * Cell), deck));
                map.Links.Add(new());
            }
        }
        foreach (var ((x, z), ids) in index)
            foreach (var d in new[] { (1, 0), (0, 1), (1, 1), (1, -1) })
            {
                if (!index.TryGetValue((x + d.Item1, z + d.Item2), out var others)) continue;
                foreach (int a in ids)
                    foreach (int b in others)
                    {
                        if (MathF.Abs(map.NodeList[a].At.Y - map.NodeList[b].At.Y) > Step) continue;
                        map.Links[a].Add(b);
                        map.Links[b].Add(a);
                    }
            }
        return map;
    }

    /// <summary>Oberseite eines Teils als Höhen je Zelle.</summary>
    private static void Surface(CraftPart p, Dictionary<(int, int), List<float>> into)
    {
        if (p.Kind == CraftKind.Leaves) return; // Blätter tragen nicht
        if (p.Kind == CraftKind.Stone)
        {
            float lx = p.AxisX.Length(), lz = p.AxisZ.Length();
            var up = Vector3.Normalize(Vector3.Cross(p.AxisZ, p.AxisX));
            if (up.Y < 0f) up = -up;
            if (up.Y < MathF.Cos(MaxSlope * MathF.PI / 180f)) return;
            int nx = (int)MathF.Ceiling(2f * lx / (Cell / 2f)), nz = (int)MathF.Ceiling(2f * lz / (Cell / 2f));
            for (int a = 0; a <= nx; a++)
            for (int b = 0; b <= nz; b++) Add(p.Center + p.AxisX * (2f * a / nx - 1f) + p.AxisZ * (2f * b / nz - 1f) + up * p.HalfHeight);
            return;
        }
        foreach (var s in p.Segments)
        {
            var d = s.To - s.From;
            float flat = MathF.Sqrt(d.X * d.X + d.Z * d.Z);
            if (MathF.Atan2(MathF.Abs(d.Y), flat) > MaxSlope * MathF.PI / 180f) continue;
            int n = Math.Max(1, (int)MathF.Ceiling(d.Length() / (Cell / 2f)));
            for (int k = 0; k <= n; k++) Add(Vector3.Lerp(s.From, s.To, k / (float)n) + new Vector3(0, s.Radius, 0));
        }

        void Add(Vector3 v) => AddHeight(into, ((int)MathF.Round(v.X / Cell), (int)MathF.Round(v.Z / Cell)), v.Y);
    }

    /// <summary>Merkt eine Höhe; fast gleiche werden zur höheren zusammengelegt.</summary>
    private static void AddHeight(Dictionary<(int, int), List<float>> map, (int, int) cell, float y)
    {
        if (!map.TryGetValue(cell, out var ys)) map[cell] = ys = new();
        for (int i = 0; i < ys.Count; i++)
            if (MathF.Abs(ys[i] - y) < Merge) { ys[i] = MathF.Max(ys[i], y); return; }
        ys.Add(y);
    }

    private static float? HeightNear(Dictionary<(int, int), List<float>> map, (int, int) cell, float y, float within)
    {
        if (!map.TryGetValue(cell, out var ys)) return null;
        float best = float.MaxValue;
        foreach (float h in ys) if (MathF.Abs(h - y) < MathF.Abs(best - y)) best = h;
        return MathF.Abs(best - y) <= within ? best : null;
    }
}
