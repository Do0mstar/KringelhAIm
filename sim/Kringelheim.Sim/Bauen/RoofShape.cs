namespace Kringelheim.Sim.Bauen;

/// <summary>Ein Punkt der Dachfläche in Bauzellen: <see cref="X"/>, <see cref="Z"/> im Bauraster, <see cref="H"/> Höhe über der Traufe.</summary>
public readonly record struct RoofPoint(float X, float H, float Z);

/// <summary>
/// Walmdach über einem beliebigen Raumumriss aus Bauzellen (L, T, U, Innenhof). Alle Dachflächen haben dieselbe
/// Neigung, wie beim Straight Skeleton. Für Umrisse aus achsparallelen Kanten ist das genau der Abstand zum
/// Außenraum in der Maximum-Norm: Die Höhe eines Punkts ist die halbe Kantenlänge des größten Quadrats um ihn,
/// das ganz im Raum liegt. Grate, Kehlen und First liegen dann auf Linien durch halbe Bauzellen und auf deren
/// Diagonalen; ein Netz aus Viertelzellen bildet die Fläche deshalb exakt ab.
/// </summary>
public static class RoofShape
{
    /// <summary>Höhe der Dachfläche (in Bauzellen, Neigung 1) im Punkt (x, z) über einem Raum aus <paramref name="cells"/>.</summary>
    public static float Height(IReadOnlySet<GridCell> cells, float x, float z)
    {
        // Abstand in der Maximum-Norm zur nächsten Bauzelle außerhalb; der Rahmen eine Zelle breiter reicht
        int x0 = int.MaxValue, z0 = int.MaxValue, x1 = int.MinValue, z1 = int.MinValue;
        foreach (var c in cells)
        {
            x0 = Math.Min(x0, c.X); x1 = Math.Max(x1, c.X);
            z0 = Math.Min(z0, c.Z); z1 = Math.Max(z1, c.Z);
        }
        float best = float.MaxValue;
        for (int cz = z0 - 1; cz <= z1 + 1; cz++)
        for (int cx = x0 - 1; cx <= x1 + 1; cx++)
        {
            if (cells.Contains(new GridCell(cx, cz))) continue;
            float dx = Math.Max(Math.Max(cx - x, x - (cx + 1)), 0f);
            float dz = Math.Max(Math.Max(cz - z, z - (cz + 1)), 0f);
            best = Math.Min(best, Math.Max(dx, dz));
        }
        return best;
    }

    /// <summary>
    /// Dreiecke der Dachfläche (je drei Punkte, von oben gesehen im Uhrzeigersinn wie Godots Vorderseite) samt Dachüberstand <paramref name="overhang"/>
    /// (in Bauzellen), der die Dachflächen nach außen und unten verlängert.
    /// </summary>
    public static List<RoofPoint> Triangles(IReadOnlyCollection<GridCell> room, float overhang = 0.2f)
    {
        var cells = room as IReadOnlySet<GridCell> ?? new HashSet<GridCell>(room);
        var tris = new List<RoofPoint>();
        var heights = new Dictionary<(float, float), float>();
        RoofPoint P(float x, float z)
        {
            if (!heights.TryGetValue((x, z), out float h)) heights[(x, z)] = h = Height(cells, x, z);
            return new RoofPoint(x, h, z);
        }

        // Fläche: jede Bauzelle in vier Viertel, jedes Viertel als Fächer um seine Mitte
        foreach (var c in cells)
        for (int q = 0; q < 4; q++)
        {
            float ax = c.X + (q & 1) * 0.5f, az = c.Z + (q >> 1) * 0.5f;
            var m = P(ax + 0.25f, az + 0.25f);
            var a = P(ax, az);
            var b = P(ax + 0.5f, az);
            var d = P(ax + 0.5f, az + 0.5f);
            var e = P(ax, az + 0.5f);
            Add(tris, m, a, b); Add(tris, m, b, d); Add(tris, m, d, e); Add(tris, m, e, a);
        }

        // Überstand: an jeder Außenkante ein Streifen, der die Dachfläche nach außen fortsetzt
        if (overhang > 0)
            foreach (var c in cells)
            foreach (var (nx, nz, sx, sz, ex, ez) in Sides(c))
            {
                if (cells.Contains(new GridCell(nx, nz))) continue;
                for (int half = 0; half < 2; half++)
                {
                    float px = sx + (ex - sx) * 0.5f * half, pz = sz + (ez - sz) * 0.5f * half;
                    float qx = sx + (ex - sx) * 0.5f * (half + 1), qz = sz + (ez - sz) * 0.5f * (half + 1);
                    var (mpx, mpz) = Miter(cells, px, pz);
                    var (mqx, mqz) = Miter(cells, qx, qz);
                    var p = new RoofPoint(px, 0, pz);
                    var qq = new RoofPoint(qx, 0, qz);
                    var p2 = new RoofPoint(px + mpx * overhang, -overhang, pz + mpz * overhang);
                    var q2 = new RoofPoint(qx + mqx * overhang, -overhang, qz + mqz * overhang);
                    Add(tris, p, qq, q2);
                    Add(tris, p, q2, p2);
                }
            }
        return tris;
    }

    /// <summary>Die vier Seiten einer Bauzelle: Nachbarzelle sowie Anfang und Ende der Kante.</summary>
    private static IEnumerable<(int Nx, int Nz, float Sx, float Sz, float Ex, float Ez)> Sides(GridCell c)
    {
        yield return (c.X, c.Z - 1, c.X, c.Z, c.X + 1, c.Z);
        yield return (c.X, c.Z + 1, c.X, c.Z + 1, c.X + 1, c.Z + 1);
        yield return (c.X - 1, c.Z, c.X, c.Z, c.X, c.Z + 1);
        yield return (c.X + 1, c.Z, c.X + 1, c.Z, c.X + 1, c.Z + 1);
    }

    /// <summary>
    /// Richtung, in die ein Punkt des Umrisses beim Überstand wandert: weg von den Bauzellen des Raums, an Ecken
    /// diagonal (Gehrung), in der Maximum-Norm auf Länge 1. An einem Punkt, der nur über Eck verbunden ist, bleibt er.
    /// </summary>
    private static (float X, float Z) Miter(IReadOnlySet<GridCell> cells, float x, float z)
    {
        // die vier Viertel rund um den Punkt; auf einer Kantenmitte liegen zwei davon in derselben Zelle
        float sx = 0, sz = 0;
        for (int dz = -1; dz <= 1; dz += 2)
        for (int dx = -1; dx <= 1; dx += 2)
        {
            var c = new GridCell((int)MathF.Floor(x + dx * 0.25f), (int)MathF.Floor(z + dz * 0.25f));
            if (!cells.Contains(c)) { sx += dx; sz += dz; }
        }
        float n = Math.Max(Math.Abs(sx), Math.Abs(sz));
        return n == 0 ? (0, 0) : (sx / n, sz / n);
    }

    /// <summary>Dreieck anhängen, gedreht so, dass seine Vorderseite nach oben zeigt.</summary>
    private static void Add(List<RoofPoint> tris, RoofPoint a, RoofPoint b, RoofPoint c)
    {
        // y-Anteil von (b - a) × (c - a): negativ heißt, von oben gesehen im Uhrzeigersinn, und das ist in Godot die Vorderseite
        float ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z);
        if (ny == 0) return; // senkrecht oder entartet: ohne Fläche von oben
        if (ny < 0) { tris.Add(a); tris.Add(b); tris.Add(c); }
        else { tris.Add(a); tris.Add(c); tris.Add(b); }
    }
}
