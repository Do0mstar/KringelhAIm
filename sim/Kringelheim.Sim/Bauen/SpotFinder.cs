using System.Numerics;

namespace Kringelheim.Sim.Bauen;

/// <summary>Aufgabe eines Platzes: was ein Förmling dort tun kann.</summary>
public enum SpotKind { Fireplace, Bed, DryingRack, Pen, Jetty, ClayPit, PotteryTable }

/// <summary>Ein erkannter Platz, reine Geometrie (ADR 0026). Maße in Metern relativ zur Mitte des Startfelds.</summary>
/// <param name="Angle">Bett: Richtung der Liegefläche; Trockengestell: Richtung der Stange; Angelsteg: hinaus aufs Wasser (Bogenmaß in der x-z-Ebene).</param>
/// <param name="Size">Feuerstelle: Halbmesser des Rings; Bett: Länge der Liegefläche; Trockengestell: freie Länge der Stange; Gehege: Fläche in m²; Angelsteg: Wassertiefe.</param>
/// <param name="Cover">0..1: wie viel davon überdacht ist.</param>
/// <param name="Shelter">Windschutz ringsum in <see cref="SpotFinder.Directions"/> Richtungen, je 0..1 (1 = dicht).</param>
/// <param name="Problem">Warum der Platz so nicht benutzt werden sollte, sonst null.</param>
/// <param name="Parts">Teile, die ihn ausmachen.</param>
/// <param name="Inside">Feuerstelle: Stöcke im Ring (Brennholz).</param>
public sealed record SpotShape(SpotKind Kind, Vector3 Center, float Angle, float Size, float Cover, IReadOnlyList<float> Shelter,
    string? Problem, IReadOnlyList<int> Parts, IReadOnlyList<int> Inside)
{
    /// <summary>Gehege: Stellen im Inneren (x, z), alle halben Meter eine, mit Abstand zum Zaun; sonst leer.</summary>
    public IReadOnlyList<Vector2> Floor { get; init; } = Array.Empty<Vector2>();
    /// <summary>Bett: breit genug für zwei.</summary>
    public bool Double { get; init; }
    /// <summary>Name für Anzeige und Chronik.</summary>
    public string Name => Double ? "Doppelbett" : Spot.NameOf(Kind);
    /// <summary>Platz in einem oberen Stockwerk: der Weg vom Boden hinauf, sonst leer.</summary>
    public IReadOnlyList<Vector3> Way { get; init; } = Array.Empty<Vector3>();
}

/// <summary>Fast ein Platz: was noch fehlt.</summary>
public sealed record SpotHint(SpotKind Kind, Vector3 Center, string Text);

/// <summary>
/// Erkennt in frei gelegten Teilen Plätze mit einer Aufgabe (ADR 0026): Steinkreis = Feuerstelle, Blätterlager = Bett,
/// waagrechte Stange auf Stützen = Trockengestell, geschlossener Zaun = Gehege. Großzügig: Schiefes und Krummes gilt, solange es funktioniert. Beliebig
/// viele Plätze, auch auf einem Feld. Reine Funktion der Teile, ohne Zufall; die Reihenfolge der Teile ist egal.
/// </summary>
public static partial class SpotFinder
{
    // Feuerstelle
    public const int MinStones = 5;
    /// <summary>Größte Lücke zwischen zwei Steinen, von der Mitte gesehen (Grad).</summary>
    public const float MaxGap = 115f;
    public const float MinRing = 0.3f, MaxRing = 1.3f;
    /// <summary>So weit (Anteil) darf der Abstand der Steine von der Mitte schwanken.</summary>
    public const float RingSpread = 0.35f;
    // Bett
    /// <summary>So hoch (m) muss das Laub liegen, damit eine Stelle ganz weich ist; flacher zählt sie anteilig.</summary>
    public const float SoftDepth = 0.14f;
    /// <summary>So weich muss die Liegefläche im Mittel sein (gleichmäßig etwa 12 cm Laub, am Rand darf es dünner sein).</summary>
    public const float MinSoft = 0.85f;
    /// <summary>Dünneres Laub (m) lässt Regen durch.</summary>
    public const float TightLeaves = 0.035f;
    /// <summary>Höher (m) liegende Blätter sind Dach oder Wand, kein Bett.</summary>
    public const float MaxBedHeight = 0.35f;
    // Trockengestell
    public const float MaxSlope = 20f, MinBarHeight = 0.4f, MaxBarHeight = 1.7f, MinBarSpan = 0.4f;
    /// <summary>So viel Platz (m) braucht ein hängender Fisch unter der Stange.</summary>
    public const float HangLength = 0.3f;
    /// <summary>So nah (m) gilt als aufgelegt.</summary>
    public const float Touch = 0.05f;

