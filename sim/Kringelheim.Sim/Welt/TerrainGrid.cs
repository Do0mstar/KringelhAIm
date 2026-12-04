namespace Kringelheim.Sim.Welt;

/// <summary>
/// Gelände der Welt. <see cref="Heights"/> ist das rohe Höhenfeld in [0, 1],
/// <see cref="Levels"/> die spielrelevante Höhe in diskreten Schichten (0 = unter Wasser).
/// Zeilenweise gespeichert.
/// </summary>
public sealed class TerrainGrid
{
    public const int WaterLevel = 0;

    public TerrainGrid(int width, int height, int levelCount)
    {
        Width = width;
        Height = height;
        LevelCount = levelCount;
        Heights = new float[width * height];
        Levels = new int[width * height];
    }

    public int Width { get; }
    public int Height { get; }
    public int LevelCount { get; }
    public float[] Heights { get; }
    public int[] Levels { get; }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public float this[int x, int y]
    {
        get => Heights[y * Width + x];
        set => Heights[y * Width + x] = value;
    }

    public int LevelAt(int x, int y) => Levels[y * Width + x];
    public bool IsWater(int x, int y) => LevelAt(x, y) <= WaterLevel;
}
