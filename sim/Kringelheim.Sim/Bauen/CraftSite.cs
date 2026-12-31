using System.Numerics;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>Ein Platz in der Welt: erkannte Form, Feld und was dort gerade passiert (ADR 0026).</summary>
public sealed class Spot
{
    internal Spot(int id, CraftSite site, SpotShape shape, int field) { Id = id; Site = site; Shape = shape; Field = field; }

    public int Id { get; }
    public CraftSite Site { get; }
    public SpotShape Shape { get; internal set; }
    public SpotKind Kind => Shape.Kind;
    /// <summary>Feld, auf dem die Mitte des Platzes liegt.</summary>
    public int Field { get; internal set; }

    /// <summary>Trockengestell: was hängt, in Partien, die nacheinander fertig werden.</summary>
    public List<DryBatch> Hanging { get; } = new();
    public float HangingAmount => Hanging.Sum(b => b.Amount);
    /// <summary>Trockengestell: so viele Fische haben Platz.</summary>
    public float Capacity => CapacityOf(Shape);
    public static float CapacityOf(SpotShape s) => s.Kind == SpotKind.DryingRack ? MathF.Max(2f, MathF.Floor(s.Size / 0.1f)) : 0f;

    // ---------- Bett ----------

    /// <summary>Bett: Nummer des Förmlings, dem es gehört (ADR 0028), sonst -1. Die einzige Stelle, an der das steht.</summary>
    public int Owner { get; internal set; } = -1;
    /// <summary>Der Besitzer, solange er lebt, sonst null.</summary>
    public Foermling? OwnerIn(World w) => Owner < 0 ? null : w.Village.Members.Find(m => m.Id == Owner && m.Alive);
    /// <summary>Bett: womit es der Besitzer geschmückt hat, in dieser Reihenfolge.</summary>
    public IReadOnlyList<Decor> Decor => DecorList;
    internal readonly List<Decor> DecorList = new();

    // ---------- Gehege ----------

    /// <summary>Gehege: die Tiere darin.</summary>
    public IReadOnlyList<Creature> Herd { get { HerdList.RemoveAll(c => !c.Alive || c.Pen != this); return HerdList; } }
    internal readonly List<Creature> HerdList = new();
    /// <summary>Gehege: Futter und Wasser im Trog, in Tagen.</summary>
    public float Trough { get; internal set; }
    /// <summary>Gehege: freie Fläche (m²).</summary>
    public float Room => Kind == SpotKind.Pen ? Shape.Size - Herd.Sum(c => RoomFor(c.Species)) : 0f;
    /// <summary>So viel Fläche (m²) braucht ein Tier, nach seiner Körpermasse.</summary>
    public static float RoomFor(CreatureSpecies s) => MathF.Max(MinRoom, 2.5f * s.PreyNutrition);
    public const float MinRoom = 1.5f;
    /// <summary>Gehege: Felder, deren Mitte im Zaun liegt. Dort kommt kein Tier von außen hinein.</summary>
    internal readonly HashSet<int> Enclosed = new();
    internal bool Encloses(int field) => Enclosed.Contains(field);

    // ---------- Lehmplatz ----------

    /// <summary>Lehmplatz: so viel Lehm (Einheiten) ist schon gestochen; die Grube wird damit tiefer.</summary>
    public float Dug { get; internal set; }
    /// <summary>Lehmplatz: Liegt davor eine Trittfläche? Ohne sie stecken die Förmlinge ab und zu fest.</summary>
    public bool Footing => Kind == SpotKind.ClayPit && Shape.Inside.Count >= BuildingState.MinFooting;

    /// <summary>Wie viel Regen hier ankommt (0..1).</summary>
    public float Wet(World w) => RainAt(w) * (1f - Shape.Cover);

    /// <summary>Wie sehr es hier zieht (0..1): Wind, der durch offene Seiten kommt.</summary>
    public float Draft(World w)
    {
        // WindDirection zeigt, wohin der Wind weht; geprüft wird die Seite, von der er kommt
        float from = w.Ecology.Weather.WindDirection + MathF.PI;
        int k0 = (int)MathF.Round(from / (2f * MathF.PI) * SpotFinder.Directions);
        float open = 0f;
        for (int d = -2; d <= 2; d++) open += 1f - Shape.Shelter[((k0 + d) % SpotFinder.Directions + SpotFinder.Directions) % SpotFinder.Directions];
        return Math.Clamp(w.Ecology.Weather.WindStrength, 0f, 1f) * open / 5f;
    }

