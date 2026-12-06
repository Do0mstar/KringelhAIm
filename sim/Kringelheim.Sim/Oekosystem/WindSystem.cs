using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Physikalische Faustregeln für den bodennahen Wind (ADR 0011). Reine Funktionen, damit Tests die Werte prüfen können.
/// </summary>
public static class WindProfile
{
    /// <summary>Wind in 10 m Höhe über offenem Gras bei <c>WindStrength = 1</c> (m/s).</summary>
    public const float StormSpeed = 25f;
    /// <summary>Bezugshöhe des Felderwinds (m): Pflanzen, Förmlinge, Penman-Verdunstung.</summary>
    public const float GroundHeight = 2f;
    /// <summary>Höhe, ab der der Wind vom Untergrund unabhängig ist (m).</summary>
    public const float BlendingHeight = 60f;
    /// <summary>Rauigkeit offener Wiese (m), Bezug für <see cref="StormSpeed"/>.</summary>
    public const float GrassRoughness = 0.03f;
    public const float WaterRoughness = 0.0002f;
    public const float BareRoughness = 0.005f;
    public const float VillageRoughness = 0.5f;
    /// <summary>Faktor unter Baumkronen: dort gilt das Log-Profil nicht mehr.</summary>
    public const float UnderCanopy = 0.2f;
    /// <summary>Ab dieser Wuchshöhe (m) steht man in 2 m Höhe unter den Kronen.</summary>
    public const float CanopyThreshold = 2.5f;
    /// <summary>Windschatten reicht bis etwa so viele Hindernishöhen ins Lee.</summary>
    public const float ShelterReach = 15f;
    public const float FieldWidth = 3f;   // m, siehe ADR 0010
    public const float LayerHeight = 1f;  // m
    public const float HouseHeight = 4f;  // m: ein Geschoss mit Dach
    public const float HouseDensity = 0.8f;
    public const float TerrainDensity = 0.6f;
    public const float CanopyDensity = 0.7f;
    /// <summary>Kleinere Hindernisse (m) werfen keinen Windschatten.</summary>
    public const float MinObstacle = 0.3f;
    public const int HillRadius = 4;      // Felder
    public const float HillGain = 1.5f;

    private static readonly float Reference = MathF.Log(10f / GrassRoughness) / MathF.Log(BlendingHeight / GrassRoughness);

    /// <summary>
    /// Log-Profil: Wind in 2 m Höhe über einem Untergrund mit Rauigkeit <paramref name="z0"/>, relativ zum Wind in 10 m
    /// über offenem Gras. Über beiden Untergründen weht in <see cref="BlendingHeight"/> derselbe Wind.
    /// </summary>
    public static float RoughnessFactor(float z0)
    {
        z0 = Math.Clamp(z0, 1e-5f, GroundHeight * 0.5f);
        return MathF.Log(GroundHeight / z0) / MathF.Log(BlendingHeight / z0) / Reference;
    }

    /// <summary>
    /// Minderung im Windschatten, mal Dichte des Hindernisses. <paramref name="depth"/>: Tiefe des Bodens unter der
    /// Schattenlinie (m); <paramref name="fallen"/>: wie weit die Linie seit dem Hindernis schon gefallen ist (m).
    /// Auf ebenem Boden ist depth + fallen die Hindernishöhe H, der Anteil also 1 − x/(15 H).
    /// </summary>
    public static float ShelterReduction(float depth, float fallen, float density) =>
        depth <= 0 ? 0f : density * Math.Clamp(depth / (depth + fallen), 0f, 1f);

    /// <summary>Kuppen beschleunigen, Senken bremsen (nach Jackson und Hunt, vereinfacht).</summary>
    public static float HillFactor(float heightAboveSurroundings) =>
        Math.Clamp(1f + HillGain * heightAboveSurroundings / (HillRadius * FieldWidth), 0.7f, 1.5f);

    /// <summary>Tagesgang am Boden: nachts stabil geschichtet und ruhig, mittags durchmischt (Tageszeit 0..1, 0 = Mitternacht).</summary>
    public static float Diurnal(float timeOfDay) => 0.95f - 0.15f * MathF.Cos(2f * MathF.PI * timeOfDay);
}

/// <summary>
/// Wind je Feld (ADR 0011): globaler Wetterwind × Rauigkeit × Windschatten × Kuppe × Tagesgang, in m/s in 2 m Höhe.
/// Alles Teure hängt nur an Gelände, Bewuchs und Häusern und wird für 12 Richtungen vorab gerechnet: bei
/// Änderungen an Gelände oder Häusern sofort, sonst einmal am Tag. Stündlich werden nur zwei Tabellen gemischt.
/// </summary>
public sealed class WindSystem : ISimSystem
{
    public const int Sectors = 12;

    private float[][]? _tables;       // je Richtung: Rauigkeit × Kuppe × (1 − Schatten)
    private int[][]? _order;          // je Richtung: Felder von Luv nach Lee
    private float[]? _rough, _hill, _ground, _obstacle, _density, _shadow, _shadowD, _shadowP, _shelter;
    private int _terrainVersion = -1, _buildingVersion = -1, _hillVersion = -1;
    /// <summary>Wie oft die Richtungstabellen neu gebaut wurden (Leistung, Tests).</summary>
    public int Rebuilds { get; private set; }
    private bool _dirty = true;

