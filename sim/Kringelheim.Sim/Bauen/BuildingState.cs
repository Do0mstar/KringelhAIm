using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>Alle Bauplätze der Welt, ihre Baupläne und welche Felder sie belegen oder versperren.</summary>
public sealed class BuildingState
{
    private readonly TerrainGrid _t;

    public BuildingState(TerrainGrid terrain)
    {
        _t = terrain;
        _occupied = new bool[terrain.FieldCount];
        _blocked = new bool[terrain.FieldCount];
        _crossing = new byte[terrain.FieldCount * 6];
    }

    public List<BuildSite> Sites { get; } = new();
    public int Version { get; private set; }
    public const int MaxUrgency = 3;
    /// <summary>So viele Schichten darf das Gelände unter einem Bauteil höchstens vom Bauplatz abweichen.</summary>
    public const int MaxLevelling = 3;
    /// <summary>Abstand zwischen Bauplätzen in Bauzellen (ADR 0010, Nachtrag).</summary>
    public const int SiteSpacing = 1;

    private int _nextSiteId = 1, _nextPlanId = 1;
    private readonly Dictionary<int, BuildPlan> _plans = new();

    /// <summary>Alle offenen Baupläne.</summary>
    public IReadOnlyCollection<BuildPlan> Plans => _plans.Values;
    public BuildPlan? Plan(int id) => _plans.GetValueOrDefault(id);

    // ---------- Bauplätze ----------

    /// <summary>Neuer, noch leerer Bauplatz; seine Schicht ist die des Feldes unter dem Ursprung.</summary>
    public BuildSite? CreateSite(float originX, float originY, float angle, int? layerOverride = null)
    {
        var (col, row) = HexCoord.FromPoint(originX, originY).ToOffset();
        if (!_t.InBounds(col, row)) return null;
        int layer = layerOverride ?? _t.Layers[row * _t.Width + col];
        if (layer <= TerrainGrid.WaterLayer) return null;
        var site = new BuildSite(_nextSiteId++, originX, originY, angle, layer);
        Sites.Add(site);
        Version++;
        return site;
    }

    /// <summary>Bauplatz, zu dem ein Punkt gehört: auf ihm oder höchstens eine Bauzelle daneben.</summary>
    public BuildSite? SiteAt(float px, float py) =>
        Sites.FirstOrDefault(s => s.Near(s.CellAt(px, py), 1));

    /// <summary>Leere Bauplätze verschwinden wieder.</summary>
    private void DropIfEmpty(BuildSite s)
    {
        if (s.Footprint.Count > 0) return;
        Sites.Remove(s);
        Version++;
    }

    /// <summary>Kommt ein Bauteil anderen Bauplätzen zu nahe? Zwischen zwei Bauplätzen bleibt eine Bauzelle frei.</summary>
    public bool TooCloseToOthers(BuildSite site, PartKey k)
    {
        var cells = k.OnEdge ? new[] { k.Edge.Cells.A, k.Edge.Cells.B } : new[] { k.Cell };
        foreach (var other in Sites)
        {
            if (other == site) continue;
            foreach (var c in cells)
            for (int dz = -SiteSpacing; dz <= SiteSpacing; dz++)
            for (int dx = -SiteSpacing; dx <= SiteSpacing; dx++)
            for (int p = 0; p < 5; p++)
            {
                float u = c.X + dx + (p == 4 ? 0.5f : p & 1), v = c.Z + dz + (p == 4 ? 0.5f : p >> 1);
                var (px, py) = site.ToPlane(u, v);
                if (other.Footprint.Contains(other.CellAt(px, py))) return true;
            }
        }
        return false;
    }

    // ---------- Baupläne ----------