    /// <summary>Erholung im Bett je Tag im Vergleich zum nackten Boden (1).</summary>
    public float Rest(World w) => 1.45f - 0.8f * Wet(w) - 0.35f * Draft(w);

    public static float RainAt(World w) => w.Ecology.Weather.Kind == Oekosystem.WeatherKind.Rain ? Math.Clamp(w.Ecology.Weather.Precipitation, 0f, 1f) : 0f;

    /// <summary>Name für Anzeige und Chronik.</summary>
    public string Name => Shape.Name;
    /// <summary>Bett: So viele können darin liegen.</summary>
    public int Places => Shape.Double ? 2 : 1;
    public static string NameOf(SpotKind k) => k switch { SpotKind.Fireplace => "Feuerstelle", SpotKind.Bed => "Bett", SpotKind.Pen => "Gehege", SpotKind.Jetty => "Angelsteg", SpotKind.ClayPit => "Lehmplatz", SpotKind.PotteryTable => "Töpfertisch", _ => "Trockengestell" };
}

/// <summary>Eine Partie Fisch am Trockengestell; Progress 0..1.</summary>
public sealed class DryBatch
{
    public float Amount { get; internal set; }
    public float Progress { get; internal set; }
}

/// <summary>Frei Gebautes auf einem oder mehreren Feldern in seiner Ruhelage, samt den darin erkannten Plätzen (ADR 0026).</summary>
public sealed class CraftSite
{
    internal CraftSite(int id, int origin) { Id = id; Origin = origin; }

    public int Id { get; }
    /// <summary>Startfeld; seine Mitte ist der Nullpunkt der Teile.</summary>
    public int Origin { get; }
    public IReadOnlyList<int> Fields { get; internal set; } = Array.Empty<int>();
    public IReadOnlyList<CraftPart> Parts { get; internal set; } = Array.Empty<CraftPart>();
    public IReadOnlyList<Spot> Spots { get; internal set; } = Array.Empty<Spot>();
    /// <summary>Stöcke, die schon verbrannt sind (Teil-Ids).</summary>
    public IReadOnlySet<int> Burnt => BurntParts;
    internal readonly HashSet<int> BurntParts = new();
    /// <summary>Felder, die bei der letzten Wegsuche unter Wasser standen.</summary>
    internal HashSet<int> WetFields = new();
    /// <summary>Bindungen zwischen Teilen (Ids); null in Spielständen von vor dem 29.12.2026.</summary>
    internal List<(int A, int B)>? Ties;
    /// <summary>Was zuletzt gebrochen ist (unter Förmlingen, im Wind, in der Strömung), sonst null.</summary>
    public FrameBreak? LastBreak { get; internal set; }
    /// <summary>Steigt bei jeder Änderung.</summary>
    public int Version { get; internal set; }
}

/// <summary>Frei Gebautes (ADR 0026): Übergabe aus dem Baumodus und Suche nach Plätzen.</summary>
public sealed partial class BuildingState
{
    /// <summary>Meter je Feldbreite.</summary>
    public const float FieldMeters = 3f;

    private readonly List<CraftSite> _crafts = new();
    private readonly Dictionary<int, CraftSite> _craftAt = new();
    private int _nextCraftId = 1, _nextSpotId = 1;

    public IReadOnlyList<CraftSite> Crafts => _crafts;
    public CraftSite? CraftAt(int field) => _craftAt.GetValueOrDefault(field);
    public IEnumerable<Spot> Spots => _crafts.SelectMany(c => c.Spots);
    public Spot? SpotById(int id)
    {
        foreach (var c in _crafts)
            foreach (var s in c.Spots)
                if (s.Id == id) return s;
        return null;
    }

