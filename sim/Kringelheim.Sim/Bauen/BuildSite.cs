using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Eine Kante des Bauraster. Waagrecht (<see cref="AlongX"/>): zwischen Bauzelle (X, Z-1) und (X, Z),
/// von x = X bis X+1 auf Höhe z = Z. Senkrecht: zwischen (X-1, Z) und (X, Z), bei x = X von z = Z bis Z+1.
/// </summary>
public readonly record struct GridEdge(int X, int Z, bool AlongX)
{
    /// <summary>Die beiden Bauzellen links und rechts der Kante.</summary>
    public (GridCell A, GridCell B) Cells => AlongX
        ? (new GridCell(X, Z - 1), new GridCell(X, Z))
        : (new GridCell(X - 1, Z), new GridCell(X, Z));

    /// <summary>Anfang und Ende der Kante im Bauraster (in Bauzellen).</summary>
    public (float U0, float V0, float U1, float V1) Ends => AlongX ? (X, Z, X + 1, Z) : (X, Z, X, Z + 1);
}

/// <summary>Eine Bauzelle des Bauraster; die Koordinaten dürfen negativ sein, der Bauplatz wächst in alle Richtungen.</summary>
public readonly record struct GridCell(int X, int Z);

/// <summary>Ein Bauteil auf einem Bauplatz: Wand oder Tür auf einer Kante, Boden oder Decke auf einer Bauzelle.</summary>
public readonly record struct PartKey(PartKind Kind, int X, int Z, bool AlongX = false)
{
    public bool OnEdge => Kind is PartKind.Wall or PartKind.Door;
    public GridEdge Edge => new(X, Z, AlongX);
    public GridCell Cell => new(X, Z);

    public static PartKey OfEdge(PartKind kind, GridEdge e) => new(kind, e.X, e.Z, e.AlongX);
    public static PartKey OfCell(PartKind kind, GridCell c) => new(kind, c.X, c.Z);

    /// <summary>Wand und Tür teilen sich eine Kante; Boden und Decke nicht.</summary>
    public PartKey Slot => Kind == PartKind.Door ? this with { Kind = PartKind.Wall } : this;

    // eigene Textform: die abgeleiteten Eigenschaften (Slot) würden sonst endlos mitgedruckt
    public override string ToString() => OnEdge ? $"{Kind}({X},{Z},{(AlongX ? "x" : "z")})" : $"{Kind}({X},{Z})";
}

/// <summary>Ein Raum: rundum von Wänden umschlossene, überdachte Bauzellen.</summary>
public sealed record Room(IReadOnlyList<GridCell> Cells);

/// <summary>
/// Ein Bauplatz (ADR 0010): ein frei gedrehtes Bauraster über dem Sechseck-Gelände. Er entsteht mit der ersten Wand,
/// die Lage und Drehung festlegt, und wächst mit jedem Bauteil. Alle Felder darunter werden auf <see cref="Layer"/>
/// eingeebnet. Ebene: X nach Osten, Y nach Süden wie <see cref="HexCoord.Center"/>.
/// </summary>
public sealed class BuildSite
{
    /// <summary>Kantenlänge einer Bauzelle: eine halbe Feldbreite.</summary>
    public const float CellSize = 0.5f;

    /// <summary>Ein Geschoss ist zwei Schichten hoch (etwa 2 m, Schicht etwa 1 m).</summary>
    public const int StoreyLayers = 2;

    public BuildSite(int id, float originX, float originY, float angle, int layer)
    {
        Id = id;
        OriginX = originX;
        OriginY = originY;
        Angle = angle;
        Layer = layer;
    }

    public int Id { get; }
    /// <summary>Ecke (0, 0) des Bauraster in der Ebene.</summary>
    public float OriginX { get; }
    public float OriginY { get; }
    /// <summary>Drehung im Bogenmaß; das Bauraster folgt dem Gelände nicht.</summary>
    public float Angle { get; }
    public int Layer { get; }

    /// <summary>Gebaute Bauteile mit ihrem Material.</summary>
    public Dictionary<GridCell, string> Floors { get; } = new();
    public Dictionary<GridCell, string> Roofs { get; } = new();
    public Dictionary<GridEdge, string> Walls { get; } = new();
    /// <summary>Türen sitzen wie Wände auf Kanten: Förmlinge gehen hindurch, Tiere nicht; der Raum bleibt geschlossen.</summary>
    public Dictionary<GridEdge, string> Doors { get; } = new();
    /// <summary>Geplante Bauteile, an denen die Förmlinge arbeiten.</summary>
    public Dictionary<PartKey, BuildPlan> Plans { get; } = new();

    /// <summary>Erhöht sich bei jeder Änderung, damit Ansichten neu zeichnen.</summary>
    public int Version { get; private set; }
    internal void Touch() => Version++;

