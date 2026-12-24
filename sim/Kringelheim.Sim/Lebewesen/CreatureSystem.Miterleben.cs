using System.Numerics;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Wer eine Begegnung mitbekommt (Plan Beziehungen, 2.4): Blickrichtung, Licht, Deckung und Wände von frei Gebautem. Gilt
/// nur für Begegnungen zwischen Förmlingen; Räuber, Futter und Wasser nehmen sie weiter wahr wie bisher.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>So weit (Felder) vom Feuer ist es nachts hell genug, um alles zu erkennen.</summary>
    public int FireLight { get; set; } = 2;
    private const float FaceHalfAngle = MathF.PI / 2f;

    /// <summary>Bekommt <paramref name="f"/> mit, was da geschieht?</summary>
    internal bool Notices(World world, Foermling f, in Encounter e, Foermling actor, int loud)
    {
        int dist = world.Terrain.CoordOf(f.Field).DistanceTo(world.Terrain.CoordOf(e.Field));
        bool hears = dist <= f.Senses.HearingRange;
        if (f.Action == ActionKind.Sleep) return loud >= 2 && hears;
        if (e.RoleOf(f.Id) != EncounterRole.Witness) return true; // wach und selbst dabei
        if (loud >= 1 && hears) return true;
        if (f.Gaze.Kind == GazeKind.Dream) return false;
        return SeesPerson(world, f, actor, dist);
    }

    private bool SeesPerson(World world, Foermling f, Foermling other, int dist)
    {
        float tod = world.TimeOfDay, day = f.Senses.SightRange(f.Species);
        bool lit = Fires is { } fires && fires.Fires.Any(x => x.Warm && world.Terrain.CoordOf(x.Field).DistanceTo(world.Terrain.CoordOf(other.Field)) <= FireLight);
        float reach = lit ? day : day * LightFactor(f.Species.Activity, Daylight(tod));
        if (dist > MathF.Max(1f, reach)) return false;
        if (dist > 1 && !SeesField(world, f, other.Field, tod, new SenseView(true, day, reach, 0f, MathF.PI))) return false; // Deckung
        Vector3 from = Standing(world, f), to = Standing(world, other), d = to - from;
        if (new Vector2(d.X, d.Z).Length() < 0.3f) return true; // stehen beieinander
        return MathF.Abs(AngleDiff(MathF.Atan2(d.Z, d.X), LookAngle(world, f, from))) <= FaceHalfAngle && !WallBetween(world, f.Field, other.Field, from, to);
    }

    /// <summary>Augenhöhe eines Förmlings in Metern, gemessen ab Feld (0, 0): sein Sitzplatz am Feuer oder die Mitte seines Felds.</summary>
    private Vector3 Standing(World world, Foermling f)
    {
        var t = world.Terrain;
        var eyes = new Vector3(0, Foermling.BodyHeight * 0.75f, 0);
        if (f.Seat >= 0 && Fires?.FireOf(f.SeatFire) is { } fire)
        {
            int origin = FireSeats.CenterOf(world, fire).Origin;
            var seat = FireSeats.Position(world, fire, f.Seat);
            return eyes + FieldCenter(t, origin) + seat with { Y = seat.Y + HeightOf(world, origin) };
        }
        return eyes + FieldCenter(t, f.Field) with { Y = HeightOf(world, f.Field) };
    }

    private static Vector3 FieldCenter(Welt.TerrainGrid t, int field)
    {
        var (x, z) = t.CoordOf(field).Center();
        return new Vector3(x, 0, z) * BuildingState.FieldMeters;
    }

    /// <summary>Höhe des Bodens über Feld 0 in Metern.</summary>
    private static float HeightOf(World world, int field) => BuildingState.GroundOf(world, 0, field);

    /// <summary>Wohin er schaut: zu einer Person, ins Feuer oder dorthin, wohin er zuletzt ging.</summary>
    private float LookAngle(World world, Foermling f, Vector3 from)
    {
        Vector3? at = null;
        if (f.Gaze.Kind == GazeKind.Person)
        {
            int id = f.Gaze.Target;
            if (world.Village.Members.Find(m => m.Id == id && m.Alive) is { } person) at = Standing(world, person);
        }
        // wer sitzt, sitzt zum Feuer, auch wenn die Augen gerade nichts Bestimmtes suchen
        else if (f.Seat >= 0 && Fires?.FireOf(f.SeatFire) is { } fire)
        {
            var (origin, center, _) = FireSeats.CenterOf(world, fire);
            at = FieldCenter(world.Terrain, origin) + center;
        }
        return at is { } p && new Vector2(p.X - from.X, p.Z - from.Z).Length() > 0.05f ? MathF.Atan2(p.Z - from.Z, p.X - from.X) : f.Facing;
    }

    /// <summary>Steht etwas frei Gebautes aus Stein oder Laub zwischen beiden Köpfen? Durch Stöcke sieht man hindurch.</summary>
    private static bool WallBetween(World world, int a, int b, Vector3 from, Vector3 to)
    {
        var sites = new HashSet<CraftSite>();
        foreach (int field in new[] { a, b })
        {
            if (world.Building.CraftAt(field) is { } own) sites.Add(own);
            for (int d = 0; d < 6; d++)
                if (world.Terrain.NeighborIndices[field * 6 + d] is >= 0 and var j && world.Building.CraftAt(j) is { } next) sites.Add(next);
        }
        foreach (var site in sites)
        {
            var origin = FieldCenter(world.Terrain, site.Origin) with { Y = HeightOf(world, site.Origin) };
            Vector3 p0 = from - origin, line = to - from;
            float length = line.Length();
            foreach (var part in site.Parts)
            {
                if (part.Kind == CraftKind.Stick) continue;
                // in kleinen Schritten entlang der Sichtlinie, die Köpfe selbst ausgenommen
                for (float s = 0.2f; s < length - 0.2f; s += 0.05f)
                    if (part.Distance(p0 + line * (s / length)) < 0.03f) return true;
            }
        }
        return false;
    }
}