    public const int Directions = 16;

    public static List<SpotShape> Find(IReadOnlyList<CraftPart> parts, IReadOnlyList<(int A, int B)>? ties = null) => Search(parts, ties, null);

    /// <summary>Plätze und dazu, was fast einer ist.</summary>
    public static (List<SpotShape> Spots, List<SpotHint> Hints) FindWithHints(IReadOnlyList<CraftPart> parts, IReadOnlyList<(int A, int B)>? ties = null)
    {
        var hints = new List<SpotHint>();
        return (Search(parts, ties, hints), hints);
    }

    private static List<SpotShape> Search(IReadOnlyList<CraftPart> parts, IReadOnlyList<(int A, int B)>? ties, List<SpotHint>? hints)
    {
        var sorted = parts.OrderBy(p => p.Id).ToList();
        var spots = new List<SpotShape>();
        Fireplaces(sorted, spots, hints);
        Beds(sorted, spots, hints);
        Racks(sorted, ties ?? Array.Empty<(int, int)>(), spots, hints);
        Pens(sorted, spots, hints);
        return spots;
    }

    // ---------- Feuerstelle ----------

    private readonly record struct Ring(Vector2 Center, float Radius, List<CraftPart> Stones, float Gap, float Score);

    private static void Fireplaces(List<CraftPart> parts, List<SpotShape> spots, List<SpotHint>? hints)
    {
        // nur Steine, die am Boden liegen; aufgestapelte zählen nicht mit
        var free = parts.Where(p => p.Kind == CraftKind.Stone && p.Bottom < 0.12f).ToList();
        while (free.Count >= MinStones && BestRing(free, MinStones, MaxGap) is { } ring)
        {
            var c = new Vector3(ring.Center.X, 0, ring.Center.Y);
            var inside = parts.Where(p => p.Kind == CraftKind.Stick && !p.Buried && p.Bottom < 0.35f && p.Top < 0.8f && Flat(p.Center - c) < ring.Radius).Select(p => p.Id).ToList();
            // Laub über, in oder direkt am Feuer brennt mit ab
            bool leaves = parts.Any(p => p.Kind == CraftKind.Leaves && p.Bottom < 1.3f && Flat(p.Center - c) < ring.Radius + 0.1f);
            spots.Add(new SpotShape(SpotKind.Fireplace, c, 0f, ring.Radius, CoverOver(parts, new[] { ring.Center }, 0.15f, 1.0f), ShelterAround(parts, c, ring.Radius + 0.3f),
                leaves ? "Laub zu nah am Feuer" : null, ring.Stones.Select(s => s.Id).ToList(), inside));
            foreach (var s in ring.Stones) free.Remove(s);
            // was mitten im Ring oder zwischen seinen Steinen liegt, gehört dazu und macht keinen zweiten auf
            free.RemoveAll(s => Flat(s.Center - c) < ring.Radius * (1f + RingSpread));
        }
        if (hints == null || free.Count < 3 || BestRing(free, 3, 240f) is not { } almost) return;
        int missing = MinStones - almost.Stones.Count;
        hints.Add(new SpotHint(SpotKind.Fireplace, new Vector3(almost.Center.X, 0, almost.Center.Y),
            missing > 0 ? $"Fast eine Feuerstelle: noch {(missing == 1 ? "ein Stein" : $"{missing} Steine")} im Kreis" : "Fast eine Feuerstelle: eine Lücke im Steinkreis ist zu groß"));
    }

