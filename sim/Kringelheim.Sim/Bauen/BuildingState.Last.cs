using System.Numerics;
using System.Runtime.CompilerServices;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Bauen;

/// <summary>Gebrochen (unter Förmlingen, im Wind, in der Strömung): wann, wo (m, relativ zum Startfeld), der Grund in Worten und welche Teile weg sind.</summary>
public sealed record FrameBreak(long Tick, Vector3 At, string Why, IReadOnlyList<int> Parts);

/// <summary>
/// Förmlinge belasten, worauf sie gehen (Adrian, 29.12.2026). Es gelten dieselben Regeln wie im Baumodus
/// (<see cref="FrameMath"/>): Wird ein Holz unter ihnen überlastet, bricht es, und was daran hing, fällt mit.
/// </summary>
public sealed partial class BuildingState
{
    /// <summary>Hölzer, deren Oberflächen höchstens so weit (m) auseinander liegen, stützen einander.</summary>
    private const float Contact = 0.04f;
    /// <summary>So schwer (kg je m³) sind Holz und Stein, wie im Baumodus.</summary>
    private const float WoodDensity = 600f, StoneDensity = 2600f;
    private const float Gravity = 9.8f;

    private sealed record Frame(int Version, List<CraftPart> Wood, List<FrameMath.Member> Members, List<FrameMath.Tie> Ties, List<FrameMath.Load> Stones, FrameMath.Rating[] Empty);

    /// <summary>Aus den Teilen abgeleitet, deshalb nicht Teil des Spielstands.</summary>
    private static readonly ConditionalWeakTable<CraftSite, Frame> Frames = new();

    /// <summary>Wo auf Gebautem ein Förmling gerade geht oder steht, sonst null. Am Anfang und Ende an Land zählt der Weg ab der Feldmitte.</summary>
    public (CraftSite Site, Vector3 At)? OnDeck(World world, Foermling f)
    {
        if (_deckStands.Count == 0 || f.Boat != null || !f.Alive) return null;
        if (f.PreviousField == f.Field || f.MoveProgress >= 1f) return DeckOn(f.Field) is { } stand ? (stand.Site, stand.Points[0]) : null;
        if (DeckBetween(f.PreviousField, f.Field) is not { } way) return null;
        Vector3 Middle(int field) => OffsetOf(world.Terrain, way.Site.Origin, field) with { Y = GroundOf(world, way.Site.Origin, field) };
        var points = way.Points.ToList();
        if (way.FromGround) points.Insert(0, Middle(f.PreviousField));
        if (way.ToGround) points.Add(Middle(f.Field));
        float left = f.MoveProgress * points.Zip(points.Skip(1), Vector3.Distance).Sum();
        for (int i = 0; i + 1 < points.Count; i++)
        {
            float d = Vector3.Distance(points[i], points[i + 1]);
            if (left <= d) return (way.Site, Vector3.Lerp(points[i], points[i + 1], d > 0f ? left / d : 0f));
            left -= d;
        }
        return (way.Site, points[^1]);
    }

    /// <summary>Auslastung je Holz (Teil-Id), leer oder mit einem Förmling an der Stelle <paramref name="at"/>: zum Vergleich mit dem Baumodus.</summary>
    public IReadOnlyDictionary<int, float> StrainOf(World world, CraftSite site, Vector3? at = null)
    {
        var frame = FrameOf(world, site);
        var loads = frame.Stones.ToList();
        if (at is { } p && Under(frame, p) is { } hit) loads.Add(new FrameMath.Load(hit.Wood, hit.At, Foermling.BodyWeight * Gravity));
        var now = FrameMath.Solve(frame.Members, frame.Ties, loads).Members;
        return Enumerable.Range(0, now.Length).ToDictionary(i => frame.Wood[i].Id, i => now[i].Use);
    }

    internal void BreakUnderWalkers(World world)
    {
        if (_deckStands.Count == 0) return;
        var walkers = world.Village.Members.Select(f => (F: f, On: OnDeck(world, f))).Where(x => x.On != null)
            .GroupBy(x => x.On!.Value.Site).Select(g => (Site: g.Key, On: g.Select(x => (x.F, x.On!.Value.At)).ToList())).ToList();
        foreach (var (site, on) in walkers) Strain(world, site, on);
    }