    // ---------- Lage ----------

    /// <summary>Punkt im Bauraster (in Bauzellen gemessen) → Punkt der Ebene.</summary>
    public (float X, float Y) ToPlane(float u, float v)
    {
        float cos = MathF.Cos(Angle), sin = MathF.Sin(Angle);
        u *= CellSize; v *= CellSize;
        return (OriginX + u * cos - v * sin, OriginY + u * sin + v * cos);
    }

    /// <summary>Punkt der Ebene → Punkt im Bauraster (in Bauzellen gemessen).</summary>
    public (float U, float V) ToGrid(float px, float py)
    {
        float cos = MathF.Cos(Angle), sin = MathF.Sin(Angle);
        float dx = px - OriginX, dy = py - OriginY;
        return ((dx * cos + dy * sin) / CellSize, (-dx * sin + dy * cos) / CellSize);
    }

    /// <summary>Bauzelle unter einem Punkt der Ebene (auch außerhalb des Bebauten).</summary>
    public GridCell CellAt(float px, float py)
    {
        var (u, v) = ToGrid(px, py);
        return new GridCell((int)MathF.Floor(u), (int)MathF.Floor(v));
    }

    /// <summary>Mitte des Bebauten und Geplanten in der Ebene (für die Kamera).</summary>
    public (float X, float Y) Center()
    {
        var cells = Footprint;
        if (cells.Count == 0) return (OriginX, OriginY);
        return ToPlane((cells.Min(c => c.X) + cells.Max(c => c.X) + 1) / 2f, (cells.Min(c => c.Z) + cells.Max(c => c.Z) + 1) / 2f);
    }

    private HashSet<GridCell>? _footprint;

    /// <summary>Alle Bauzellen, die ein gebautes oder geplantes Bauteil berührt (bei Kanten beide Seiten).</summary>
    public IReadOnlySet<GridCell> Footprint => _footprint ??= BuildFootprint();

    private HashSet<GridCell> BuildFootprint()
    {
        var set = new HashSet<GridCell>(Floors.Keys);
        set.UnionWith(Roofs.Keys);
        foreach (var e in Walls.Keys.Concat(Doors.Keys)) { var (a, b) = e.Cells; set.Add(a); set.Add(b); }
        foreach (var k in Plans.Keys)
        {
            if (k.OnEdge) { var (a, b) = k.Edge.Cells; set.Add(a); set.Add(b); }
            else set.Add(k.Cell);
        }
        return set;
    }

    /// <summary>Gehört die Bauzelle zum Bauplatz oder liegt sie höchstens <paramref name="margin"/> Bauzellen daneben?</summary>
    public bool Near(GridCell c, int margin)
    {
        var fp = Footprint;
        for (int dz = -margin; dz <= margin; dz++)
        for (int dx = -margin; dx <= margin; dx++)
            if (fp.Contains(new GridCell(c.X + dx, c.Z + dz))) return true;
        return false;
    }

    /// <summary>Felder unter einer Bauzelle (Ecken und Mitte).</summary>
    public IEnumerable<int> FieldsUnder(TerrainGrid t, GridCell c)
    {
        for (int k = 0; k < 5; k++)
        {
            float u = k == 4 ? c.X + 0.5f : c.X + (k & 1), v = k == 4 ? c.Z + 0.5f : c.Z + (k >> 1);
            var (px, py) = ToPlane(u, v);
            var (col, row) = HexCoord.FromPoint(px, py).ToOffset();
            yield return t.InBounds(col, row) ? row * t.Width + col : -1;
        }
    }

    /// <summary>Felder unter einem Bauteil.</summary>
    public HashSet<int> FieldsUnder(TerrainGrid t, PartKey k)
    {
        if (!k.OnEdge) return FieldsUnder(t, k.Cell).ToHashSet();
        var set = new HashSet<int>();
        var (u0, v0, u1, v1) = k.Edge.Ends;
        for (int s = 0; s <= 2; s++)
        {
            var (px, py) = ToPlane(u0 + (u1 - u0) * s / 2f, v0 + (v1 - v0) * s / 2f);
            var (col, row) = HexCoord.FromPoint(px, py).ToOffset();
            set.Add(t.InBounds(col, row) ? row * t.Width + col : -1);
        }
        return set;
    }

    /// <summary>Alle Felder, die der Bauplatz berührt.</summary>
    public HashSet<int> FieldsUnder(TerrainGrid t)
    {
        var fields = new HashSet<int>();
        foreach (var c in Footprint) fields.UnionWith(FieldsUnder(t, c));
        return fields;
    }