    /// <summary>
    /// Übernimmt die Endlage aus dem Baumodus: eine Eingabe des Spielers wie jeder andere Befehl. Ein vorhandener Bau mit
    /// diesem Startfeld wird ersetzt; was darin an derselben Stelle dasselbe geblieben ist, bleibt derselbe Platz (Feuer
    /// brennt weiter, Fisch bleibt hängen). Ohne Teile verschwindet der Bau. Null, wenn nichts (mehr) steht oder die Felder nicht taugen.
    /// </summary>
    public CraftSite? CommitCraft(World world, int origin, IReadOnlyList<int> fields, IReadOnlyList<CraftPart> parts, IReadOnlyList<(int A, int B)>? ties = null)
    {
        var site = _crafts.Find(c => c.Origin == origin);
        if (!fields.Contains(origin)) return null;
        foreach (int f in fields)
            if (_craftAt.TryGetValue(f, out var there) ? there != site : !CanCraftOn(world, f)) return null;
        if (fields.Any(f => !StepFits(world, fields, f))) return null;
        var old = site?.Spots ?? Array.Empty<Spot>();
        if (parts.Count == 0)
        {
            if (site == null) return null;
            Clear(site);
            _crafts.Remove(site);
            foreach (var s in old) Dissolve(world, s);
            return null;
        }
        if (site == null) _crafts.Add(site = new CraftSite(_nextCraftId++, origin));
        else Clear(site);
        site.Fields = fields.ToList();
        site.Parts = parts.OrderBy(p => p.Id).ToList();
        site.Ties = ties?.ToList();
        site.BurntParts.IntersectWith(site.Parts.Select(p => p.Id));
        site.Version++;
        foreach (int f in fields) _craftAt[f] = site;

        FindWays(world, site);

        var left = old.ToList();
        var spots = new List<Spot>();
        foreach (var shape in FindSpots(world, origin, site.Fields, site.Parts.Where(p => !site.BurntParts.Contains(p.Id)).ToList(), ties).Spots)
        {
            int field = FieldOf(world.Terrain, origin, shape.Center);
            if (!site.Fields.Contains(field)) field = site.Fields.MinBy(f => Vector3.DistanceSquared(OffsetOf(world.Terrain, origin, f), shape.Center));
            // ein Gehege darf wachsen: es bleibt dasselbe, solange die alte Mitte noch drin liegt
            var same = left.Find(s => s.Kind == shape.Kind && (Vector3.Distance(s.Shape.Center, shape.Center) < 0.5f
                || shape.Floor.Any(p => Vector2.Distance(p, new Vector2(s.Shape.Center.X, s.Shape.Center.Z)) < 0.5f)));
            if (same != null)
            {
                left.Remove(same);
                if (shape.Double && !same.Shape.Double) world.Village.Record(world.Tick, "Aus dem Bett ist ein Doppelbett geworden.");
                (same.Shape, same.Field) = (shape, field);
                Fence(same);
                spots.Add(same);
                continue;
            }
            var spot = new Spot(_nextSpotId++, site, shape, field);
            spots.Add(spot);
            Fence(spot);
            string text = $"{spot.Name} gebaut.";
            world.Village.Record(world.Tick, text);
            if (world.Log.On(LogTopic.Bau)) world.Log.Write(world, LogTopic.Bau, $"Bau {site.Id}: {spot.Name} {spot.Id} auf Feld {field} erkannt");
        }
        site.Spots = spots;
        foreach (var s in left) Dissolve(world, s);
        foreach (var s in spots) if (s.Kind == SpotKind.Pen) CreatureSystem.PenInside(world, s);
        return site;

        void Fence(Spot s)
        {
            Unfence(s);
            if (s.Kind != SpotKind.Pen) return;
            foreach (int f in fields)
            {
                var at = OffsetOf(world.Terrain, origin, f);
                if (s.Shape.Floor.Any(p => Vector2.Distance(p, new Vector2(at.X, at.Z)) < 0.4f)) { s.Enclosed.Add(f); _fenced[f] = s; }
            }
            foreach (var c in s.Herd) c.Field = c.PreviousField = s.Field;
        }

        void Clear(CraftSite s) { ClearWays(s); foreach (int f in s.Fields) _craftAt.Remove(f); }
    }

