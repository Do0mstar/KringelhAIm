using System.Numerics;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Gehege (ADR 0026): eine Fläche, aus der ein Tier nicht herauskommt. Der Zaun darf aus allem sein und schief stehen. Auf
/// einem Raster wird alles gesperrt, was in Zaunhöhe steht oder liegt, samt den Lücken, durch die kein Tier passt; was
/// danach vom Rand aus nicht erreichbar ist, ist drinnen.
/// </summary>
public static partial class SpotFinder
{
    /// <summary>Nur was in dieser Höhe (m) im Weg ist, hält Tiere auf: darunter steigen sie drüber, höher ist es ein Dach.</summary>
    public const float FenceLow = 0.3f, FenceHigh = 0.7f;
    /// <summary>Durch eine Lücke bis zu dieser Breite (m) passt kein Tier; Förmlinge quetschen sich durch.</summary>
    public const float FenceGap = 0.45f;
    /// <summary>Bis zu dieser Lücke gilt ein Zaun als fast geschlossen.</summary>
    public const float FenceGapHint = 1.2f;
    /// <summary>Kleinste Fläche (m²), auf der ein Tier leben kann.</summary>
    public const float MinPenArea = 2.5f;
    private const float Cell = 0.1f;
    /// <summary>Größer (Zellen je Seite) wird nicht gesucht: 60 m.</summary>
    private const int MaxCells = 600;

    private static void Pens(List<CraftPart> parts, List<SpotShape> spots, List<SpotHint>? hints)
    {
        var fence = new List<(Vector2 At, float Radius, int Part)>();
        foreach (var p in parts) FencePoints(p, fence);
        if (fence.Count == 0) return;
        const float margin = FenceGapHint;
        var min = new Vector2(fence.Min(f => f.At.X - f.Radius), fence.Min(f => f.At.Y - f.Radius)) - new Vector2(margin);
        var max = new Vector2(fence.Max(f => f.At.X + f.Radius), fence.Max(f => f.At.Y + f.Radius)) + new Vector2(margin);
        int w = (int)MathF.Ceiling((max.X - min.X) / Cell) + 1, h = (int)MathF.Ceiling((max.Y - min.Y) / Cell) + 1;
        // was im Kleinen nicht einmal eine Fläche umschließen kann, braucht kein Raster
        if ((w * Cell - 2 * margin) * (h * Cell - 2 * margin) < MinPenArea || w > MaxCells || h > MaxCells) return;
        var grid = new Grid(min, w, h);

        var closed = Enclosed(grid, fence, FenceGap);
        foreach (var area in closed)
            if (ToPen(parts, fence, grid, area) is { } pen) spots.Add(pen);
        if (hints == null) return;
        foreach (var area in Enclosed(grid, fence, FenceGapHint))
        {
            var mid = grid.At(area.Cells[area.Cells.Count / 2]);
            if (closed.Any(c => area.Cells.Any(c.Has)) || ToPen(parts, fence, grid, area) == null) continue;
            var gap = WayOut(grid, fence, area) ?? mid;
            hints.Add(new SpotHint(SpotKind.Pen, new Vector3(gap.X, 0, gap.Y), "Fast ein Gehege: im Zaun ist noch eine Lücke"));
        }
    }

    private readonly record struct Grid(Vector2 Min, int W, int H)
    {
        public Vector2 At(int cell) => Min + new Vector2(cell % W, cell / W) * Cell;
    }

    /// <summary>Eine umschlossene Fläche: ihre Zellen (ohne den Streifen am Zaun) und ihre Größe in m² (mit ihm).</summary>
    private sealed record Area(List<int> Cells, float Size)
    {
        private readonly HashSet<int> _set = new(Cells);
        public bool Has(int cell) => _set.Contains(cell);
    }