    /// <summary>Das Feld, auf dem ein Förmling steht, um an einem Bauteil zu arbeiten: unter dessen Mitte.</summary>
    public int WorkField(TerrainGrid t, PartKey k)
    {
        var (u, v) = k.OnEdge
            ? (k.AlongX ? (k.X + 0.5f, (float)k.Z) : ((float)k.X, k.Z + 0.5f))
            : (k.X + 0.5f, k.Z + 0.5f);
        var (px, py) = ToPlane(u, v);
        var (col, row) = HexCoord.FromPoint(px, py).ToOffset();
        return t.InBounds(col, row) ? row * t.Width + col : -1;
    }

    // ---------- Bauteile ----------

    public bool IsBuilt(PartKey k) => k.Kind switch
    {
        PartKind.Wall => Walls.ContainsKey(k.Edge),
        PartKind.Door => Doors.ContainsKey(k.Edge),
        PartKind.Floor => Floors.ContainsKey(k.Cell),
        _ => Roofs.ContainsKey(k.Cell),
    };

    /// <summary>Ein Bauteil fertigstellen (oder direkt setzen, etwa für Probehäuser). Eine Tür ersetzt die Wand auf der Kante.</summary>
    public void Build(PartKey k, string material)
    {
        switch (k.Kind)
        {
            case PartKind.Wall: Doors.Remove(k.Edge); Walls[k.Edge] = material; break;
            case PartKind.Door: Walls.Remove(k.Edge); Doors[k.Edge] = material; break;
            case PartKind.Floor: Floors[k.Cell] = material; break;
            default: Roofs[k.Cell] = material; break;
        }
        Plans.Remove(k);
        Changed();
    }

    /// <summary>Ein gebautes Bauteil entfernen.</summary>
    public bool Demolish(PartKey k)
    {
        bool removed = k.Kind switch
        {
            PartKind.Wall => Walls.Remove(k.Edge),
            PartKind.Door => Doors.Remove(k.Edge),
            PartKind.Floor => Floors.Remove(k.Cell),
            _ => Roofs.Remove(k.Cell),
        };
        if (removed) Changed();
        return removed;
    }

    internal void Changed()
    {
        _footprint = null;
        _enclosedPlanned = _enclosedBuilt = null;
        Version++;
    }

    /// <summary>Für Tests und Probehäuser: Wand setzen oder entfernen.</summary>
    public void SetWall(GridEdge e, bool present)
    {
        if (present) Build(PartKey.OfEdge(PartKind.Wall, e), "holz");
        else Demolish(PartKey.OfEdge(PartKind.Wall, e));
    }

    /// <summary>
    /// Ein rechteckiger Raum, sofort gebaut: Boden und Decke auf allen Bauzellen, Wände rundherum,
    /// optional eine Tür in der Mitte der Südseite. Für Probehäuser und Tests.
    /// </summary>
    public void AddRectangleRoom(int x0, int z0, int w, int d, bool door = true, string material = "holz")
    {
        foreach (var k in RectangleRoom(x0, z0, w, d, door)) Build(k, material);
    }

    /// <summary>Die Bauteile eines rechteckigen Raums; ohne <paramref name="roof"/> plant das Dach sich selbst, sobald die Wände den Raum schließen.</summary>
    public static IEnumerable<PartKey> RectangleRoom(int x0, int z0, int w, int d, bool door = true, bool roof = true)
    {
        for (int z = z0; z < z0 + d; z++)
        for (int x = x0; x < x0 + w; x++)
        {
            yield return new PartKey(PartKind.Floor, x, z);
            if (roof) yield return new PartKey(PartKind.Roof, x, z);
        }
        int doorX = x0 + w / 2;
        for (int x = x0; x < x0 + w; x++)
        {
            yield return new PartKey(PartKind.Wall, x, z0, true);
            yield return new PartKey(door && x == doorX ? PartKind.Door : PartKind.Wall, x, z0 + d, true);
        }
        for (int z = z0; z < z0 + d; z++)
        {
            yield return new PartKey(PartKind.Wall, x0, z, false);
            yield return new PartKey(PartKind.Wall, x0 + w, z, false);
        }
    }

    // ---------- Geschlossene Bereiche (automatische Dächer) ----------

    /// <summary>Bauzellen, in denen der Architekt ein automatisches Dach abgelehnt hat (Decke entfernt).</summary>
    public HashSet<GridCell> NoAutoRoof { get; } = new();

    private HashSet<GridCell>? _enclosedPlanned, _enclosedBuilt;

    /// <summary>
    /// Bauzellen, die rundum von Wänden und Türen umschlossen sind, mit Decke oder ohne. Mit <paramref name="withPlans"/>
    /// zählen auch geplante Wände: so entsteht der Dachplan, sobald der Architekt den Umriss schließt.
    /// </summary>
    public IReadOnlySet<GridCell> EnclosedCells(bool withPlans) => withPlans
        ? _enclosedPlanned ??= FindEnclosed(true)
        : _enclosedBuilt ??= FindEnclosed(false);