    /// <summary>Bester Kreis: Mitten auf einem 10-cm-Raster; Steine in ähnlichem Abstand ringsum, die Mitte frei.</summary>
    private static Ring? BestRing(List<CraftPart> stones, int minStones, float maxGap)
    {
        Ring? best = null;
        // feste Rasterpunkte in der Welt, damit dieselben Steine immer dieselbe Mitte ergeben
        int x0 = (int)MathF.Floor(stones.Min(s => s.Center.X) * 10f), x1 = (int)MathF.Ceiling(stones.Max(s => s.Center.X) * 10f);
        int z0 = (int)MathF.Floor(stones.Min(s => s.Center.Z) * 10f), z1 = (int)MathF.Ceiling(stones.Max(s => s.Center.Z) * 10f);
        var near = new List<(float R, float Angle, CraftPart Stone)>();
        for (int ix = x0; ix <= x1; ix++)
        for (int iz = z0; iz <= z1; iz++)
        {
            var c = new Vector2(ix / 10f, iz / 10f);
            near.Clear();
            float closest = float.MaxValue;
            foreach (var s in stones)
            {
                var d = new Vector2(s.Center.X, s.Center.Z) - c;
                float r = d.Length();
                closest = MathF.Min(closest, r);
                if (r >= MinRing && r <= MaxRing) near.Add((r, MathF.Atan2(d.Y, d.X), s));
            }
            if (closest < MinRing || near.Count < minStones) continue;
            // der innerste Kreis zählt: Steine weiter außen gehören zu etwas anderem
            float limit = closest * (1f + 2f * RingSpread);
            var ring = near.Where(n => n.R <= limit).OrderBy(n => n.Angle).ToList();
            if (ring.Count < minStones) continue;
            float mean = ring.Average(n => n.R);
            float spread = ring.Max(n => MathF.Abs(n.R - mean)) / mean;
            if (spread > RingSpread) continue;
            float gap = 0f;
            for (int i = 0; i < ring.Count; i++)
                gap = MathF.Max(gap, i + 1 < ring.Count ? ring[i + 1].Angle - ring[i].Angle : ring[0].Angle + 2f * MathF.PI - ring[i].Angle);
            gap *= 180f / MathF.PI;
            if (gap > maxGap) continue;
            float score = spread + gap / 180f + 0.2f * mean;
            if (best is { } b && score >= b.Score - 1e-5f) continue;
            best = new Ring(c, mean, ring.Select(n => n.Stone).ToList(), gap, score);
        }
        return best;
    }

    // ---------- Bett ----------

    /// <summary>Nur Betten; der Boden liegt auf Höhe 0.</summary>
    internal static (List<SpotShape> Spots, List<SpotHint> Hints) FindBeds(List<CraftPart> parts)
    {
        var (spots, hints) = (new List<SpotShape>(), new List<SpotHint>());
        Beds(parts.OrderBy(p => p.Id).ToList(), spots, hints);
        return (spots, hints);
    }

    private const int BedLong = 9, BedWide = 4, BedAngles = 12;
    /// <summary>Doppelbett: Abstand (m) zwischen den beiden Liegeflächen. Zusammen ist es damit etwa 1 m breit.</summary>
    private static readonly float[] DoubleGaps = { 0.2f, 0.28f };
    /// <summary>Laub so nah (m) am Doppelbett gehört noch dazu und wird kein weiteres Bett.</summary>
    private const float DoubleMargin = 0.2f;

