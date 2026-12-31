using System.Numerics;
using System.Runtime.CompilerServices;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Wind und Strömung drücken von der Seite auf Gebautes (Adrian, 29.12.2026). Laub und Lehm fangen den Wind wie Segel und geben
/// ihn an die Hölzer weiter, die sie halten; von dort läuft die Kraft über die Bindungen bis in die Pfosten. Ein eingegrabener
/// Pfosten hält dagegen wie ein Hebel: je höher, desto schwerer. Eine Strebe verkürzt den Hebel.
/// </summary>
public sealed partial class BuildingState
{
    /// <summary>Luft- und Wasserdichte (kg/m³).</summary>
    private const float Air = 1.2f, Water = 1000f;
    /// <summary>Widerstandsbeiwerte wie bei der Windprobe: Rundholz quer. Flächen etwas weniger, denn Laub gibt nach.</summary>
    private const float DragWood = 1.1f, DragSail = 0.9f;
    /// <summary>Böen sind um so viel schneller als der mittlere Wind der Stunde.</summary>
    public const float GustFactor = 1.3f;
    /// <summary>Schneller (m/s) fließt kein Bach; Rauheit nach Manning.</summary>
    public const float MaxFlow = 3f;
    private const float Manning = 0.05f;

    /// <summary>Eine Fläche im Wind: ihr Anteil (m²) an einem Holz und ihre Richtung.</summary>
    private readonly record struct Sail(int Wood, float At, Vector3 Normal, float Area);

    private sealed record SailSet(int Version, List<Sail> Sails);
    private static readonly ConditionalWeakTable<CraftSite, SailSet> Sails = new();

    /// <summary>
    /// Auslastung je Holz (Teil-Id) bei Wind von 1 m/s in Richtung <paramref name="dir"/>. Sie wächst mit dem Quadrat der
    /// Geschwindigkeit: Bei v m/s ist sie v² mal so groß. Für die Windprobe im Baumodus.
    /// </summary>
    public static IReadOnlyDictionary<int, float> WindStrain(World world, int origin, IReadOnlyList<CraftPart> parts, IReadOnlyList<(int A, int B)>? ties, Vector3 dir)
    {
        var site = new CraftSite(0, origin) { Parts = parts, Ties = ties?.ToList() };
        var frame = FrameOf(world, site);
        var use = Pressed(frame, WindLoads(world, site, frame, dir), dir);
        return Enumerable.Range(0, use.Length).ToDictionary(i => frame.Wood[i].Id, i => use[i]);
    }

    internal void BreakInStorm(World world)
    {
        foreach (var site in _crafts.ToList())
        {
            var weather = world.Ecology.Weather;
            float wind = site.Fields.Max(f => world.Ecology.Wind[f]) * GustFactor;
            var (flow, stream, depth) = Current(world, site);
            if (wind < 5f && flow < 0.3f) continue;
            var dir = new Vector3(MathF.Cos(weather.WindDirection), 0, MathF.Sin(weather.WindDirection));
            // zuerst weht Laub weg, das entlastet die Pfosten (wie in der Windprobe)
            if (wind >= LeafWind && BlowLeaves(world, site, dir, wind) && !_crafts.Contains(site)) continue;
            var frame = FrameOf(world, site);
            if (wind >= 5f)
            {
                if (Worst(Pressed(frame, WindLoads(world, site, frame, dir), dir), wind * wind) is >= 0 and var i)
                {
                    Break(world, site, frame, i, $"Dem Wind nicht gewachsen ({wind:0} m/s)", $"Eine Böe mit {wind:0} m/s bricht ein Holz am Bau.");
                    continue;
                }
            }
            if (flow >= 0.3f && Worst(Pressed(frame, FlowLoads(world, site, frame), stream), 1f) is >= 0 and var k)
                Break(world, site, frame, k, $"Von der Strömung gebrochen ({depth:0.0} m tief)", $"Die Strömung bricht ein Holz am Bau, das Wasser steht {depth:0.0} m hoch.");
        }

        static int Worst(float[] use, float times)
        {
            int worst = -1;
            for (int i = 0; i < use.Length; i++) if (use[i] * times > 1f && (worst < 0 || use[i] > use[worst])) worst = i;
            return worst;
        }
    }

