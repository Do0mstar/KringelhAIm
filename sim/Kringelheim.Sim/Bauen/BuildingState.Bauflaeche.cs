using System.Numerics;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Baufläche des freien Bastelns (ADR 0026): welche Felder dazugehören dürfen und wie hoch der Boden an einer Stelle liegt.
/// Auch flaches Wasser und Stufen von einer Schicht sind erlaubt (Steg, Brücke; Adrian, 23.12.2026).
/// </summary>
public sealed partial class BuildingState
{
    /// <summary>Tiefstes Wasser (m), in dem noch gebaut werden kann.</summary>
    public const float MaxWaterDepth = 1.2f;
    /// <summary>Höchster Unterschied (Schichten) zwischen zwei benachbarten Feldern einer Baufläche.</summary>
    public const int MaxLayerStep = 1;
    /// <summary>Höhe einer Schicht (m).</summary>
    public const float LayerMeters = 1f;
    /// <summary>Bis zu dieser Wassertiefe (m) gilt ein Feld als trocken.</summary>
    private const float DryDepth = 0.05f;

    /// <summary>Taugt das Feld zum freien Basteln? Bekannt, höchstens flaches Wasser, frei von Lager, Acker, Boot, Haus und anderem Gebauten.</summary>
    public bool CanCraftOn(World world, int field) =>
        field >= 0 && field < world.Terrain.FieldCount && world.Ecology.WaterDepth[field] <= MaxWaterDepth && IsFree(world, field);

    /// <summary>Passt das Feld in der Höhe zu denen, die es in der Baufläche berührt?</summary>
    public static bool StepFits(World world, IEnumerable<int> area, int field)
    {
        var t = world.Terrain;
        return area.All(a => t.CoordOf(a).DistanceTo(t.CoordOf(field)) != 1 || Math.Abs(t.Layers[a] - t.Layers[field]) <= MaxLayerStep);
    }

    /// <summary>Bodenhöhe eines Felds in Metern über dem Boden des Startfelds.</summary>
    public static float GroundOf(World world, int origin, int field) =>
        (world.Terrain.Layers[field] - world.Terrain.Layers[origin]) * LayerMeters;

    /// <summary>Bodenhöhe an einer Stelle (m, relativ zum Startfeld); außerhalb der Welt wie am Startfeld.</summary>
    public static float GroundAt(World world, int origin, float x, float z) =>
        FieldOf(world.Terrain, origin, new Vector3(x, 0, z)) is >= 0 and var f ? GroundOf(world, origin, f) : 0f;

    /// <summary>Wassertiefe (m) an einer Stelle relativ zum Startfeld.</summary>
    public static float WaterAt(World world, int origin, float x, float z) =>
        FieldOf(world.Terrain, origin, new Vector3(x, 0, z)) is >= 0 and var f ? world.Ecology.WaterDepth[f] : 0f;

    /// <summary>
    /// Plätze und Fast-Plätze auf einer Baufläche. <see cref="SpotFinder"/> misst Höhen ab dem Boden; liegen die Felder
    /// verschieden hoch, wird je Bodenhöhe gesucht, und es zählt, was auf dieser Höhe steht. Im Wasser gibt es weder Bett
    /// noch Feuerstelle. Rückgabe in den Maßen der Teile.
    /// </summary>
    public static (List<SpotShape> Spots, List<SpotHint> Hints) FindSpots(World world, int origin, IReadOnlyList<int> fields,
        IReadOnlyList<CraftPart> parts, IReadOnlyList<(int A, int B)>? ties = null)
    {
        var spots = new List<SpotShape>();
        var hints = new List<SpotHint>();
        foreach (float level in fields.Select(f => GroundOf(world, origin, f)).Distinct().Order())
        {
            var up = new Vector3(0, level, 0);
            var (found, almost) = SpotFinder.FindWithHints(level == 0f ? parts : parts.Select(p => p.Moved(-up)).ToList(), ties);
            spots.AddRange(found.Where(s => Here(s.Kind, s.Center)).Select(s => s with { Center = s.Center + up }));
            hints.AddRange(almost.Where(h => Here(h.Kind, h.Center)).Select(h => h with { Center = h.Center + up }));

            bool Here(SpotKind kind, Vector3 at) => GroundAt(world, origin, at.X, at.Z) == level
                && (kind == SpotKind.DryingRack || WaterAt(world, origin, at.X, at.Z) <= DryDepth);
        }
        // Worauf man läuft, ist ein Steg oder Boden und kein Gestell
        if (spots.Any(s => s.Kind == SpotKind.DryingRack))
        {
            var decks = WalkMapOf(world, origin, parts).Nodes.Where(n => n.Deck).Select(n => n.At).ToList();
            bool Walked(SpotKind kind, Vector3 at) => kind == SpotKind.DryingRack && decks.Any(d => Vector3.DistanceSquared(d, at) < 0.2f * 0.2f);
            spots.RemoveAll(s => Walked(s.Kind, s.Center));
            hints.RemoveAll(h => Walked(h.Kind, h.Center));
        }
        FindUpperBeds(world, origin, parts, spots, hints);
        FindJetties(world, origin, fields, parts, spots, hints);
        FindClayPits(world, origin, parts, spots, hints);
        FindPotteryTables(world, origin, parts, spots, hints);
        return (spots, hints);
    }
}