    private static void Beds(List<CraftPart> parts, List<SpotShape> spots, List<SpotHint>? hints)
    {
        float length = Dorf.Foermling.BodyHeight * 1.05f, width = Dorf.Foermling.BodyHeight * 0.5f;
        var low = parts.Where(p => p.Kind == CraftKind.Leaves && p.Top < MaxBedHeight && MathF.Abs(p.AxisX.Y) + MathF.Abs(p.AxisZ.Y) < 0.2f).ToList();
        var stones = parts.Where(p => p.Kind == CraftKind.Stone && p.Bottom < 0.6f).ToList();
        int found = spots.Count;
        var around = parts.Except(low).ToList(); // ein Laubhaufen ist keine Wand gegen den Wind
        // erst die breiten Flächen: Sonst zerfiele eine große in zwei einzelne Betten
        while (low.Count > 0)
        {
            var depth = new LeafDepth(low, stones);
            var best = BestLying(low, depth, length, width, DoubleGaps);
            if (best.Soft < MinSoft) break;
            Add(best.C, best.Angle, Lanes(best.C, best.Angle, width, best.Gap).SelectMany(c => BedPoints(c, best.Angle, length, width)).ToList(), true);
        }
        while (low.Count > 0)
        {
            var depth = new LeafDepth(low, stones);
            var best = BestLying(low, depth, length, width, null);
            if (best.Soft < MinSoft)
            {
                // Reste neben einem fertigen Bett wollen keines werden
                var at = new Vector3(best.C.X, 0, best.C.Y);
                var under = BedPoints(best.C, best.Angle, length, width).ToList();
                float covered = under.Count(q => depth.At(q) > 0f) / (float)under.Count;
                if (hints != null && covered > 0.2f && !spots.Skip(found).Any(s => Flat(s.Center - at) < length))
                {
                    int share = Math.Clamp((int)(100f * best.Soft / MinSoft), 1, 99);
                    hints.Add(new SpotHint(SpotKind.Bed, at,
                        under.Any(q => stones.Any(s => s.HeightAt(q.X, q.Y) != null)) ? "Fast ein Bett: ein Stein liegt im Weg"
                        : covered < 0.75f ? $"Fast ein Bett: noch mehr Blätter daneben, ohne Lücken ({share} %)" : $"Fast ein Bett: noch etwas Laub darauf ({share} %)"));
                }
                return;
            }
            Add(best.C, best.Angle, BedPoints(best.C, best.Angle, length, width).ToList(), false);
        }

        void Add(Vector2 c, float angle, List<Vector2> points, bool two)
        {
            var center = new Vector3(c.X, 0, c.Y);
            var used = low.Where(l => points.Any(q => l.HeightAt(q.X, q.Y) != null)).ToList();
            spots.Add(new SpotShape(SpotKind.Bed, center, angle, length, CoverOver(parts, points, 0f, 0.4f), ShelterAround(around, center, length / 2f),
                null, used.Select(l => l.Id).ToList(), Array.Empty<int>()) { Double = two });
            foreach (var l in used) low.Remove(l);
            if (!two) return;
            var u = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            low.RemoveAll(l =>
            {
                var d = new Vector2(l.Center.X, l.Center.Z) - c;
                return MathF.Abs(Vector2.Dot(d, u)) < length / 2f + DoubleMargin && MathF.Abs(d.Y * u.X - d.X * u.Y) < width + DoubleMargin;
            });
        }
    }

    /// <summary>Die Mitten der beiden Liegeflächen eines Doppelbetts, quer zur Liegerichtung nebeneinander.</summary>
    private static Vector2[] Lanes(Vector2 c, float angle, float width, float gap)
    {
        var across = new Vector2(-MathF.Sin(angle), MathF.Cos(angle)) * ((width + gap) / 2f);
        return new[] { c - across, c + across };
    }

