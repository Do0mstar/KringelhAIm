using System.Numerics;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Bauen;

/// <summary>Weg über Gebautes von einem Feld zum Nachbarfeld, oder (ohne Nachbar) die Stelle zum Stehen.</summary>
/// <param name="Points">Weg in Metern, relativ zum Startfeld von <paramref name="Site"/>.</param>
/// <param name="FromGround">Beginnt der Weg auf dem Boden (dann an der Feldmitte)?</param>
/// <param name="ToGround">Endet er auf dem Boden?</param>
public sealed record DeckStep(CraftSite Site, IReadOnlyList<Vector3> Points, bool FromGround, bool ToGround);

/// <summary>
/// Wege über Gebautes (Adrian, 23.12.2026: „dass die Firmlinge auch auf den Strukturen laufen können“): Wo ein Feld unter
/// Wasser steht, trägt ein Steg oder eine Brücke. Die Simulation geht weiter von Feld zu Feld; hier steht, welche dieser
/// Schritte das Gebaute möglich macht und wo sie entlangführen.
/// </summary>
public sealed partial class BuildingState
{
    private readonly Dictionary<(int From, int To), DeckStep> _deckSteps = new();
    private readonly Dictionary<int, DeckStep> _deckStands = new();

    /// <summary>Führt Gebautes trocken von Feld zu Nachbarfeld? Nur wo mindestens eins davon im Wasser liegt.</summary>
    public DeckStep? DeckBetween(int from, int to) => _deckSteps.Count == 0 ? null : _deckSteps.GetValueOrDefault((from, to));

    /// <summary>Wo man auf einem Wasserfeld auf Gebautem steht, sonst null.</summary>
    public DeckStep? DeckOn(int field) => _deckStands.Count == 0 ? null : _deckStands.GetValueOrDefault(field);

    private void ClearWays(CraftSite site)
    {
        foreach (var key in _deckSteps.Where(s => s.Value.Site == site).Select(s => s.Key).ToList()) _deckSteps.Remove(key);
        foreach (int f in site.Fields) _deckStands.Remove(f);
    }

    private static bool IsWet(World world, int f) =>
        world.Terrain.Layers[f] <= Welt.TerrainGrid.WaterLayer || world.Ecology.WaterDepth[f] > DryDepth;

    /// <summary>Steigt oder fällt das Wasser, gelten andere Felder als nass: dann neu suchen.</summary>
    internal void RefreshWays(World world)
    {
        foreach (var site in _crafts)
        {
            if (site.Fields.All(f => IsWet(world, f) == site.WetFields.Contains(f))) continue;
            ClearWays(site);
            FindWays(world, site);
        }
    }

    private void FindWays(World world, CraftSite site)
    {
        var t = world.Terrain;
        site.WetFields = site.Fields.Where(f => IsWet(world, f)).ToHashSet();
        if (site.WetFields.Count == 0) return;
        bool Wet(int f) => site.WetFields.Contains(f) || IsWet(world, f);
        var map = WalkMapOf(world, site.Origin, site.Parts);
        if (map.Nodes.Count == 0) return;
        var fieldOf = map.Nodes.Select(n => FieldOf(t, site.Origin, n.At)).ToArray();

        // im Wasser: die größte Fläche des Felds, und darauf die Stelle, die der Feldmitte am nächsten liegt
        var stand = new Dictionary<int, int>();
        foreach (int f in site.Fields.Where(Wet))
        {
            var mid = OffsetOf(t, site.Origin, f);
            var best = Parts(map, i => fieldOf[i] == f && map.Nodes[i].Deck).MaxBy(p => p.Count);
            if (best == null) continue;
            int at = best.MinBy(i => Flat(map.Nodes[i].At - mid));
            stand[f] = at;
            _deckStands[f] = new DeckStep(site, new[] { map.Nodes[at].At }, false, false);
        }
        foreach (var (f, at) in stand)
            for (int d = 0; d < 6; d++)
            {
                int n = t.NeighborIndices[f * 6 + d];
                if (n < 0) continue;
                bool ground = !Wet(n);
                int goal = -1;
                if (stand.TryGetValue(n, out int other)) goal = other;
                else if (ground)
                {
                    // an Land: die nächste Bodenstelle dort, die man vom Steg aus erreicht
                    var mid = OffsetOf(t, site.Origin, n);
                    goal = Reach(map, at, i => fieldOf[i] == f || fieldOf[i] == n).Where(i => fieldOf[i] == n && !map.Nodes[i].Deck)
                        .DefaultIfEmpty(-1).MinBy(i => i < 0 ? 0f : Flat(map.Nodes[i].At - mid));
                }
                if (goal < 0 || !Reach(map, at, i => fieldOf[i] == f || fieldOf[i] == n).Contains(goal)) continue;
                var way = map.Path(at, goal);
                _deckSteps[(f, n)] = new DeckStep(site, way, false, ground);
                _deckSteps[(n, f)] = new DeckStep(site, Enumerable.Reverse(way).ToList(), ground, false);
            }

        static float Flat(Vector3 v) => v.X * v.X + v.Z * v.Z;
    }

    private static HashSet<int> Reach(WalkMap map, int from, Func<int, bool> allowed)
    {
        var seen = new HashSet<int> { from };
        var todo = new Queue<int>(seen);
        while (todo.TryDequeue(out int n))
            foreach (int m in map.Next(n))
                if (allowed(m) && seen.Add(m)) todo.Enqueue(m);
        return seen;
    }

    /// <summary>Zusammenhängende Flächen aus den erlaubten Stellen.</summary>
    private static List<HashSet<int>> Parts(WalkMap map, Func<int, bool> allowed)
    {
        var left = new SortedSet<int>(Enumerable.Range(0, map.Nodes.Count).Where(allowed));
        var parts = new List<HashSet<int>>();
        while (left.Count > 0)
        {
            var part = Reach(map, left.Min, allowed);
            left.ExceptWith(part);
            parts.Add(part);
        }
        return parts;
    }
}
