namespace Kringelheim.Sim.Bauen;

/// <summary>Grundformen, aus denen Gebäude gezogen werden (ADR 0023, 0025).</summary>
public enum ShapeKind { Box, Cylinder, Sphere }

/// <summary>Eine Zelle des Formrasters: (I, J) waagrecht neben der Feldmitte, K senkrecht ab der Feldoberfläche.</summary>
public readonly record struct FormCell(int I, int J, int K);

/// <summary>
/// Das Formraster (ADR 0025): Würfel mit 0,5 m Kante, an der Mitte des Bauraum-Felds aufgehängt und an der Welt
/// ausgerichtet. In Feldbreiten (Godot-Einheiten, 1 = 3 m) ist eine Zelle 1/6 groß.
/// </summary>
public static class FormGrid
{
    public const float CellMeters = 0.5f;
    /// <summary>Kante einer Zelle in Feldbreiten.</summary>
    public const float CellSize = 1f / 6f;
    /// <summary>Volumen einer Zelle in m³.</summary>
    public const float CellVolume = CellMeters * CellMeters * CellMeters;
    /// <summary>Höchste Höhe einer Form in Zellen (4 m).</summary>
    public const int MaxHeight = 8;

    private const float RowStep = 0.8660254f; // sqrt(3)/2

    /// <summary>Mitte der Zelle in Feldbreiten, relativ zur Feldmitte.</summary>
    public static (float X, float Y) Center(int i, int j) => ((i + 0.5f) * CellSize, (j + 0.5f) * CellSize);

    /// <summary>Zelle unter einem Punkt (relativ zur Feldmitte, in Feldbreiten).</summary>
    public static (int I, int J) CellAt(float x, float y) => ((int)MathF.Floor(x / CellSize), (int)MathF.Floor(y / CellSize));

    /// <summary>Liegt der Punkt (relativ zur Feldmitte) im Sechseck des Felds? Spitze oben, Innenradius ½.</summary>
    public static bool InHex(float x, float y)
    {
        const float eps = 1e-5f;
        float ax = MathF.Abs(x), ay = MathF.Abs(y);
        return ax <= 0.5f + eps && ax * 0.5f + ay * RowStep <= 0.5f + eps;
    }

    /// <summary>Gehört die Zelle zum Feld (Mitte im Sechseck)?</summary>
    public static bool InField(int i, int j)
    {
        var (x, y) = Center(i, j);
        return InHex(x, y);
    }

    /// <summary>Alle Zellen eines Felds (32), Zeile für Zeile.</summary>
    public static IReadOnlyList<(int I, int J)> FieldCells { get; } = BuildFieldCells();

    private static List<(int I, int J)> BuildFieldCells()
    {
        var list = new List<(int I, int J)>();
        for (int j = -4; j <= 3; j++)
            for (int i = -3; i <= 2; i++)
                if (InField(i, j)) list.Add((i, j));
        return list;
    }
}
