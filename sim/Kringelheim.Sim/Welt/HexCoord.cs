namespace Kringelheim.Sim.Welt;

/// <summary>
/// Position eines Felds im Sechseck-Raster, axiale Koordinaten (Q, R), Sechsecke mit Spitze oben.
/// Gespeichert wird rechteckig in "odd-r"-Versatz (Spalte, Zeile): ungerade Zeilen sind um ein
/// halbes Feld nach rechts versetzt. Siehe docs/adr/0001.
/// </summary>
public readonly record struct HexCoord(int Q, int R)
{
    /// <summary>Die sechs Richtungen, im Uhrzeigersinn ab Osten (Ost, Südost, Südwest, West, Nordwest, Nordost).</summary>
    public static readonly HexCoord[] Directions =
    {
        new(1, 0), new(0, 1), new(-1, 1), new(-1, 0), new(0, -1), new(1, -1),
    };

    public int S => -Q - R;

    public HexCoord Neighbor(int direction) => this + Directions[direction];

    public static HexCoord operator +(HexCoord a, HexCoord b) => new(a.Q + b.Q, a.R + b.R);
    public static HexCoord operator -(HexCoord a, HexCoord b) => new(a.Q - b.Q, a.R - b.R);

    /// <summary>Anzahl Schritte zwischen zwei Feldern.</summary>
    public int DistanceTo(HexCoord o)
    {
        var d = this - o;
        return (Math.Abs(d.Q) + Math.Abs(d.R) + Math.Abs(d.S)) / 2;
    }

    /// <summary>Alle Felder bis zum Abstand <paramref name="radius"/>, von innen nach außen.</summary>
    public IEnumerable<HexCoord> Spiral(int radius)
    {
        yield return this;
        for (int r = 1; r <= radius; r++)
        {
            var c = this + new HexCoord(Directions[4].Q * r, Directions[4].R * r);
            for (int side = 0; side < 6; side++)
            for (int step = 0; step < r; step++)
            {
                yield return c;
                c = c.Neighbor(side);
            }
        }
    }

    private static (HexCoord Offset, int Distance)[][] _spiralCache = Array.Empty<(HexCoord, int)[]>();

    /// <summary>
    /// Versätze aller Felder bis <paramref name="radius"/> mit ihrem Abstand, in derselben Reihenfolge wie
    /// <see cref="Spiral"/>; zwischengespeichert, damit häufige Umgebungssuchen nichts anlegen.
    /// Lesen ohne Sperre: der Zwischenspeicher wird nur als Ganzes ersetzt.
    /// </summary>
    public static (HexCoord Offset, int Distance)[] SpiralOffsets(int radius)
    {
        var cache = Volatile.Read(ref _spiralCache);
        if (radius < cache.Length) return cache[radius];
        lock (typeof(HexCoord))
        {
            cache = _spiralCache;
            if (radius < cache.Length) return cache[radius];
            var grown = new (HexCoord, int)[radius + 1][];
            Array.Copy(cache, grown, cache.Length);
            for (int r = cache.Length; r <= radius; r++)
                grown[r] = new HexCoord(0, 0).Spiral(r).Select(h => (h, h.DistanceTo(new HexCoord(0, 0)))).ToArray();
            Volatile.Write(ref _spiralCache, grown);
            return grown[radius];
        }
    }

    private static Step[][][] _stepCache = new Step[2][][] { Array.Empty<Step[]>(), Array.Empty<Step[]>() };

    /// <summary>Schritt im gespeicherten Raster: Spalten- und Zeilenversatz sowie Abstand.</summary>
    public readonly record struct Step(int DCol, int DRow, int Distance);

    /// <summary>
    /// Wie <see cref="SpiralOffsets"/>, aber gleich als Versatz in Spalte und Zeile des gespeicherten Rasters
    /// für ein Ausgangsfeld in einer Zeile mit Parität <paramref name="rowParity"/> (0 gerade, 1 ungerade).
    /// Erspart in heißen Schleifen das Umrechnen jeder Koordinate.
    /// </summary>
    public static Step[] SpiralSteps(int radius, int rowParity)
    {
        var cache = Volatile.Read(ref _stepCache);
        if (radius < cache[rowParity].Length) return cache[rowParity][radius];
        lock (typeof(HexCoord))
        {
            cache = _stepCache;
            if (radius < cache[rowParity].Length) return cache[rowParity][radius];
            var grown = new Step[2][][];
            for (int p = 0; p < 2; p++)
            {
                var origin = FromOffset(0, p);
                grown[p] = new Step[radius + 1][];
                for (int r = 0; r <= radius; r++)
                    grown[p][r] = SpiralOffsets(r).Select(o =>
                    {
                        var (col, row) = (origin + o.Offset).ToOffset();
                        return new Step(col, row - p, o.Distance);
                    }).ToArray();
            }
            Volatile.Write(ref _stepCache, grown);
            return grown[rowParity][radius];
        }
    }

    public static HexCoord FromOffset(int col, int row) => new(col - (row - (row & 1)) / 2, row);

    public (int Col, int Row) ToOffset() => (Q + (R - (R & 1)) / 2, R);

    /// <summary>
    /// Mittelpunkt in der Ebene, Abstand benachbarter Mittelpunkte = 1.
    /// X nach Osten, Y nach Süden (in Godot: Z).
    /// </summary>
    public (float X, float Y) Center()
    {
        const float rowStep = 0.8660254f; // sqrt(3)/2
        return (Q + R * 0.5f, R * rowStep);
    }

    /// <summary>Das Feld, in dem ein Punkt der Ebene liegt (Umkehrung von <see cref="Center"/>).</summary>
    public static HexCoord FromPoint(float x, float y)
    {
        float r = y / 0.8660254f;
        float q = x - r * 0.5f;
        float s = -q - r;
        int rq = (int)MathF.Round(q), rr = (int)MathF.Round(r), rs = (int)MathF.Round(s);
        float dq = MathF.Abs(rq - q), dr = MathF.Abs(rr - r), ds = MathF.Abs(rs - s);
        if (dq > dr && dq > ds) rq = -rr - rs;
        else if (dr > ds) rr = -rq - rs;
        return new HexCoord(rq, rr);
    }
}
