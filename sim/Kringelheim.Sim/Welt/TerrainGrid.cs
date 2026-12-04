namespace Kringelheim.Sim.Welt;

/// <summary>Höhenfeld der Welt, Werte grob in [0, 1]. Zeilenweise gespeichert.</summary>
public sealed class TerrainGrid
{
    public TerrainGrid(int width, int height)
    {
        Width = width;
        Height = height;
        Heights = new float[width * height];
    }

    public int Width { get; }
    public int Height { get; }
    public float[] Heights { get; }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public float this[int x, int y]
    {
        get => Heights[y * Width + x];
        set => Heights[y * Width + x] = value;
    }
}