    /// <summary>
    /// Plant ein Bauteil. Abgelehnt wird es, wenn das Material es nicht erlaubt, es schon steht, es Unbekanntes,
    /// Wasser, ein Lager oder einen Acker berührt, das Gelände zu weit abweicht oder es einem anderen Bauplatz zu nahe kommt.
    /// Eine Tür ersetzt eine geplante Wand auf derselben Kante und umgekehrt.
    /// </summary>
    public BuildPlan? PlanPart(World world, BuildSite site, PartKey k, BuildMaterial material, int urgency = 2)
    {
        if (!material.Allows(k.Kind) || site.IsBuilt(k)) return null;
        var v = world.Village;
        foreach (int i in site.FieldsUnder(_t, k))
        {
            if (i < 0 || _t.Layers[i] <= TerrainGrid.WaterLayer || !v.IsKnown(i)) return null;
            if (v.Storage[i] || v.Farms.ContainsKey(i)) return null;
            if (Math.Abs(_t.Layers[i] - site.Layer) > MaxLevelling) return null;
        }
        if (TooCloseToOthers(site, k)) return null;

        // was schon auf dem Platz geplant ist, wird ersetzt
        var slot = k.Slot;
        var replaced = site.Plans.Values.Where(p => p.Key.Slot == slot).ToList();
        foreach (var old in replaced) RemovePlan(old, keepSite: true);

        var plan = new BuildPlan(_nextPlanId++, site, k, material, Math.Clamp(urgency, 1, MaxUrgency));
        site.Plans[k] = plan;
        _plans[plan.Id] = plan;
        site.Changed();
        Version++;
        return plan;
    }

    /// <summary>
    /// Wand von Punkt A nach Punkt B planen. Liegt A an einem Bauplatz, folgt die Wand dessen Raster; sonst entsteht ein
    /// neuer Bauplatz, dessen Drehung die Wand festlegt (auf 15° gerundet). Gibt die geplanten Bauteile zurück.
    /// </summary>
    public List<BuildPlan> PlanWall(World world, (float X, float Y) a, (float X, float Y) b, BuildMaterial material, int urgency = 2, PartKind kind = PartKind.Wall)
    {
        var result = new List<BuildPlan>();
        var site = SiteAt(a.X, a.Y);
        bool created = false;
        if (site == null)
        {
            float angle = MathF.Atan2(b.Y - a.Y, b.X - a.X);
            const float step = MathF.PI / 12f;
            angle = MathF.Round(angle / step) * step;
            site = CreateSite(a.X, a.Y, angle);
            if (site == null) return result;
            created = true;
        }
        var (u0, v0) = site.ToGrid(a.X, a.Y);
        var (u1, v1) = site.ToGrid(b.X, b.Y);
        int x0 = (int)MathF.Round(u0), z0 = (int)MathF.Round(v0), x1 = (int)MathF.Round(u1), z1 = (int)MathF.Round(v1);
        if (Math.Abs(x1 - x0) >= Math.Abs(z1 - z0))
        {
            if (x1 == x0) x1 = x0 + 1; // ein Klick: eine Wand
            for (int x = Math.Min(x0, x1); x < Math.Max(x0, x1); x++)
                if (PlanPart(world, site, new PartKey(kind, x, z0, true), material, urgency) is { } p) result.Add(p);
        }
        else
            for (int z = Math.Min(z0, z1); z < Math.Max(z0, z1); z++)
                if (PlanPart(world, site, new PartKey(kind, x0, z, false), material, urgency) is { } p) result.Add(p);
        if (created) DropIfEmpty(site);
        return result;
    }

    /// <summary>Böden oder Decken im Rechteck zwischen zwei Punkten planen; nur auf einem bestehenden Bauplatz.</summary>
    public List<BuildPlan> PlanCells(World world, (float X, float Y) a, (float X, float Y) b, PartKind kind, BuildMaterial material, int urgency = 2)
    {
        var result = new List<BuildPlan>();
        var site = SiteAt(a.X, a.Y);
        if (site == null) return result;
        var ca = site.CellAt(a.X, a.Y);
        var cb = site.CellAt(b.X, b.Y);
        for (int z = Math.Min(ca.Z, cb.Z); z <= Math.Max(ca.Z, cb.Z); z++)
        for (int x = Math.Min(ca.X, cb.X); x <= Math.Max(ca.X, cb.X); x++)
            if (PlanPart(world, site, new PartKey(kind, x, z), material, urgency) is { } p) result.Add(p);
        return result;
    }

