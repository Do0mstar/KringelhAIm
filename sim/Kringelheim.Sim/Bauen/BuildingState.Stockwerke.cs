using System.Numerics;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Betten in oberen Stockwerken (ADR 0027; Adrian, 23.12.2026: „damit wir mehrstöckige Häuser … bauen können“): Laub auf
/// einem begehbaren Boden, zu dem von draußen ein Weg hinaufführt. Im Feldraster bleibt der Platz auf seinem Feld, den Weg
/// hinauf (<see cref="SpotShape.Way"/>) geht nur das Bild.
/// </summary>
public sealed partial class BuildingState
{
    /// <summary>So weit (m) darf der Boden eines Stockwerks schief liegen und zählt noch als eine Höhe.</summary>
    private const float FloorSpan = 0.25f;

    private static void FindUpperBeds(World world, int origin, IReadOnlyList<CraftPart> parts, List<SpotShape> spots, List<SpotHint> hints)
    {
        var raised = parts.Where(p => p.Kind == CraftKind.Leaves && p.Bottom > GroundAt(world, origin, p.Center.X, p.Center.Z) + SpotFinder.MaxBedHeight * 0.5f).ToList();
        if (raised.Count == 0) return;
        var map = WalkMapOf(world, origin, parts);
        // Böden, auf denen Laub liegt, von unten nach oben
        var floors = map.Nodes.Where(n => n.Deck && raised.Any(l => MathF.Abs(l.Center.X - n.At.X) < 0.25f && MathF.Abs(l.Center.Z - n.At.Z) < 0.25f && l.Bottom - n.At.Y is > -0.15f and < 0.2f))
            .Select(n => n.At.Y).Order().ToList();
        var outside = new HashSet<int>();
        foreach (var part in Parts(map, _ => true)) if (part.Any(i => !map.Nodes[i].Deck)) outside.UnionWith(part);
        float last = float.MinValue;
        foreach (float y in floors)
        {
            if (y - last < FloorSpan) continue;
            last = y;
            float floor = y + (floors.Where(o => o >= y && o - y < FloorSpan).Average() - y);
            var up = new Vector3(0, floor, 0);
            var (found, _) = SpotFinder.FindBeds(parts.Where(p => p.Kind != CraftKind.Leaves || p.Bottom > floor - 0.2f).Select(p => p.Moved(-up)).ToList());
            foreach (var bed in found)
            {
                var center = bed.Center + up;
                if (spots.Any(s => s.Kind == SpotKind.Bed && Vector3.Distance(s.Center, center) < 0.5f)) continue;
                int at = map.Nearest(center, 0.35f, deckOnly: true);
                if (at < 0) continue;
                int field = FieldOf(world.Terrain, origin, center);
                var mid = OffsetOf(world.Terrain, origin, field < 0 ? origin : field);
                int start = outside.Contains(at)
                    ? Reach(map, at, _ => true).Where(i => !map.Nodes[i].Deck).MinBy(i => Vector3.DistanceSquared(map.Nodes[i].At with { Y = 0 }, mid with { Y = 0 })) : -1;
                if (start < 0) hints.Add(new SpotHint(SpotKind.Bed, center, "Fast ein Bett oben: Es führt noch kein Weg hinauf"));
                else spots.Add(bed with { Center = center, Way = map.Path(start, at) });
            }
        }
    }
}