    /// <summary>Tabelle einer Richtung (Faktor auf den Wetterwind in 10 m über Gras), für Tests und Ansichten.</summary>
    public float[] Table(World world, int sector)
    {
        EnsureTables(world);
        return _tables![sector];
    }

    public void Tick(World world)
    {
        bool rebuilt = EnsureTables(world, world.Date.IsNewDay);
        int hour = Math.Max(1, world.Calendar.TicksPerDay / 24);
        if (!rebuilt && world.Tick % hour != 0) return;
        Update(world);
    }

    /// <summary>Mischt die zwei nächsten Richtungstabellen mit Stärke und Tageszeit zum Wind je Feld (und zum Anteil für die Darstellung).</summary>
    public void Update(World world)
    {
        EnsureTables(world);
        var w = world.Ecology.Weather;
        float u10 = WindProfile.StormSpeed * w.WindStrength * WindProfile.Diurnal(world.Calendar.TimeOfDay(world.Tick));
        float sector = Wrap(w.WindDirection) / (2f * MathF.PI) * Sectors;
        int k0 = (int)sector % Sectors, k1 = (k0 + 1) % Sectors;
        float t = sector - MathF.Floor(sector);
        var a = _tables![k0];
        var b = _tables[k1];
        var wind = world.Ecology.Wind;
        var exposure = world.Ecology.WindExposure;
        float meadow = 1f / WindProfile.RoughnessFactor(WindProfile.GrassRoughness);
        for (int i = 0; i < wind.Length; i++)
        {
            float f = a[i] + (b[i] - a[i]) * t;
            wind[i] = u10 * f;
            exposure[i] = f * meadow;
        }
    }

    private static float Wrap(float angle)
    {
        float full = 2f * MathF.PI;
        angle %= full;
        return angle < 0 ? angle + full : angle;
    }

    /// <summary>Baut die Tabellen neu, wenn sich Gelände oder Häuser geändert haben oder <paramref name="force"/> gilt.</summary>
    private bool EnsureTables(World world, bool force = false)
    {
        var t = world.Terrain;
        if (!_dirty && !force && t.Version == _terrainVersion && world.Building.Version == _buildingVersion) return false;
        _dirty = false;
        _terrainVersion = t.Version;
        _buildingVersion = world.Building.Version;
        Rebuild(world);
        return true;
    }

    private void Rebuild(World world)
    {
        var t = world.Terrain;
        int n = t.FieldCount;
        if (_tables == null)
        {
            _tables = new float[Sectors][];
            for (int k = 0; k < Sectors; k++) _tables[k] = new float[n];
            _rough = new float[n]; _hill = new float[n]; _ground = new float[n]; _obstacle = new float[n]; _density = new float[n];
            _shadow = new float[n]; _shadowD = new float[n]; _shadowP = new float[n]; _shelter = new float[n];
            _order = BuildOrders(t);
        }
        Rebuilds++;
        Surface(world);
        if (_hillVersion != t.Version) { _hillVersion = t.Version; Hills(t); } // hängt nur am Gelände
        for (int k = 0; k < Sectors; k++)
        {
            Shelter(t, k);
            var table = _tables[k];
            for (int i = 0; i < n; i++) table[i] = _rough![i] * _hill![i] * (1f - _shelter![i]);
        }
    }