    /// <summary>Nächstes Bauteil (gebaut oder geplant) einer Art an einem Punkt: Kante oder Bauzelle.</summary>
    public (BuildSite Site, PartKey Key)? PartAt(float px, float py, PartKind kind)
    {
        var site = SiteAt(px, py);
        if (site == null) return null;
        var (u, v) = site.ToGrid(px, py);
        if (kind is PartKind.Floor or PartKind.Roof) return (site, new PartKey(kind, (int)MathF.Floor(u), (int)MathF.Floor(v)));
        // nächste Kante
        int x = (int)MathF.Floor(u), z = (int)MathF.Floor(v);
        float fu = u - x, fv = v - z;
        var cands = new[]
        {
            (d: fv, e: new GridEdge(x, z, true)), (d: 1 - fv, e: new GridEdge(x, z + 1, true)),
            (d: fu, e: new GridEdge(x, z, false)), (d: 1 - fu, e: new GridEdge(x + 1, z, false)),
        };
        var best = cands.OrderBy(c => c.d).First().e;
        return (site, PartKey.OfEdge(kind, best));
    }

    public void RemovePlan(BuildPlan plan) => RemovePlan(plan, keepSite: false);

    private void RemovePlan(BuildPlan plan, bool keepSite)
    {
        if (!_plans.Remove(plan.Id)) return;
        plan.Site.Plans.Remove(plan.Key);
        plan.Site.Changed();
        Version++;
        if (!keepSite) DropIfEmpty(plan.Site);
    }

    /// <summary>Gebautes oder Geplantes an einer Stelle entfernen (Abriss liefert kein Material zurück).</summary>
    public bool Remove(BuildSite site, PartKey k)
    {
        bool done = false;
        foreach (var p in site.Plans.Values.Where(p => p.Key.Slot == k.Slot && (p.Key.Kind == k.Kind || k.OnEdge)).ToList()) { RemovePlan(p, true); done = true; }
        if (!done && k.OnEdge) done = site.Demolish(PartKey.OfEdge(PartKind.Wall, k.Edge)) | site.Demolish(PartKey.OfEdge(PartKind.Door, k.Edge));
        else if (!done) done = site.Demolish(k);
        if (done) { Version++; DropIfEmpty(site); }
        return done;
    }

    public void CycleUrgency(BuildPlan plan)
    {
        plan.Urgency = plan.Urgency % MaxUrgency + 1;
        plan.Site.Touch();
        Version++;
    }

    /// <summary>Ein Bauplan ist fertig: das Bauteil steht.</summary>
    internal void Complete(BuildPlan plan)
    {
        _plans.Remove(plan.Id);
        plan.Site.Build(plan.Key, plan.Material.Id);
        Version++;
    }

    // ---------- Belegung, Sperren, Durchgänge ----------

    private bool[] _occupied, _blocked;
    private byte[] _crossing;
    private long _key = -1;

    /// <summary>Felder unter gebauten Bauteilen: dort wachsen keine Gehölze.</summary>
    public bool[] Occupied { get { Refresh(); return _occupied; } }

    /// <summary>
    /// Feld, das ein Haus belegt: liegt die Feldmitte oder ein Punkt nahe der Mitte auf einer Bauzelle mit Boden,
    /// kann kein Tier hinein. Förmlinge dürfen hinein (durch Türen).
    /// </summary>
    public bool IsBlocked(TerrainGrid t, int field)
    {
        Refresh();
        return _blocked[field];
    }

    /// <summary>Durchgang zwischen einem Feld und seinem Nachbarn in Richtung d: 0 frei, 1 Wand dazwischen, 3 Wand mit Tür daneben.</summary>
    public byte Crossing(int field, int dir)
    {
        Refresh();
        return _crossing[field * 6 + dir];
    }

    public const byte WallBit = 1, DoorBit = 2;
    /// <summary>So nah an einer Tür darf ein Weg eine Wand kreuzen: der Förmling nimmt die Tür.</summary>
    public const float DoorReach = 0.6f;