    private HashSet<GridCell> FindEnclosed(bool withPlans)
    {
        var edges = new HashSet<GridEdge>(Walls.Keys);
        edges.UnionWith(Doors.Keys);
        if (withPlans) foreach (var k in Plans.Keys) if (k.OnEdge) edges.Add(k.Edge);
        var result = new HashSet<GridCell>();
        if (edges.Count < 4) return result;

        // Rahmen um alle Wände, eine Bauzelle breiter; von dessen Rand aus über Kanten ohne Wand ausbreiten.
        // Was die Suche nicht erreicht, ist umschlossen.
        int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
        foreach (var e in edges)
        {
            var (a, b) = e.Cells;
            minX = Math.Min(minX, Math.Min(a.X, b.X)); maxX = Math.Max(maxX, Math.Max(a.X, b.X));
            minZ = Math.Min(minZ, Math.Min(a.Z, b.Z)); maxZ = Math.Max(maxZ, Math.Max(a.Z, b.Z));
        }
        minX--; minZ--; maxX++; maxZ++;
        var outside = new HashSet<GridCell>();
        var stack = new Stack<GridCell>();
        for (int x = minX; x <= maxX; x++) { stack.Push(new GridCell(x, minZ)); stack.Push(new GridCell(x, maxZ)); }
        for (int z = minZ; z <= maxZ; z++) { stack.Push(new GridCell(minX, z)); stack.Push(new GridCell(maxX, z)); }
        while (stack.Count > 0)
        {
            var c = stack.Pop();
            if (!outside.Add(c)) continue;
            foreach (var (n, edge) in Neighbors(c))
            {
                if (n.X < minX || n.X > maxX || n.Z < minZ || n.Z > maxZ || edges.Contains(edge)) continue;
                if (!outside.Contains(n)) stack.Push(n);
            }
        }
        for (int z = minZ; z <= maxZ; z++)
        for (int x = minX; x <= maxX; x++)
        {
            var c = new GridCell(x, z);
            if (!outside.Contains(c)) result.Add(c);
        }
        return result;
    }

    // ---------- Räume ----------

    /// <summary>
    /// Räume finden: von jeder überdachten Bauzelle aus über Kanten ohne Wand ausbreiten. Erreicht die Suche
    /// eine Bauzelle ohne Decke, ist es kein Raum. Türen schließen den Raum wie Wände. Mit <paramref name="withPlans"/>
    /// zählen auch geplante Wände, Türen und Decken: so zeigt die Ansicht das künftige Dach eines erkannten Raums.
    /// </summary>
    public List<Room> FindRooms(bool withPlans = false)
    {
        bool HasRoof(GridCell c) => Roofs.ContainsKey(c) || withPlans && Plans.ContainsKey(PartKey.OfCell(PartKind.Roof, c));
        bool HasWall(GridEdge e) => Walls.ContainsKey(e) || Doors.ContainsKey(e)
            || withPlans && (Plans.ContainsKey(PartKey.OfEdge(PartKind.Wall, e)) || Plans.ContainsKey(PartKey.OfEdge(PartKind.Door, e)));
        var starts = withPlans ? Roofs.Keys.Union(Plans.Keys.Where(k => k.Kind == PartKind.Roof).Select(k => k.Cell)) : Roofs.Keys;
        var rooms = new List<Room>();
        var seen = new HashSet<GridCell>();
        var stack = new Stack<GridCell>();
        foreach (var start in starts.OrderBy(c => c.Z).ThenBy(c => c.X))
        {
            if (!seen.Add(start)) continue;
            var cells = new List<GridCell>();
            bool closed = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                cells.Add(c);
                foreach (var (n, edge) in Neighbors(c))
                {
                    if (HasWall(edge)) continue;
                    if (!HasRoof(n)) { closed = false; continue; }
                    if (seen.Add(n)) stack.Push(n);
                }
            }
            if (closed) rooms.Add(new Room(cells));
        }
        return rooms;
    }

    private static IEnumerable<(GridCell Cell, GridEdge Edge)> Neighbors(GridCell c)
    {
        yield return (new GridCell(c.X, c.Z - 1), new GridEdge(c.X, c.Z, true));
        yield return (new GridCell(c.X, c.Z + 1), new GridEdge(c.X, c.Z + 1, true));
        yield return (new GridCell(c.X - 1, c.Z), new GridEdge(c.X, c.Z, false));
        yield return (new GridCell(c.X + 1, c.Z), new GridEdge(c.X + 1, c.Z, false));
    }
}
