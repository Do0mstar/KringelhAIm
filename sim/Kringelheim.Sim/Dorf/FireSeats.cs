using System.Numerics;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Dorf;

/// <summary>
/// Sitzplätze rings um ein Feuer (Plan Beziehungen, Schritt 1): sechs in der ersten Reihe, zehn dahinter auf Lücke. Reine
/// Rechnung aus der Lage der Feuerstelle, gespeichert wird nur die Nummer beim Förmling (<see cref="Foermling.Seat"/>).
/// </summary>
public static class FireSeats
{
    public const int FirstRow = 6, SecondRow = 10, Count = FirstRow + SecondRow;
    /// <summary>So viel Luft (m) bleibt zwischen Steinring und Sitzendem.</summary>
    public const float Gap = 0.25f;
    /// <summary>Platz (m), den ein Sitzender in der Breite braucht; er sitzt etwas breiter da, als er steht.</summary>
    public static float Width => Foermling.BodyHeight * 0.95f;

    /// <summary>Mitte des Feuers in Metern ab dem Startfeld <c>Origin</c> und Halbmesser seines Rings.</summary>
    public static (int Origin, Vector3 Center, float Ring) CenterOf(World world, Fire fire) =>
        fire.SpotId >= 0 && world.Building.SpotById(fire.SpotId) is { } spot
            ? (spot.Site.Origin, spot.Shape.Center with { Y = BuildingState.GroundOf(world, spot.Site.Origin, fire.Field) }, spot.Shape.Size)
            : (fire.Field, Vector3.Zero, 2f * FormGrid.CellMeters);

    /// <summary>Lage eines Platzes in Metern ab demselben Startfeld wie <see cref="CenterOf"/>.</summary>
    public static Vector3 Position(World world, Fire fire, int seat)
    {
        var (origin, center, ring) = CenterOf(world, fire);
        bool first = seat < FirstRow;
        // mindestens so weit außen, dass sechs nebeneinander passen (bei sechs ist der Abstand gleich dem Halbmesser)
        float radius = MathF.Max(ring + Gap + Width / 2f, Width * 1.1f);
        if (!first) radius = MathF.Max(radius + Width * 1.1f, Width * 1.1f / (2f * MathF.Sin(MathF.PI / SecondRow)));
        float angle = first ? seat * MathF.Tau / FirstRow : (seat - FirstRow + 0.5f) * MathF.Tau / SecondRow;
        var at = center + new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle)) * radius;
        return at with { Y = BuildingState.GroundAt(world, origin, at.X, at.Z) };
    }

    /// <summary>Kann man dort sitzen? Trocken, auf gleicher Höhe wie das Feuer und nichts Gebautes im Weg.</summary>
    public static bool Free(World world, Fire fire, int seat)
    {
        var t = world.Terrain;
        var (origin, center, _) = CenterOf(world, fire);
        var at = Position(world, fire, seat);
        int field = BuildingState.FieldOf(t, origin, at);
        if (field < 0 || MathF.Abs(at.Y - center.Y) > 0.01f || world.Ecology.WaterDepth[field] > 0.05f) return false;
        if (field != fire.Field && (world.Building.IsBlocked(t, field) || world.Building.FormPlotAt(field) != null)) return false;
        // frei Gebautes auf diesem Feld: seine Teile zählen ab dem eigenen Startfeld
        if (world.Building.CraftAt(field) is not { } site) return true;
        var own = fire.SpotId >= 0 ? world.Building.SpotById(fire.SpotId)?.Shape.Parts : null;
        var (ox, oz) = t.CoordOf(origin).Center();
        var (sx, sz) = t.CoordOf(site.Origin).Center();
        var body = at + new Vector3(ox - sx, 0, oz - sz) * BuildingState.FieldMeters;
        body.Y = BuildingState.GroundOf(world, site.Origin, field) + Foermling.BodyHeight * 0.4f;
        return site.Parts.All(p => own?.Contains(p.Id) == true && site.Origin == origin || p.Distance(body) > Foermling.BodyHeight * 0.38f);
    }

    /// <summary>Der nächste freie Platz für jemanden, der auf diesem Feld ankommt, die erste Reihe zuerst; -1, wenn alles besetzt ist.</summary>
    public static int Choose(World world, Fire fire, Foermling who)
    {
        var (origin, _, _) = CenterOf(world, fire);
        var (ox, oz) = world.Terrain.CoordOf(origin).Center();
        var (fx, fz) = world.Terrain.CoordOf(who.Field).Center();
        var from = new Vector3(fx - ox, 0, fz - oz) * BuildingState.FieldMeters;
        int best = -1;
        float bestD = float.MaxValue;
        for (int i = 0; i < Count; i++)
        {
            if (i == FirstRow && best >= 0) break;
            if (world.Village.Members.Exists(m => m != who && m.Alive && m.Seat == i && m.SeatFire == fire.PlotId)) continue;
            float d = Vector3.DistanceSquared(Position(world, fire, i) with { Y = 0 }, from);
            if (d < bestD && Free(world, fire, i)) (best, bestD) = (i, d);
        }
        return best;
    }
}
