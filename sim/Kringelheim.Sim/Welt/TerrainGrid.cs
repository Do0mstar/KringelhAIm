namespace Kringelheim.Sim.Welt;

/// <summary>
/// Gelände der Welt als Sechseck-Raster aus Feldern (rechteckig im odd-r-Versatz gespeichert).
/// <see cref="Heights"/> ist das rohe Höhenfeld in [0, 1], <see cref="Layers"/> die spielrelevante
/// Höhe in ganzen Schichten (0 = unter Wasser). Index = Zeile * Width + Spalte.
/// </summary>
public sealed class TerrainGrid
{
    public const int WaterLayer = 0;

    public TerrainGrid(int width, int height, int layerCount)
    {
        Width = width;
        Height = height;
        LayerCount = layerCount;
        Heights = new float[width * height];
        Layers = new int[width * height];
    }

    /// <summary>Anzahl Spalten.</summary>
    public int Width { get; }
    /// <summary>Anzahl Zeilen.</summary>
    public int Height { get; }
    public int LayerCount { get; }
    public float[] Heights { get; }
    public int[] Layers { get; }

    public bool InBounds(int col, int row) => col >= 0 && row >= 0 && col < Width && row < Height;
    public bool InBounds(HexCoord c) { var (col, row) = c.ToOffset(); return InBounds(col, row); }

    public float this[int col, int row]
    {
        get => Heights[row * Width + col];
        set => Heights[row * Width + col] = value;
    }

    public int LayerAt(int col, int row) => Layers[row * Width + col];
    public int LayerAt(HexCoord c) { var (col, row) = c.ToOffset(); return LayerAt(col, row); }
    public bool IsWater(int col, int row) => LayerAt(col, row) <= WaterLayer;

    /// <summary>Relative Höhe 0..1 (0 = Meeresspiegel, 1 = höchste Schicht).</summary>
    public float Elevation(int index) => (float)Layers[index] / (LayerCount - 1);

    private int[]? _neighborIndices;

    /// <summary>Zählt jede Änderung der Schichten hoch (Erosion, später Terraforming), damit Ansichten neu bauen.</summary>
    public int Version { get; private set; }

    /// <summary>Ändert die Schicht eines Felds um <paramref name="delta"/>, begrenzt auf Land (1..LayerCount-1).</summary>
    public bool ChangeLayer(int index, int delta)
    {
        int target = Math.Clamp(Layers[index] + delta, 1, LayerCount - 1);
        if (Layers[index] <= WaterLayer || target == Layers[index]) return false;
        Layers[index] = target;
        Version++;
        return true;
    }

    /// <summary>
    /// Für Systeme, die viel rechnen: je Feld sechs Nachbar-Indizes (Richtung wie <see cref="HexCoord.Directions"/>),
    /// -1 außerhalb der Welt. Index des Felds i, Richtung d: <c>NeighborIndices[i * 6 + d]</c>.
    /// </summary>
    public int[] NeighborIndices => _neighborIndices ??= BuildNeighborIndices();

    public int FieldCount => Width * Height;

    public HexCoord CoordOf(int index) => HexCoord.FromOffset(index % Width, index / Width);

    private int[] BuildNeighborIndices()
    {
        var result = new int[FieldCount * 6];
        for (int i = 0; i < FieldCount; i++)
        {
            var c = CoordOf(i);
            for (int d = 0; d < 6; d++)
            {
                var n = c.Neighbor(d);
                var (col, row) = n.ToOffset();
                result[i * 6 + d] = InBounds(col, row) ? row * Width + col : -1;
            }
        }
        return result;
    }

    /// <summary>Alle vorhandenen Nachbarfelder (bis zu sechs).</summary>
    public IEnumerable<HexCoord> Neighbors(HexCoord c)
    {
        foreach (var d in HexCoord.Directions)
        {
            var n = c + d;
            if (InBounds(n)) yield return n;
        }
    }
}