    /// <summary>
    /// Ab dieser Böe (m/s) reißt unbeschwertes Laub vom Dach, vom Wind her zuerst; so stark wie in der Windprobe
    /// (18 N Halt je Bündel). Laub am Boden bleibt liegen, dort ist es windstiller.
    /// </summary>
    public const float LeafWind = 13.6f;
    /// <summary>So viele Bündel nimmt ein Sturm in einer Stunde höchstens mit, so viele wie die Sturmstufe der Windprobe.</summary>
    public const int LeavesPerHour = 10;

    private bool BlowLeaves(World world, CraftSite site, Vector3 dir, float wind)
    {
        var gone = site.Parts.Where(p => p.Kind == CraftKind.Leaves && p.Bottom > GroundAt(world, site, p.Center) + SpotFinder.MaxBedHeight
                && !site.Parts.Any(o => HoldsDown(o, p)))
            .OrderBy(p => Vector3.Dot(p.Center, dir)).ThenBy(p => p.Id).Take(LeavesPerHour).ToList();
        if (gone.Count == 0) return false;
        // die Chronik nennt es einmal am Tag, nicht jede Stunde
        bool fresh = site.LastBreak is not { } last || world.Tick - last.Tick > world.Calendar.TicksPerDay;
        Lose(world, site, gone.Select(p => p.Id).ToHashSet(), gone[0].Center, $"Laub weggeweht ({wind:0} m/s)", $"Eine Böe mit {wind:0} m/s weht Laub vom Bau.", fresh);
        return true;
    }

    /// <summary>Liegt ein Stein oder Holz auf dem Bündel?</summary>
    private static bool HoldsDown(CraftPart o, CraftPart leaf)
    {
        bool On(Vector3 at) => at.Y > leaf.Center.Y && Vector3.Distance(at, leaf.Center) < 0.2f;
        return o.Kind == CraftKind.Stone ? On(o.Center) : o.Kind == CraftKind.Stick && o.Segments.Any(s => On(CraftPart.Closest(s, leaf.Center)));
    }

    /// <summary>Biegung je Holz unter seitlichen Kräften in Richtung <paramref name="dir"/>.</summary>
    private static float[] Pressed(Frame frame, List<FrameMath.Load> loads, Vector3 dir)
    {
        var members = frame.Members.Select((m, i) =>
        {
            float along = Vector3.Dot(AxisOf(frame.Wood[i]), dir);
            return m with { Weight = 0f, Flat = MathF.Sqrt(MathF.Max(0f, 1f - along * along)) };
        }).ToList();
        return FrameMath.Solve(members, frame.Ties, loads, side: true).Members.Select(r => r.Holds ? r.Use : 0f).ToArray();
    }

    /// <summary>Kräfte (N) bei 1 m/s Wind auf Hölzer und Flächen über Wasser.</summary>
    private static List<FrameMath.Load> WindLoads(World world, CraftSite site, Frame frame, Vector3 dir)
    {
        var loads = new List<FrameMath.Load>();
        foreach (var (i, at, axis, length, radius) in Samples(frame))
        {
            if (at.Y < SurfaceAt(world, site, at)) continue;
            float across = 1f - MathF.Pow(Vector3.Dot(axis, dir), 2f);
            loads.Add(new FrameMath.Load(i, Along(frame.Wood[i], at), 0.5f * Air * DragWood * 2f * radius * length * across));
        }
        foreach (var s in SailsOf(site, frame))
            loads.Add(new FrameMath.Load(s.Wood, s.At, 0.5f * Air * DragSail * s.Area * (0.2f + 0.8f * MathF.Abs(Vector3.Dot(s.Normal, dir)))));
        return loads;
    }