    private void Strain(World world, CraftSite site, List<(Foermling F, Vector3 At)> on)
    {
        var frame = FrameOf(world, site);
        var loads = frame.Stones.ToList();
        foreach (var (_, at) in on)
            if (Under(frame, at) is { } hit) loads.Add(new FrameMath.Load(hit.Wood, hit.At, Foermling.BodyWeight * Gravity));
        if (loads.Count == frame.Stones.Count) return;
        var (now, _) = FrameMath.Solve(frame.Members, frame.Ties, loads);
        // Was schon leer über der Grenze lag, hat beim Bauen gehalten: Es bricht nur, was die Last der Förmlinge überfordert
        int worst = -1;
        for (int i = 0; i < now.Length; i++)
            if (now[i].Use > 1f && now[i].Use > frame.Empty[i].Use + 0.01f && (worst < 0 || now[i].Use > now[worst].Use)) worst = i;
        if (worst < 0) return;

        string why = FrameMath.Text(now[worst].Why, now[worst].Amount);
        Break(world, site, frame, worst, why, $"Ein Holz bricht unter {string.Join(" und ", on.Select(x => x.F.Name))}: {why}.");
        foreach (var (f, _) in on) f.DecisionCooldown = 0; // er merkt es sofort und entscheidet neu
    }

    /// <summary>Das Holz bricht, und was ohne es fällt, ist mit weg.</summary>
    private void Break(World world, CraftSite site, Frame frame, int broken, string why, string text) =>
        Lose(world, site, Fallen(world, site, frame, broken), frame.Wood[broken].Center, why, text, true);

    /// <summary>Diese Teile sind weg; das Bild lässt sie fallen und schreibt den Grund an die Stelle.</summary>
    private void Lose(World world, CraftSite site, HashSet<int> gone, Vector3 place, string why, string text, bool chronicle)
    {
        var left = site.Parts.Where(p => !gone.Contains(p.Id)).ToList();
        var ties = site.Ties?.Where(t => !gone.Contains(t.A) && !gone.Contains(t.B)).ToList();
        CommitCraft(world, site.Origin, site.Fields, left, ties);
        site.LastBreak = new FrameBreak(world.Tick, place, why, gone.Order().ToList());
        if (chronicle) world.Village.Record(world.Tick, text);
        if (world.Log.On(LogTopic.Bau)) world.Log.Write(world, LogTopic.Bau, $"Bau {site.Id}: {text} {gone.Count} Teile weg");
    }

