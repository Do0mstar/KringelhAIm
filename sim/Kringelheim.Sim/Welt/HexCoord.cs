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

    private static readonly List<(HexCoord Offset, int Distance)[]> SpiralCache = new();

    /// <summary>
    /// Versätze aller Felder bis <paramref name="radius"/> mit ihrem Abstand, in derselben Reihenfolge wie
    /// <see cref="Spiral"/>; zwischengespeichert, damit häufige Umgebungssuchen nichts anlegen.
    /// </summary>
    public static (HexCoord Offset, int Distance)[] SpiralOffsets(int radius)
    {
        lock (SpiralCache)
        {
            while (SpiralCache.Count <= radius)
            {
                int r = SpiralCache.Count;
                SpiralCache.Add(new HexCoord(0, 0).Spiral(r).Select(h => (h, h.DistanceTo(new HexCoord(0, 0)))).ToArray());
            }
            return SpiralCache[radius];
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
