using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Eine Kante des Bauraster. Waagrecht (<see cref="AlongX"/>): zwischen Bauzelle (X, Z-1) und (X, Z),
/// von x = X bis X+1 auf Höhe z = Z. Senkrecht: zwischen (X-1, Z) und (X, Z), bei x = X von z = Z bis Z+1.
/// </summary>
public readonly record struct GridEdge(int X, int Z, bool AlongX);

/// <summary>Ein Raum: rundum von Wänden umschlossene, überdachte Bauzellen (Index = z * Breite + x).</summary>
public sealed record Room(IReadOnlyList<int> Cells);

/// <summary>
/// Ein Bauplatz (ADR 0010): rechteckiger Ausschnitt des Bauraster, frei gedreht über dem Sechseck-Gelände.
/// Alle Felder darunter liegen auf <see cref="Layer"/>. Bauteile gehören zu Bauzellen (Boden, Decke)
/// oder zu Kanten zwischen Bauzellen (Wände). Ebene: X nach Osten, Y nach Süden wie <see cref="HexCoord.Center"/>.
/// </summary>
public sealed class BuildSite
{
    /// <summary>Kantenlänge einer Bauzelle: eine halbe Feldbreite.</summary>
    public const float CellSize = 0.5f;

    /// <summary>Ein Geschoss ist zwei Schichten hoch (etwa 2 m, Schicht etwa 1 m).</summary>
    public const int StoreyLayers = 2;

    public BuildSite(int id, float originX, float originY, float angle, int width, int depth, int layer)
    {
        Id = id;
        OriginX = originX;
        OriginY = originY;
        Angle = angle;
        Width = width;
        Depth = depth;
        Layer = layer;
        Floors = new bool[width * depth];
        Roofs = new bool[width * depth];
    }

    public int Id { get; }
    /// <summary>Ecke (0, 0) des Bauplatzes in der Ebene.</summary>
    public float OriginX { get; }
    public float OriginY { get; }
    /// <summary>Drehung im Bogenmaß; das Bauraster folgt dem Gelände nicht.</summary>
    public float Angle { get; }
    public int Width { get; }
    public int Depth { get; }
    public int Layer { get; }

    public bool[] Floors { get; }
    public bool[] Roofs { get; }
    public HashSet<GridEdge> Walls { get; } = new();
    /// <summary>Türen sitzen wie Wände auf Kanten: Lebewesen gehen hindurch, der Raum bleibt geschlossen.</summary>
    public HashSet<GridEdge> Doors { get; } = new();
    /// <summary>Erhöht sich bei jeder Änderung, damit Ansichten neu zeichnen.</summary>
    public int Version { get; private set; }

    public int CellIndex(int x, int z) => z * Width + x;
    public bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Depth;

    /// <summary>Punkt im Bauraster (in Bauzellen gemessen) → Punkt der Ebene.</summary>
    public (float X, float Y) ToPlane(float u, float v)
    {
        float cos = MathF.Cos(Angle), sin = MathF.Sin(Angle);
        u *= CellSize; v *= CellSize;
        return (OriginX + u * cos - v * sin, OriginY + u * sin + v * cos);
    }

    /// <summary>Bauzelle unter einem Punkt der Ebene, oder (-1, -1) außerhalb des Bauplatzes.</summary>
    public (int X, int Z) CellAt(float px, float py)
    {
        float cos = MathF.Cos(Angle), sin = MathF.Sin(Angle);
        float dx = px - OriginX, dy = py - OriginY;
        int x = (int)MathF.Floor((dx * cos + dy * sin) / CellSize);
        int z = (int)MathF.Floor((-dx * sin + dy * cos) / CellSize);
        return InBounds(x, z) ? (x, z) : (-1, -1);
    }

    /// <summary>Alle Felder, die der Bauplatz berührt (Ecken und Mitten der Bauzellen).</summary>
    public HashSet<int> FieldsUnder(TerrainGrid t)
    {
        var fields = new HashSet<int>();
        for (int z = 0; z <= Depth * 2; z++)
        for (int x = 0; x <= Width * 2; x++)
        {
            var (px, py) = ToPlane(x * 0.5f, z * 0.5f);
            var (col, row) = HexCoord.FromPoint(px, py).ToOffset();
            fields.Add(t.InBounds(col, row) ? row * t.Width + col : -1);
        }
        return fields;
    }

    public void SetWall(GridEdge e, bool present)
    {
        if (present ? Walls.Add(e) : Walls.Remove(e)) Version++;
    }

    public void SetFloorAndRoof(int x, int z, bool floor, bool roof)
    {
        int i = CellIndex(x, z);
        Floors[i] = floor;
        Roofs[i] = roof;
        Version++;
    }

    /// <summary>
    /// Ein rechteckiger Raum: Boden und Decke auf allen Bauzellen, Wände rundherum,
    /// optional eine Tür in der Mitte der Südseite.
    /// </summary>
    public void AddRectangleRoom(int x0, int z0, int w, int d, bool door = true)
    {
        for (int z = z0; z < z0 + d; z++)
        for (int x = x0; x < x0 + w; x++)
            SetFloorAndRoof(x, z, true, true);
        int doorX = x0 + w / 2;
        for (int x = x0; x < x0 + w; x++)
        {
            SetWall(new GridEdge(x, z0, true), true);
            var south = new GridEdge(x, z0 + d, true);
            if (door && x == doorX) { if (Doors.Add(south)) Version++; }
            else SetWall(south, true);
        }
        for (int z = z0; z < z0 + d; z++)
        {
            SetWall(new GridEdge(x0, z, false), true);
            SetWall(new GridEdge(x0 + w, z, false), true);
        }
    }

    /// <summary>
    /// Räume finden: von jeder überdachten Bauzelle aus über Kanten ohne Wand ausbreiten. Erreicht die Suche
    /// den Rand des Bauplatzes oder eine Bauzelle ohne Decke, ist es kein Raum. Türen schließen den Raum wie Wände.
    /// </summary>
    public List<Room> FindRooms()
    {
        var rooms = new List<Room>();
        var seen = new bool[Width * Depth];
        var stack = new Stack<(int X, int Z)>();
        for (int z0 = 0; z0 < Depth; z0++)
        for (int x0 = 0; x0 < Width; x0++)
        {
            if (seen[CellIndex(x0, z0)] || !Roofs[CellIndex(x0, z0)]) continue;
            var cells = new List<int>();
            bool closed = true;
            stack.Push((x0, z0));
            seen[CellIndex(x0, z0)] = true;
            while (stack.Count > 0)
            {
                var (x, z) = stack.Pop();
                cells.Add(CellIndex(x, z));
                foreach (var (nx, nz, edge) in Neighbors(x, z))
                {
                    if (Walls.Contains(edge) || Doors.Contains(edge)) continue;
                    if (!InBounds(nx, nz) || !Roofs[CellIndex(nx, nz)]) { closed = false; continue; }
                    int ni = CellIndex(nx, nz);
                    if (seen[ni]) continue;
                    seen[ni] = true;
                    stack.Push((nx, nz));
                }
            }
            if (closed) rooms.Add(new Room(cells));
        }
        return rooms;
    }

    private static IEnumerable<(int X, int Z, GridEdge Edge)> Neighbors(int x, int z)
    {
        yield return (x, z - 1, new GridEdge(x, z, true));
        yield return (x, z + 1, new GridEdge(x, z + 1, true));
        yield return (x - 1, z, new GridEdge(x, z, false));
        yield return (x + 1, z, new GridEdge(x + 1, z, false));
    }
}