    /// <summary>Das gebrochene Holz, dazu alles, was ohne es keinen Halt mehr hat oder nur darauf lag.</summary>
    private static HashSet<int> Fallen(World world, CraftSite site, Frame frame, int broken)
    {
        var ties = frame.Ties.Where(t => t.A != broken && t.B != broken).ToList();
        var after = FrameMath.Solve(frame.Members, ties, Array.Empty<FrameMath.Load>()).Members;
        var gone = new HashSet<int> { frame.Wood[broken].Id };
        for (int i = 0; i < after.Length; i++)
            if (frame.Empty[i].Holds && !after[i].Holds) gone.Add(frame.Wood[i].Id);
        // Lose Aufgelegtes kippt, wenn es nur noch auf einer Seite seiner Mitte aufliegt (Bohle, der ein Balken fehlt)
        for (bool more = true; more;)
        {
            more = false;
            for (int i = 0; i < frame.Wood.Count; i++)
            {
                if (gone.Contains(frame.Wood[i].Id) || !frame.Empty[i].Holds || frame.Members[i].Ground != null) continue;
                var on = frame.Ties.Where(t => t.A == i || t.B == i).Select(t => t.A == i ? (Other: t.B, At: t.AtA) : (Other: t.A, At: t.AtB)).ToList();
                if (!on.Any(x => gone.Contains(frame.Wood[x.Other].Id))) continue;
                var left = on.Where(x => !gone.Contains(frame.Wood[x.Other].Id)).ToList();
                if (left.Any(x => Bound(site, frame.Wood[i].Id, frame.Wood[x.Other].Id))) continue;
                // Mitte wie beim Gewicht: Achse zwischen den Enden; Nachbarn auf derselben Höhe tragen nicht
                float mid = (frame.Members[i].From + frame.Members[i].To) / 2f;
                left.RemoveAll(x => frame.Empty[x.Other].Gen >= frame.Empty[i].Gen || !LiesOn(frame.Wood[i], frame.Wood[x.Other]));
                if (left.Any(x => x.At <= mid + 0.05f) && left.Any(x => x.At >= mid - 0.05f)) continue;
                more |= gone.Add(frame.Wood[i].Id);
            }
        }
        // Steine, Laub und Lehm fallen mit, wenn sie nur auf Gefallenem lagen; auch gestapelt
        for (bool more = true; more;)
        {
            more = false;
            foreach (var p in site.Parts)
            {
                if (p.Kind == CraftKind.Stick || gone.Contains(p.Id) || p.Bottom < GroundAt(world, site, p.Center) + 0.1f) continue;
                var near = site.Parts.Where(o => o != p && Touching(p, o)).ToList();
                if (near.Any(o => gone.Contains(o.Id)) && !near.Any(o => !gone.Contains(o.Id) && o.Kind == CraftKind.Stick)) more |= gone.Add(p.Id);
            }
        }
        return gone;
    }

    private static Frame FrameOf(World world, CraftSite site)
    {
        if (Frames.TryGetValue(site, out var known) && known.Version == site.Version) return known;
        var wood = site.Parts.Where(p => p.Kind == CraftKind.Stick && p.Segments.Count > 0 && !site.BurntParts.Contains(p.Id)).ToList();
        var members = wood.Select(p => MemberOf(world, site, p)).ToList();
        var ties = new List<FrameMath.Tie>();
        for (int a = 0; a < wood.Count; a++)
            for (int b = a + 1; b < wood.Count; b++)
            {
                bool bound = Bound(site, wood[a].Id, wood[b].Id);
                if (Nearest(wood[a], wood[b]) is var (pa, pb, gap) && gap <= (bound ? 3f : 1f) * Contact)
                    ties.Add(new FrameMath.Tie(a, Along(wood[a], pa), b, Along(wood[b], pb)));
            }
        var stones = new List<FrameMath.Load>();
        foreach (var s in site.Parts.Where(p => p.Kind == CraftKind.Stone))
        {
            float weight = 8f * s.AxisX.Length() * s.AxisZ.Length() * s.HalfHeight * StoneDensity * Gravity;
            var under = Enumerable.Range(0, wood.Count).Where(i => wood[i].Center.Y < s.Center.Y && Touching(s, wood[i])).ToList();
            foreach (int i in under) stones.Add(new FrameMath.Load(i, Along(wood[i], s.Center), weight / under.Count));
        }
        var frame = new Frame(site.Version, wood, members, ties, stones, FrameMath.Solve(members, ties, stones).Members);
        Frames.AddOrUpdate(site, frame);
        return frame;
    }

    /// <summary>Liegt das eine Holz wirklich auf dem anderen, oder ist es nur daneben?</summary>
    private static bool LiesOn(CraftPart top, CraftPart below) =>
        Nearest(top, below) is var (a, b, _) && a.Y - b.Y > 0.5f * Vector3.Distance(a, b);

    private static bool Bound(CraftSite site, int a, int b) => site.Ties?.Exists(t => t == (a, b) || t == (b, a)) == true;

    private static Vector3 AxisOf(CraftPart p) => Vector3.Normalize(p.AxisX.LengthSquared() > 1e-8f ? p.AxisX : p.Segments[0].To - p.Segments[0].From);
    private static float Along(CraftPart p, Vector3 at) => Vector3.Dot(at - p.Center, AxisOf(p));