    /// <summary>
    /// Die weichste Liegefläche zwischen je zwei Bündeln; mit <paramref name="gaps"/> zwei nebeneinander, die beide weich
    /// genug sein müssen. Soft ist dann die der schlechteren Seite.
    /// </summary>
    private static (float Soft, Vector2 C, float Angle, float Gap) BestLying(List<CraftPart> low, LeafDepth depth, float length, float width, float[]? gaps)
    {
        (float Soft, Vector2 C, float Angle, float Gap) best = (0f, default, 0f, 0f);
        // das Doppelbett liegt möglichst mitten im Laub, damit am Rand nichts übrig bleibt
        var middle = new Vector2(low.Average(l => l.Center.X), low.Average(l => l.Center.Z));
        float bestScore = float.MinValue;
        foreach (var a in low)
        foreach (var b in low)
        {
            if (b.Id < a.Id || Flat(a.Center - b.Center) > length) continue;
            var mid = (a.Center + b.Center) / 2f;
            var c = new Vector2(mid.X, mid.Z);
            for (int k = 0; k < BedAngles; k++)
            {
                float angle = k * MathF.PI / BedAngles;
                if (gaps == null)
                {
                    float soft = Softness(c, angle);
                    if (soft > best.Soft + 1e-4f) best = (soft, c, angle, 0f);
                    continue;
                }
                foreach (float gap in gaps)
                {
                    var lanes = Lanes(c, angle, width, gap);
                    float soft = Softness(lanes[0], angle);
                    if (soft < MinSoft) continue;
                    soft = MathF.Min(soft, Softness(lanes[1], angle));
                    if (soft < MinSoft) continue;
                    float score = soft - 0.05f * Vector2.Distance(c, middle);
                    if (score > bestScore + 1e-4f) (bestScore, best) = (score, (soft, c, angle, gap));
                }
            }
        }
        return best;

        float Softness(Vector2 c, float angle)
        {
            float soft = 0f;
            foreach (var q in BedPoints(c, angle, length, width)) soft += MathF.Min(1f, depth.At(q) / SoftDepth);
            return soft / (BedLong * BedWide);
        }
    }

    /// <summary>
    /// Wie hoch das Laub liegt, auf einem 4-cm-Raster vorab bestimmt (gestreutes Laub besteht aus vielen kleinen Teilen). Es
    /// zählt nur, wo wirklich Laub ist: Luft zwischen zwei Lagen ist nicht weich, Überlappung zählt nicht doppelt. Unter einem
    /// Stein ist die Tiefe 0.
    /// </summary>
    private sealed class LeafDepth
    {
        private const float Cell = 0.04f, Slice = 0.004f; // Höhe in Scheiben von 4 mm, je Rasterpunkt ein Bit (reicht 51 cm hoch)
        private readonly int _x0, _z0, _w, _h;
        private readonly float[] _depth;

        public LeafDepth(List<CraftPart> leaves, List<CraftPart> stones)
        {
            static float Reach(CraftPart p) => p.AxisX.Length() + p.AxisZ.Length();
            _x0 = (int)MathF.Floor(leaves.Min(l => l.Center.X - Reach(l)) / Cell);
            _z0 = (int)MathF.Floor(leaves.Min(l => l.Center.Z - Reach(l)) / Cell);
            _w = (int)MathF.Ceiling(leaves.Max(l => l.Center.X + Reach(l)) / Cell) - _x0 + 1;
            _h = (int)MathF.Ceiling(leaves.Max(l => l.Center.Z + Reach(l)) / Cell) - _z0 + 1;
            _depth = new float[_w * _h];
            var filled = new UInt128[_w * _h];
            foreach (var l in leaves)
                foreach (var (i, y) in Under(l, Reach(l)))
                {
                    int from = Math.Clamp((int)MathF.Round((y - l.HalfHeight) / Slice), 0, 127), to = Math.Clamp((int)MathF.Round((y + l.HalfHeight) / Slice), 0, 127);
                    filled[i] |= (UInt128.One << to) - (UInt128.One << from);
                }
            for (int i = 0; i < _depth.Length; i++) _depth[i] = (int)UInt128.PopCount(filled[i]) * Slice;
            foreach (var s in stones) foreach (var (i, _) in Under(s, Reach(s))) _depth[i] = 0f;
        }