    private void Refresh()
    {
        long key = Sites.Count;
        foreach (var s in Sites) key = key * 31 + s.Id * 7 + s.Version;
        if (key == _key) return;
        _key = key;
        Array.Clear(_occupied);
        Array.Clear(_blocked);
        Array.Clear(_crossing);
        const float r = 0.3f; // Probepunkte um die Feldmitte: ein Tier dort stünde sonst halb in der Wand
        var nb = _t.NeighborIndices;
        foreach (var s in Sites)
        {
            var built = new HashSet<int>();
            foreach (var c in s.Floors.Keys.Concat(s.Roofs.Keys)) built.UnionWith(s.FieldsUnder(_t, c));
            foreach (var e in s.Walls.Keys.Concat(s.Doors.Keys)) built.UnionWith(s.FieldsUnder(_t, PartKey.OfEdge(PartKind.Wall, e)));
            foreach (int i in built)
            {
                if (i < 0) continue;
                _occupied[i] = true;
                var (cx, cy) = _t.CoordOf(i).Center();
                for (int k = -1; k < 6 && !_blocked[i]; k++)
                {
                    float a = k * MathF.PI / 3f;
                    float px = k < 0 ? cx : cx + r * MathF.Cos(a), py = k < 0 ? cy : cy + r * MathF.Sin(a);
                    if (s.Floors.ContainsKey(s.CellAt(px, py))) _blocked[i] = true;
                }
            }

            // Wege zwischen Feldmitten, die eine Wand oder Tür schneiden
            var doors = s.Doors.Keys.Select(e => { var (u0, v0, u1, v1) = e.Ends; return s.ToPlane((u0 + u1) / 2, (v0 + v1) / 2); }).ToList();
            foreach (var (e, isDoor) in s.Walls.Keys.Select(e => (e, false)).Concat(s.Doors.Keys.Select(e => (e, true))))
            {
                var (u0, v0, u1, v1) = e.Ends;
                var p0 = s.ToPlane(u0, v0);
                var p1 = s.ToPlane(u1, v1);
                var near = new HashSet<int>();
                foreach (int i in s.FieldsUnder(_t, PartKey.OfEdge(PartKind.Wall, e)))
                {
                    if (i < 0) continue;
                    near.Add(i);
                    for (int d = 0; d < 6; d++) if (nb[i * 6 + d] >= 0) near.Add(nb[i * 6 + d]);
                }
                foreach (int i in near)
                {
                    var a = _t.CoordOf(i).Center();
                    for (int d = 0; d < 6; d++)
                    {
                        int j = nb[i * 6 + d];
                        if (j < 0) continue;
                        var b = _t.CoordOf(j).Center();
                        if (!Intersect(a, b, p0, p1, out var hit)) continue;
                        byte bit = isDoor ? (byte)(WallBit | DoorBit) : WallBit;
                        if (!isDoor && doors.Any(dp => Dist(dp, hit) <= DoorReach)) bit |= DoorBit;
                        _crossing[i * 6 + d] |= bit;
                        for (int k = 0; k < 6; k++) if (nb[j * 6 + k] == i) _crossing[j * 6 + k] |= bit;
                    }
                }
            }
        }
    }

    private static float Dist((float X, float Y) a, (float X, float Y) b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static bool Intersect((float X, float Y) a, (float X, float Y) b, (float X, float Y) c, (float X, float Y) d, out (float X, float Y) hit)
    {
        hit = default;
        float rx = b.X - a.X, ry = b.Y - a.Y, sx = d.X - c.X, sy = d.Y - c.Y;
        float den = rx * sy - ry * sx;
        if (MathF.Abs(den) < 1e-6f) return false;
        float t = ((c.X - a.X) * sy - (c.Y - a.Y) * sx) / den;
        float u = ((c.X - a.X) * ry - (c.Y - a.Y) * rx) / den;
        if (t < 0 || t > 1 || u < 0 || u > 1) return false;
        hit = (a.X + t * rx, a.Y + t * ry);
        return true;
    }

    /// <summary>Einebnen um eine Schicht in Richtung des Bauplatzes; Wasser darauf läuft ab.</summary>
    public static void LevelStep(World world, int field, int layer)
    {
        var t = world.Terrain;
        int diff = layer - t.Layers[field];
        if (diff != 0) t.ChangeLayer(field, Math.Sign(diff));
        world.Ecology.WaterDepth[field] = 0f;
    }

    /// <summary>Einebnen: alle Felder auf eine Schicht bringen (sofort, für Probehäuser).</summary>
    public static void Level(World world, IEnumerable<int> fields, int layer)
    {
        var t = world.Terrain;
        foreach (int i in fields)
        {
            if (i < 0) continue;
            if (t.Layers[i] != layer) t.ChangeLayer(i, layer - t.Layers[i]);
            world.Ecology.WaterDepth[i] = 0f;
        }
    }
}