    private static FrameMath.Member MemberOf(World world, CraftSite site, CraftPart p)
    {
        var axis = AxisOf(p);
        var ends = p.Segments.SelectMany(s => new[] { s.From, s.To }).ToList();
        float radius = p.HalfHeight, weight = p.Segments.Sum(s => MathF.PI * s.Radius * s.Radius * Vector3.Distance(s.From, s.To)) * WoodDensity * Gravity;
        // eingegraben oder mit einem Ende am Boden: dort steht es; liegt es ganz am Boden, trägt es überall
        var low = ends.Where(e => p.Buried ? e == ends.MinBy(x => x.Y) : e.Y - radius < GroundAt(world, site, e) + 0.05f).ToList();
        bool flat = !p.Buried && low.Count > 0 && ends.All(low.Contains);
        return new FrameMath.Member(ends.Min(e => Along(p, e)), ends.Max(e => Along(p, e)), MathF.Sqrt(MathF.Max(0f, 1f - axis.Y * axis.Y)), radius, weight,
            low.Count > 0 ? Along(p, p.Buried ? Rim(low[0]) : low.MinBy(e => e.Y)) : null, flat);

        // eingegraben hält es ab der Bodenhöhe, nicht erst an der Spitze im Loch
        Vector3 Rim(Vector3 tip)
        {
            var up = axis.Y < 0f ? -axis : axis;
            float rise = GroundAt(world, site, tip) - tip.Y;
            return up.Y < 0.1f || rise <= 0f ? tip : tip + up * MathF.Min(rise / up.Y, ends.Max(e => Vector3.Distance(e, tip)));
        }
    }

    private static float GroundAt(World world, CraftSite site, Vector3 at) =>
        FieldOf(world.Terrain, site.Origin, at) is >= 0 and var f ? GroundOf(world, site.Origin, f) : 0f;

    /// <summary>Das Holz, auf dem jemand an dieser Stelle steht.</summary>
    private static (int Wood, float At)? Under(Frame frame, Vector3 at)
    {
        (int, float)? best = null;
        float bestD = 0.35f; // die Füße überbrücken Lücken und Stufen (WalkFinder)
        for (int i = 0; i < frame.Wood.Count; i++)
            foreach (var s in frame.Wood[i].Segments)
            {
                var c = CraftPart.Closest(s, at);
                float d = Vector3.Distance(c, at);
                if (d >= bestD || c.Y > at.Y + 0.05f) continue;
                (bestD, best) = (d, (i, Along(frame.Wood[i], c)));
            }
        return best;
    }

    private static bool Touching(CraftPart a, CraftPart b)
    {
        if (a.Kind == CraftKind.Stick && b.Kind != CraftKind.Stick) (a, b) = (b, a);
        if (b.Kind != CraftKind.Stick) return a.Distance(b.Center) < 0.12f || b.Distance(a.Center) < 0.12f;
        // entlang des Holzes in 5-cm-Schritten
        foreach (var s in b.Segments)
        {
            int n = Math.Max(1, (int)(Vector3.Distance(s.From, s.To) / 0.05f));
            for (int i = 0; i <= n; i++) if (a.Distance(Vector3.Lerp(s.From, s.To, i / (float)n)) - s.Radius < Contact) return true;
        }
        return false;
    }

    /// <summary>Nächste Stellen zweier Hölzer (auf den Achsen) und der Abstand ihrer Oberflächen.</summary>
    private static (Vector3 A, Vector3 B, float Gap) Nearest(CraftPart a, CraftPart b)
    {
        (Vector3, Vector3, float Gap) best = (default, default, float.MaxValue);
        foreach (var s in a.Segments)
            foreach (var o in b.Segments)
            {
                // abwechselnd auf das andere Stück loten: Abstand zweier Strecken ist konvex, das findet die nächste Stelle
                Vector3 p = (s.From + s.To) / 2f, q = CraftPart.Closest(o, p);
                for (int i = 0; i < 12; i++) { p = CraftPart.Closest(s, q); q = CraftPart.Closest(o, p); }
                float gap = Vector3.Distance(p, q) - s.Radius - o.Radius;
                if (gap < best.Gap) best = (p, q, gap);
            }
        return best;
    }
}