        private IEnumerable<(int Index, float Y)> Under(CraftPart p, float reach)
        {
            int x1 = Math.Min(_w - 1, (int)MathF.Ceiling((p.Center.X + reach) / Cell) - _x0), z1 = Math.Min(_h - 1, (int)MathF.Ceiling((p.Center.Z + reach) / Cell) - _z0);
            for (int z = Math.Max(0, (int)MathF.Floor((p.Center.Z - reach) / Cell) - _z0); z <= z1; z++)
            for (int x = Math.Max(0, (int)MathF.Floor((p.Center.X - reach) / Cell) - _x0); x <= x1; x++)
                if (p.HeightAt((x + _x0) * Cell, (z + _z0) * Cell) is { } y) yield return (z * _w + x, y);
        }

        public float At(Vector2 p)
        {
            int x = (int)MathF.Round(p.X / Cell) - _x0, z = (int)MathF.Round(p.Y / Cell) - _z0;
            return x < 0 || z < 0 || x >= _w || z >= _h ? 0f : _depth[z * _w + x];
        }
    }

    private static IEnumerable<Vector2> BedPoints(Vector2 c, float angle, float length, float width)
    {
        var u = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        var v = new Vector2(-u.Y, u.X);
        for (int i = 0; i < BedLong; i++)
        for (int j = 0; j < BedWide; j++)
            yield return c + u * (((i + 0.5f) / BedLong - 0.5f) * length) + v * (((j + 0.5f) / BedWide - 0.5f) * width);
    }

    // ---------- Trockengestell ----------