    /// <summary>Ein Platz ist weg: Was noch hing, liegt nun als Stapel da.</summary>
    private void Dissolve(World world, Spot s)
    {
        Unfence(s);
        if (s.Herd.Count > 0)
        {
            world.Village.Record(world.Tick, s.Herd.Count == 1 ? "Das Gehege ist offen, das Tier läuft davon." : $"Das Gehege ist offen, {s.Herd.Count} Tiere laufen davon.");
            foreach (var c in s.HerdList) c.Pen = null;
            s.HerdList.Clear();
        }
        if (s.HangingAmount > 0.01f) world.Stacks.Put(s.Field, GoodsCatalog.Get(CraftSystem.RawFish), s.HangingAmount);
        s.Hanging.Clear();
    }

    private void Unfence(Spot s)
    {
        foreach (int f in s.Enclosed) _fenced.Remove(f);
        s.Enclosed.Clear();
    }

    private readonly Dictionary<int, Spot> _fenced = new();
    /// <summary>Versperrt ein Zaun einem Tier den Schritt? Nur hinein: Wer nicht hineingehört, schlüpft hinaus.</summary>
    internal bool FenceBlocks(int from, int to) =>
        _fenced.Count > 0 && _fenced.TryGetValue(to, out var pen) && _fenced.GetValueOrDefault(from) != pen;

    /// <summary>Lage einer Feldmitte in Metern relativ zum Startfeld.</summary>
    public static Vector3 OffsetOf(TerrainGrid t, int origin, int field)
    {
        var (x0, y0) = t.CoordOf(origin).Center();
        var (x1, y1) = t.CoordOf(field).Center();
        return new Vector3(x1 - x0, 0, y1 - y0) * FieldMeters;
    }

    internal static int FieldOf(TerrainGrid t, int origin, Vector3 at)
    {
        var (x, y) = t.CoordOf(origin).Center();
        var (col, row) = HexCoord.FromPoint(x + at.X / FieldMeters, y + at.Z / FieldMeters).ToOffset();
        return t.InBounds(col, row) ? row * t.Width + col : -1;
    }
}

/// <summary>
/// Trocknen (ADR 0026): Fisch am Trockengestell wird in <see cref="DryDays"/> zu getrocknetem Fisch, bei Wind schneller, im
/// Regen ohne Dach gar nicht. Fertiges liegt als Stapel darunter, bis es jemand ins Lager trägt.
/// </summary>
public sealed class CraftSystem : ISimSystem
{
    public const string RawFish = "fisch", DriedFish = "fisch_getrocknet";
    /// <summary>So viele Tage braucht eine Partie bei Windstille.</summary>
    public float DryDays { get; set; } = 1f;

    public void Tick(World world)
    {
        float dt = world.Calendar.DayFraction;
        world.Building.RefreshWays(world);
        world.Building.BreakUnderWalkers(world);
        if (world.Tick % Math.Max(1, world.Calendar.TicksPerDay / 24) == 0) world.Building.BreakInStorm(world);
        foreach (var site in world.Building.Crafts)
            foreach (var s in site.Spots)
            {
                if (s.Hanging.Count == 0 || s.Wet(world) > 0.05f) continue;
                float speed = (1f + s.Draft(world)) / DryDays;
                foreach (var b in s.Hanging)
                {
                    b.Progress += dt * speed;
                    if (b.Progress < 1f) continue;
                    world.Stacks.Put(s.Field, GoodsCatalog.Get(DriedFish), b.Amount);
                    string text = $"Am Trockengestell: {b.Amount:0} Fische sind getrocknet.";
                    world.Village.Record(world.Tick, text);
                    if (world.Log.On(LogTopic.Bau)) world.Log.Write(world, LogTopic.Bau, text);
                }
                s.Hanging.RemoveAll(b => b.Progress >= 1f);
            }
    }

    /// <summary>Hängt Fisch auf, höchstens so viel, wie Platz hat; gibt zurück, wie viel genommen wurde.</summary>
    public static float Hang(Spot s, float amount)
    {
        float take = MathF.Min(amount, s.Capacity - s.HangingAmount);
        if (take <= 0.01f) return 0f;
        s.Hanging.Add(new DryBatch { Amount = take });
        return take;
    }
}