    private static void FencePoints(CraftPart p, List<(Vector2, float, int)> into)
    {
        if (p.Kind == CraftKind.Leaves) return;
        if (p.Kind == CraftKind.Stone)
        {
            // aufgeschichtet: Grundriss des Steins, wenn er bis in Zaunhöhe reicht
            if (p.Top < FenceLow || p.Bottom > FenceHigh) return;
            for (int a = -2; a <= 2; a++)
            for (int b = -2; b <= 2; b++)
            {
                var q = p.Center + p.AxisX * (a / 2f) + p.AxisZ * (b / 2f);
                into.Add((new Vector2(q.X, q.Z), 0f, p.Id));
            }
            return;
        }
        foreach (var s in p.Segments)
        {
            int n = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(s.From, s.To) / Cell));
            for (int k = 0; k <= n; k++)
            {
                var q = Vector3.Lerp(s.From, s.To, k / (float)n);
                if (q.Y + s.Radius >= FenceLow && q.Y - s.Radius <= FenceHigh) into.Add((new Vector2(q.X, q.Z), s.Radius, p.Id));
            }
        }
    }

    private static bool[] Blocked(Grid g, List<(Vector2 At, float Radius, int Part)> fence, float gap)
    {
        var blocked = new bool[g.W * g.H];
        foreach (var (at, radius, _) in fence)
        {
            float r = radius + gap / 2f;
            var c = (at - g.Min) / Cell;
            int reach = (int)MathF.Ceiling(r / Cell);
            for (int y = Math.Max(0, (int)c.Y - reach); y <= Math.Min(g.H - 1, (int)c.Y + reach + 1); y++)
            for (int x = Math.Max(0, (int)c.X - reach); x <= Math.Min(g.W - 1, (int)c.X + reach + 1); x++)
                if (Vector2.DistanceSquared(new Vector2(x, y), c) * Cell * Cell <= r * r) blocked[y * g.W + x] = true;
        }
        return blocked;
    }

    private static List<Area> Enclosed(Grid g, List<(Vector2 At, float Radius, int Part)> fence, float gap)
    {
        var seen = Blocked(g, fence, gap); // gesperrt oder schon besucht
        var walls = (bool[])seen.Clone();
        Flood(g, seen, 0); // vom Rand aus: draußen
        var areas = new List<Area>();
        for (int i = 0; i < seen.Length; i++)
        {
            if (seen[i]) continue;
            var cells = Flood(g, seen, i);
            int edge = cells.Count(c => walls[c - 1] || walls[c + 1] || walls[c - g.W] || walls[c + g.W]);
            // der gesperrte Streifen am Zaun gehört zur Fläche dazu
            float size = cells.Count * Cell * Cell + edge * Cell * gap / 2f;
            if (size >= MinPenArea) areas.Add(new Area(cells, size));
        }
        return areas;
    }

    private static List<int> Flood(Grid g, bool[] seen, int start)
    {
        var cells = new List<int> { start };
        seen[start] = true;
        for (int k = 0; k < cells.Count; k++)
            foreach (int n in Around(g, cells[k]))
                if (!seen[n]) { seen[n] = true; cells.Add(n); }
        return cells;
    }

    private static IEnumerable<int> Around(Grid g, int c)
    {
        int x = c % g.W, y = c / g.W;
        if (x > 0) yield return c - 1;
        if (x < g.W - 1) yield return c + 1;
        if (y > 0) yield return c - g.W;
        if (y < g.H - 1) yield return c + g.W;
    }

    private static SpotShape? ToPen(List<CraftPart> parts, List<(Vector2 At, float Radius, int Part)> fence, Grid g, Area area)
    {
        // Stellen zum Stehen: alle halben Meter eine
        int step = (int)MathF.Round(0.5f / Cell);
        var floor = area.Cells.Where(c => c % g.W % step == 0 && c / g.W % step == 0).Select(g.At).ToList();
        if (floor.Count == 0) floor.Add(g.At(area.Cells[area.Cells.Count / 2]));
        // überdacht wie eine Hütte: kein Gehege
        float cover = CoverOver(parts, floor, 0f, FenceHigh);
        if (cover > 0.5f) return null;
        var mean = new Vector2(floor.Average(p => p.X), floor.Average(p => p.Y));
        var mid = floor.MinBy(p => Vector2.DistanceSquared(p, mean)); // bei krummen Zäunen läge der Schwerpunkt draußen
        float far = area.Cells.Max(c => Vector2.Distance(g.At(c), mid)) + FenceGapHint;
        var ids = fence.Where(f => Vector2.Distance(f.At, mid) <= far && floor.Any(p => Vector2.DistanceSquared(p, f.At) < 1.2f)).Select(f => f.Part).Distinct().Order().ToList();
        return new SpotShape(SpotKind.Pen, new Vector3(mid.X, 0, mid.Y), 0f, area.Size, cover, new float[Directions], null, ids, Array.Empty<int>()) { Floor = floor };
    }

    /// <summary>Kürzester Weg von innen nach draußen; die Mitte des engen Stücks darauf ist die Lücke im Zaun.</summary>
    private static Vector2? WayOut(Grid g, List<(Vector2 At, float Radius, int Part)> fence, Area area)
    {
        int from = area.Cells[area.Cells.Count / 2];
        bool[] walls = Blocked(g, fence, FenceGap), narrow = Blocked(g, fence, FenceGapHint);
        var back = new int[walls.Length];
        Array.Fill(back, -1);
        back[from] = from;
        var queue = new Queue<int>();
        queue.Enqueue(from);
        while (queue.TryDequeue(out int c))
        {
            if (!narrow[c] && !area.Has(c)) // weit genug draußen
            {
                var way = new List<int>();
                for (int k = c; k != from; k = back[k]) way.Add(k);
                way.Reverse();
                var tight = way.SkipWhile(k => !narrow[k]).TakeWhile(k => narrow[k]).ToList();
                return tight.Count > 0 ? g.At(tight[tight.Count / 2]) : null;
            }
            foreach (int n in Around(g, c))
                if (back[n] < 0 && !walls[n]) { back[n] = c; queue.Enqueue(n); }
        }
        return null;
    }
}