    private static void Racks(List<CraftPart> parts, IReadOnlyList<(int A, int B)> ties, List<SpotShape> spots, List<SpotHint>? hints)
    {
        var solid = parts.Where(p => p.Kind != CraftKind.Leaves).ToList();
        // was trägt sich ohne wen: Berührungen einmal für alle Paare
        var touch = new Dictionary<(int, int), Vector3>();
        var box = solid.Select(BoxOf).ToArray();
        for (int i = 0; i < solid.Count; i++)
        for (int j = 0; j < solid.Count; j++)
        {
            if (i == j || solid[i].Kind != CraftKind.Stick) continue;
            bool tied = ties.Any(t => t.A == solid[i].Id && t.B == solid[j].Id || t.B == solid[i].Id && t.A == solid[j].Id);
            // weit auseinander: die genaue Suche ist teuer, eine Brücke hat Tausende Paare
            if (!tied && Apart(box[i], box[j])) continue;
            var (at, d) = Contact(solid[i], solid[j]);
            if (d > (tied ? 0.15f : Touch)) continue;
            touch[(i, j)] = at;
        }
        for (int i = 0; i < solid.Count; i++)
        for (int j = i + 1; j < solid.Count; j++)
            if (solid[i].Kind == CraftKind.Stone && solid[j].Kind == CraftKind.Stone && StonesTouch(solid[i], solid[j])) touch[(i, j)] = default;
        var next = solid.Select(_ => new HashSet<int>()).ToArray();
        foreach (var (a, b) in touch.Keys) { next[a].Add(b); next[b].Add(a); }
        var boxes = parts.Select(p => (Part: p, Box: BoxOf(p))).ToList();

        for (int i = 0; i < solid.Count; i++)
        {
            var bar = solid[i];
            if (bar.Kind != CraftKind.Stick || bar.Buried || bar.Bottom < 0.1f) continue;
            // Stützen, die auch ohne die Stange auf dem Boden stehen
            var grounded = new HashSet<int>();
            var todo = new Queue<int>();
            for (int k = 0; k < solid.Count; k++)
                if (k != i && (solid[k].Buried || solid[k].Bottom < 0.06f) && grounded.Add(k)) todo.Enqueue(k);
            while (todo.TryDequeue(out int g))
                foreach (int k in next[g])
                    if (k != i && grounded.Add(k)) todo.Enqueue(k);
            var held = Enumerable.Range(0, solid.Count).Where(k => grounded.Contains(k) && touch.ContainsKey((i, k))).Select(k => (Part: k, At: touch[(i, k)])).ToList();
            if (held.Count < 2) continue;
            // die beiden Auflagen, die am weitesten auseinander liegen
            (Vector3 A, Vector3 B, float L) span = default;
            foreach (var p in held)
            foreach (var q in held)
                if (p.Part < q.Part && Flat(q.At - p.At) > span.L) span = (p.At, q.At, Flat(q.At - p.At));
            if (span.L < MinBarSpan) continue;
            var center = (span.A + span.B) / 2f;
            float slope = MathF.Atan2(MathF.Abs(span.B.Y - span.A.Y), span.L) * 180f / MathF.PI;
            // so tief, oder niedrig über einer Feuerstelle, liegt nur Brennholz: das will kein Trockengestell werden
            if (center.Y < MinBarHeight * 0.6f || (center.Y < MinBarHeight && spots.Any(f => f.Kind == SpotKind.Fireplace && Flat(f.Center - center) < 0.6f))) continue;
            // eine Stange mit Laub darauf ist ein Dach
            if (parts.Any(p => p.Kind == CraftKind.Leaves && p.Center.Y > center.Y - 0.1f && bar.Distance(p.Center) < 0.3f)) continue;
            string? why = slope > MaxSlope ? "die Stange hängt zu schief" : MathF.Min(span.A.Y, span.B.Y) < MinBarHeight ? "die Stange hängt zu niedrig"
                : center.Y > MaxBarHeight ? "die Stange hängt zu hoch" : null;
            float open = 0f;
            var under = box[i] with { Min = box[i].Min - new Vector3(0, HangLength, 0) };
            var close = why != null ? new() : boxes.Where(p => p.Part != bar && !Apart(under, p.Box)).Select(p => p.Part).ToList();
            const int steps = 20;
            for (int k = 0; k < steps && why == null; k++)
            {
                var at = Vector3.Lerp(span.A, span.B, (k + 0.5f) / steps);
                at.Y = OnBar(bar, at).Y;
                bool clear = true;
                foreach (float down in new[] { 0.12f, 0.21f, HangLength })
                    clear &= !close.Any(p => p.Distance(at with { Y = at.Y - down }) < 0.03f);
                if (clear) open += span.L / steps;
            }
            if (why == null && open < 0.25f) why = "darunter ist kein Platz zum Aufhängen";
            var points = Enumerable.Range(0, 7).Select(k => Vector3.Lerp(span.A, span.B, (k + 0.5f) / 7f)).Select(p => new Vector2(p.X, p.Z)).ToList();
            if (why != null)
            {
                // Stangen unter einem Blätterdach tragen das Dach: dazu kein Hinweis
                if (CoverOver(parts, points, 0f, center.Y - 0.1f) < 0.1f) hints?.Add(new SpotHint(SpotKind.DryingRack, center, $"Fast ein Trockengestell: {why}"));
                continue;
            }
            spots.Add(new SpotShape(SpotKind.DryingRack, center, MathF.Atan2(span.B.Z - span.A.Z, span.B.X - span.A.X), open,
                CoverOver(parts, points, 0f, center.Y), ShelterAround(parts, center with { Y = 0 }, 0.3f), null,
                held.Select(h => solid[h.Part].Id).Append(bar.Id).Order().ToList(), Array.Empty<int>()));
        }
    }