    /// <summary>Je Feld: Bodenhöhe, Rauigkeit, Hindernishöhe und -dichte aus Gelände, Bewuchs und Häusern.</summary>
    private void Surface(World world)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        var occupied = world.Building.Occupied;
        for (int i = 0; i < t.FieldCount; i++)
        {
            _ground![i] = t.Layers[i] * WindProfile.LayerHeight;
            if (t.Layers[i] <= TerrainGrid.WaterLayer || eco.WaterDepth[i] > EcologyState.FloodDepth)
            {
                _rough![i] = WindProfile.RoughnessFactor(WindProfile.WaterRoughness);
                _obstacle![i] = 0; _density![i] = 0;
                continue;
            }

            float groundCover = 0, groundH = 0, cover = 0, canopyH = 0;
            foreach (var p in eco.Plants)
            {
                float d = p.Density[i];
                if (d <= 0) continue;
                if (p.Species.Stratum == Stratum.Canopy) { cover += d; canopyH += d * p.Species.Height; }
                else { groundCover += d; groundH += d * p.Species.Height; }
            }
            if (groundCover > 1f) groundH /= groundCover; // Mittel der Wuchshöhe, wenn die Arten den Boden teilen
            if (cover > 0) canopyH /= cover;
            cover = Math.Min(1f, cover);

            float fGround = WindProfile.RoughnessFactor(Math.Max(WindProfile.BareRoughness, 0.1f * groundH));
            float fCanopy = canopyH > WindProfile.CanopyThreshold
                ? WindProfile.UnderCanopy
                : WindProfile.RoughnessFactor(Math.Max(WindProfile.BareRoughness, 0.1f * Math.Max(canopyH, groundH)));
            _rough![i] = fGround + (fCanopy - fGround) * cover;
            _obstacle![i] = cover > 0.05f ? canopyH : 0f;
            _density![i] = WindProfile.CanopyDensity * cover;

            if (occupied[i])
            {
                _rough[i] = Math.Min(_rough[i], WindProfile.RoughnessFactor(WindProfile.VillageRoughness));
                if (WindProfile.HouseHeight >= _obstacle[i]) { _obstacle[i] = WindProfile.HouseHeight; _density[i] = WindProfile.HouseDensity; }
            }
        }
    }

    /// <summary>Kuppenfaktor aus der Höhe über dem Mittel der Umgebung.</summary>
    private void Hills(TerrainGrid t)
    {
        var offsets = HexCoord.SpiralOffsets(WindProfile.HillRadius);
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer) { _hill![i] = 1f; continue; }
            var c = t.CoordOf(i);
            float sum = 0; int count = 0;
            foreach (var (o, _) in offsets)
            {
                var (col, row) = (c + o).ToOffset();
                if (!t.InBounds(col, row)) continue;
                sum += _ground![row * t.Width + col];
                count++;
            }
            _hill![i] = WindProfile.HillFactor(_ground![i] - sum / count);
        }
    }

    /// <summary>
    /// Windschatten für eine Richtung: Von Luv nach Lee übernimmt jedes Feld die Schattenlinie seines Luv-Nachbarn
    /// (abfallend 1:15). Ragt das Feld selbst darüber, wirft es eine neue Linie mit seiner Höhe über dem Lee-Boden.
    /// </summary>
    private void Shelter(TerrainGrid t, int k)
    {
        var nb = t.NeighborIndices;
        // Richtung d zeigt in der Ebene auf 60°·d (Y nach Süden); der Wind weht nach 30°·k und kommt also von gegenüber.
        bool aligned = k % 2 == 0;
        int upA = aligned ? (k / 2 + 3) % 6 : ((k - 1) / 2 + 3) % 6;
        int upB = aligned ? upA : ((k + 1) / 2 + 3) % 6;
        int downA = (upA + 3) % 6, downB = (upB + 3) % 6;
        float step = (aligned ? 1f : 0.8660254f) * WindProfile.FieldWidth;
        float fall = step / WindProfile.ShelterReach;

        foreach (int i in _order![k])
        {
            // Schattenlinie aus Luv (Mittel der zwei Luv-Nachbarn bei schräger Richtung)
            float line = float.NegativeInfinity, fallen = 0, p = 0;
            int a = nb[i * 6 + upA], b = nb[i * 6 + upB];
            if (a >= 0 && b >= 0 && a != b)
            {
                line = 0.5f * (_shadow![a] + _shadow[b]) - fall;
                fallen = 0.5f * (_shadowD![a] + _shadowD[b]) + fall;
                p = 0.5f * (_shadowP![a] + _shadowP[b]);
            }
            else if (a >= 0 || b >= 0)
            {
                int u = a >= 0 ? a : b;
                line = _shadow![u] - fall; fallen = _shadowD![u] + fall; p = _shadowP![u];
            }

            float ground = _ground![i];
            _shelter![i] = WindProfile.ShelterReduction(line - ground, fallen, p);

            float top = ground + _obstacle![i];
            if (top >= line)
            {
                // neue Linie ab der eigenen Oberkante; Höhe über dem tieferen Lee-Nachbarn (Geländekante) plus Hindernis
                int da = nb[i * 6 + downA], db = nb[i * 6 + downB];
                float lee = ground;
                if (da >= 0) lee = Math.Min(lee, _ground[da]);
                if (db >= 0) lee = Math.Min(lee, _ground[db]);
                float drop = ground - lee, height = drop + _obstacle[i];
                _shadow![i] = top;
                _shadowD![i] = 0f;
                _shadowP![i] = height >= WindProfile.MinObstacle ? (drop * WindProfile.TerrainDensity + _obstacle[i] * _density![i]) / height : 0f;
            }
            else
            {
                _shadow![i] = line; _shadowD![i] = fallen; _shadowP![i] = p;
            }
        }
    }

    /// <summary>Je Richtung die Felder nach ihrer Lage entlang des Winds; Luv-Nachbarn kommen immer vorher.</summary>
    private static int[][] BuildOrders(TerrainGrid t)
    {
        var orders = new int[Sectors][];
        var proj = new float[t.FieldCount];
        for (int k = 0; k < Sectors; k++)
        {
            float ang = k * 2f * MathF.PI / Sectors;
            float dx = MathF.Cos(ang), dy = MathF.Sin(ang);
            for (int i = 0; i < t.FieldCount; i++) { var (x, y) = t.CoordOf(i).Center(); proj[i] = x * dx + y * dy; }
            var order = Enumerable.Range(0, t.FieldCount).ToArray();
            Array.Sort((float[])proj.Clone(), order);
            orders[k] = order;
        }
        return orders;
    }
}