    /// <summary>Kräfte (N) der Strömung auf alles Holz unter Wasser.</summary>
    private static List<FrameMath.Load> FlowLoads(World world, CraftSite site, Frame frame)
    {
        var loads = new List<FrameMath.Load>();
        foreach (var (i, at, axis, length, radius) in Samples(frame))
        {
            int f = FieldOf(world.Terrain, site.Origin, at);
            if (f < 0 || at.Y < GroundOf(world, site.Origin, f) || at.Y > SurfaceAt(world, site, at)) continue;
            var (v, dir) = FlowAt(world, f);
            float across = 1f - MathF.Pow(Vector3.Dot(axis, dir), 2f);
            if (v > 0.1f) loads.Add(new FrameMath.Load(i, Along(frame.Wood[i], at), 0.5f * Water * DragWood * v * v * 2f * radius * length * across));
        }
        return loads;
    }

    /// <summary>Hölzer in kurzen Stücken: Nummer, Mitte, Richtung, Länge, Halbmesser.</summary>
    private static IEnumerable<(int Wood, Vector3 At, Vector3 Axis, float Length, float Radius)> Samples(Frame frame)
    {
        for (int i = 0; i < frame.Wood.Count; i++)
            foreach (var s in frame.Wood[i].Segments)
            {
                float len = Vector3.Distance(s.From, s.To);
                if (len < 1e-3f) continue;
                int n = (int)MathF.Ceiling(len / 0.25f);
                for (int k = 0; k < n; k++) yield return (i, Vector3.Lerp(s.From, s.To, (k + 0.5f) / n), (s.To - s.From) / len, len / n, s.Radius);
            }
    }

    private static List<Sail> SailsOf(CraftSite site, Frame frame)
    {
        if (Sails.TryGetValue(site, out var known) && known.Version == site.Version) return known.Sails;
        var sails = new List<Sail>();
        foreach (var p in site.Parts)
        {
            if (p.Kind is not (CraftKind.Leaves or CraftKind.ClayLayer)) continue;
            var on = Enumerable.Range(0, frame.Wood.Count).Where(i => Touching(p, frame.Wood[i])).ToList();
            float area = (p.Kind == CraftKind.Leaves ? MathF.PI : 4f) * p.AxisX.Length() * p.AxisZ.Length();
            var normal = Vector3.Normalize(Vector3.Cross(p.AxisZ, p.AxisX));
            foreach (int i in on) sails.Add(new Sail(i, Math.Clamp(Along(frame.Wood[i], p.Center), frame.Members[i].From, frame.Members[i].To), normal, area / on.Count));
        }
        Sails.AddOrUpdate(site, new SailSet(site.Version, sails));
        return sails;
    }

    /// <summary>Wasseroberfläche an dieser Stelle (m, relativ zum Startfeld); wo es trocken ist, der Boden.</summary>
    private static float SurfaceAt(World world, CraftSite site, Vector3 at)
    {
        int f = FieldOf(world.Terrain, site.Origin, at);
        return f < 0 ? float.MinValue : GroundOf(world, site.Origin, f) + world.Ecology.WaterDepth[f];
    }

    /// <summary>Stärkste Strömung an diesem Bau (m/s), ihre Richtung und wie tief das Wasser dort steht.</summary>
    private static (float Speed, Vector3 Dir, float Depth) Current(World world, CraftSite site)
    {
        (float Speed, Vector3 Dir, float Depth) best = (0f, Vector3.UnitX, 0f);
        foreach (int f in site.Fields)
            if (FlowAt(world, f) is var (v, dir) && v > best.Speed) best = (v, dir, world.Ecology.WaterDepth[f]);
        return best;
    }

    /// <summary>Wie schnell (m/s) und wohin das Wasser auf einem Feld fließt: aus Tiefe und Gefälle der Oberfläche (Manning).</summary>
    internal static (float Speed, Vector3 Dir) FlowAt(World world, int f)
    {
        var (eco, t) = (world.Ecology, world.Terrain);
        float depth = eco.WaterDepth[f];
        int to = eco.FlowTarget[f];
        if (depth < DryDepth || to < 0 || eco.Outflow[f] < 0.002f) return (0f, Vector3.UnitX);
        float drop = t.Heights[f] + depth - t.Heights[to] - eco.WaterDepth[to];
        if (drop <= 0f) return (0f, Vector3.UnitX);
        float v = MathF.Pow(depth, 2f / 3f) * MathF.Sqrt(drop / FieldMeters) / Manning;
        return (MathF.Min(MaxFlow, v), Vector3.Normalize(OffsetOf(t, f, to)));
    }
}