    /// <summary>Punkt auf dem Holz, der (waagrecht) am nächsten unter oder über der gedachten Linie liegt: krumme Äste hängen durch.</summary>
    private static Vector3 OnBar(CraftPart bar, Vector3 p) => bar.Segments.Select(s => CraftPart.Closest(s, p)).MinBy(q => Vector3.Distance(q, p));

    /// <summary>Kasten, in dem das Teil sicher liegt.</summary>
    private static (Vector3 Min, Vector3 Max) BoxOf(CraftPart p)
    {
        var half = new Vector3(p.AxisX.Length() + p.AxisZ.Length() + p.HalfHeight);
        if (p.Segments.Count == 0) return (p.Center - half, p.Center + half);
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (var s in p.Segments)
        {
            min = Vector3.Min(min, Vector3.Min(s.From, s.To) - new Vector3(s.Radius));
            max = Vector3.Max(max, Vector3.Max(s.From, s.To) + new Vector3(s.Radius));
        }
        return (min, max);
    }

    private static bool Apart((Vector3 Min, Vector3 Max) a, (Vector3 Min, Vector3 Max) b)
    {
        var gap = Vector3.Max(a.Min - b.Max, b.Min - a.Max);
        return MathF.Max(gap.X, MathF.Max(gap.Y, gap.Z)) > Touch + 0.01f;
    }

    private static (Vector3 At, float Distance) Contact(CraftPart stick, CraftPart other)
    {
        var best = (At: default(Vector3), Distance: float.MaxValue);
        foreach (var s in stick.Segments)
        {
            int n = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(s.From, s.To) / 0.04f));
            for (int k = 0; k <= n; k++)
            {
                var p = Vector3.Lerp(s.From, s.To, k / (float)n);
                float d = other.Distance(p) - s.Radius;
                if (d < best.Distance) best = (p, d);
            }
        }
        return best;
    }

    private static bool StonesTouch(CraftPart a, CraftPart b) =>
        Flat(a.Center - b.Center) < 0.4f && MathF.Max(a.Bottom, b.Bottom) - MathF.Min(a.Top, b.Top) < Touch;

    // ---------- Wirkung der Umgebung ----------

    /// <summary>Anteil der Punkte, über denen ab <paramref name="above"/> m Höhe Blätter oder Steine liegen.</summary>
    private static float CoverOver(List<CraftPart> parts, IReadOnlyList<Vector2> points, float around, float above)
    {
        var all = around <= 0f ? points : points.SelectMany(p => new[]
            { p, p + new Vector2(around, 0), p - new Vector2(around, 0), p + new Vector2(0, around), p - new Vector2(0, around) }).ToList();
        return all.Count(q => parts.Any(p => !(p.Kind == CraftKind.Leaves && 2f * p.HalfHeight < TightLeaves) && p.HeightAt(q.X, q.Y) is { } h && h > above)) / (float)all.Count;
    }

    /// <summary>Windschutz je Richtung: Was zwischen <paramref name="from"/> und 2 m Abstand steht, hält den Wind ab.</summary>
    private static float[] ShelterAround(List<CraftPart> parts, Vector3 center, float from)
    {
        var shelter = new float[Directions];
        float[] heights = { 0.15f, 0.35f, 0.55f };
        var around = (center + new Vector3(-2f, heights[0], -2f), center + new Vector3(2f, heights[^1], 2f));
        var near = parts.Where(p => !Apart(around, BoxOf(p))).ToList();
        for (int k = 0; k < Directions; k++)
        {
            float a = k * 2f * MathF.PI / Directions;
            var dir = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            int hit = 0;
            foreach (float h in heights)
                for (float r = from; r <= 2f; r += 0.06f)
                    if (near.Any(p => p.Distance(center + dir * r + new Vector3(0, h, 0)) < 0.04f)) { hit++; break; }
            shelter[k] = hit / (float)heights.Length;
        }
        return shelter;
    }

    private static float Flat(Vector3 d) => MathF.Sqrt(d.X * d.X + d.Z * d.Z);
}
