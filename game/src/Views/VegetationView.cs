using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt Gehölze einzeln: je Feld bis zu drei Bäume oder Büsche pro Art, Anzahl und Größe nach Dichte.
/// Aktualisiert einmal am Tag.
/// Leistung: Die Welt ist in Kacheln zu <see cref="Tile"/>×<see cref="Tile"/> Feldern geteilt, je Kachel, Art und
/// Bauteil (Stamm, Krone) eine MultiMesh. So schneidet Godot Kacheln außerhalb des Bilds (und der Schattenkarte) weg,
/// und jede MultiMesh enthält nur die Bäume, die gerade stehen (früher liefen auch ausgeblendete Plätze durch die GPU).
/// Die Instanzdaten werden als ein Block (<see cref="MultiMesh.Buffer"/>) geschrieben statt Baum für Baum.
/// </summary>
public partial class VegetationView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";

    private const int Slots = 3;
    /// <summary>Kantenlänge einer Kachel in Feldern.</summary>
    private const int Tile = 16;
    // Floats je Instanz im MultiMesh-Puffer: Transform (12), Farbe (4, nur Krone), eigene Daten (4)
    private const int TrunkStride = 16, CrownStride = 20;

    private sealed class Chunk
    {
        public required int[] Fields;
        public required MultiMesh Trunk, Crown;
        public required float[] TrunkData, CrownData;
    }

    private sealed class Layer
    {
        public required PlantPopulation Pop;
        public required Vector3[] Pos;
        public Color? ModelAvg;
        public readonly List<Chunk> Chunks = new();
    }

    private SimulationHost _host = null!;
    private TerrainGrid _t = null!;
    private readonly List<Layer> _layers = new();
    private long _lastRefreshTick = -1000;
    [Export] public int RefreshTicks { get; set; } = 100;

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _t = _host.Sim.World.Terrain;
        Position = GetNode<Node3D>(TerrainPath).Position;
        // für Bildprüfungen von Häusern: "-- --ohne-baeume" blendet die Bäume aus
        if (Switches.Has("--ohne-baeume")) Visible = false;

        int speciesIndex = 0;
        foreach (var pop in _host.Sim.World.Ecology.Plants)
        {
            speciesIndex++;
            if (pop.Species.Stratum != Stratum.Canopy) continue;
            var shape = pop.Species.Look?.Shape ?? "Round";
            // Laub- und Nadelbaum als fertige CC0-Modelle, aufgeteilt in Holz (Stamm) und Rest (Krone)
            var model = ModelShape(shape);
            var (trunkMesh, crownMesh) = model ?? BuildShape(shape);
            bool modelled = model != null;

            var pos = new Vector3[_t.FieldCount * Slots];
            for (int i = 0; i < _t.FieldCount; i++)
            {
                var c = HexMetrics.Center(_t, i, _t.Layers[i]);
                for (int s = 0; s < Slots; s++)
                {
                    // feste Pseudo-Zufallsposition je Feld, Slot und Art
                    uint h = (uint)(i * 73856093 ^ s * 19349663 ^ speciesIndex * 83492791);
                    h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                    float a = (h & 0xffff) / 65535f * Mathf.Tau, r = ((h >> 16) & 0xff) / 255f * 0.32f;
                    pos[i * Slots + s] = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                }
            }

            // Das Wiegen wächst mit dem Quadrat der Höhe: hohe Bäume brauchen einen kleineren Faktor
            float sw = shape == "Bush" ? 1f : 0.22f;
            // Modelle werden auf die Farben des Spiels umgefärbt (Stamm: Palette, Krone: Farbe der Art), ihre
            // Schattierung zwischen den Flächen bleibt erhalten
            var trunkMat = modelled
                ? Cutaway.Material(ModelLibrary.Tint(Palette.Trunk, ModelLibrary.AverageColor(trunkMesh)), vertexColor: true, roughness: 0.95f, sway: 0.15f * sw, localWind: true)
                : Cutaway.Material(Palette.Trunk, roughness: 0.95f, sway: 0.15f * sw, localWind: true);
            var crownMat = Cutaway.Material(Colors.White, vertexColor: true, sway: 0.35f * sw, localWind: true);

            var layer = new Layer { Pop = pop, Pos = pos, ModelAvg = modelled ? ModelLibrary.AverageColor(crownMesh) : null };
            // Höhe einer Kachel: höchster Baum der Art (Grundform oder Modell) bei voller Größe plus Schwanken
            float treeTop = Mathf.Max(trunkMesh.GetAabb().End.Y, crownMesh.GetAabb().End.Y) * 1.3f + 0.5f;
            for (int row0 = 0; row0 < _t.Height; row0 += Tile)
            for (int col0 = 0; col0 < _t.Width; col0 += Tile)
            {
                var fields = new List<int>();
                float minY = float.MaxValue, maxY = float.MinValue;
                for (int row = row0; row < Mathf.Min(row0 + Tile, _t.Height); row++)
                for (int col = col0; col < Mathf.Min(col0 + Tile, _t.Width); col++)
                {
                    int i = row * _t.Width + col;
                    fields.Add(i);
                    minY = Mathf.Min(minY, _t.Layers[i] * HexMetrics.LayerStep);
                    maxY = Mathf.Max(maxY, _t.Layers[i] * HexMetrics.LayerStep);
                }
                // feste Grenzen je Kachel (Felder ± Baumkrone, Schichten können sich durch Erosion etwas ändern)
                var lo = HexMetrics.Center(_t, fields[0], 0);
                var hi = HexMetrics.Center(_t, fields[^1], 0);
                var box = new Aabb(new Vector3(lo.X - 2, minY - 2, lo.Z - 2),
                    new Vector3(hi.X - lo.X + 4, maxY - minY + treeTop + 4, hi.Z - lo.Z + 4));
                int capacity = fields.Count * Slots;
                var chunk = new Chunk
                {
                    Fields = fields.ToArray(),
                    Trunk = NewMultiMesh(trunkMesh, false, capacity, box),
                    Crown = NewMultiMesh(crownMesh, true, capacity, box),
                    TrunkData = new float[capacity * TrunkStride],
                    CrownData = new float[capacity * CrownStride],
                };
                AddChild(new MultiMeshInstance3D { Multimesh = chunk.Trunk, MaterialOverride = trunkMat });
                AddChild(new MultiMeshInstance3D { Multimesh = chunk.Crown, MaterialOverride = crownMat });
                layer.Chunks.Add(chunk);
            }
            _layers.Add(layer);
        }
        Refresh();
    }

    private bool _shadowless;

    /// <summary>
    /// Baumodus mit Perspektive: Pflanzen werfen keine Schatten. Aus der Nähe füllt der Wald sonst jede Schattenstufe
    /// mehrfach (gemessen 24.12.2026: 138 statt 350 Bilder je Sekunde), zu sehen wären sie nur im Hintergrund.
    /// </summary>
    private void FitShadows()
    {
        bool off = GetViewport().GetCamera3D() is { Projection: Camera3D.ProjectionType.Perspective };
        if (off == _shadowless) return;
        _shadowless = off;
        foreach (var n in GetChildren())
            if (n is MultiMeshInstance3D m) m.CastShadow = off ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
    }

    public override void _Process(double delta)
    {
        FitShadows();
        if (_pending.Count == 0 && _host.Sim.World.Tick - _lastRefreshTick >= RefreshTicks) Refresh(all: false);
        // Kacheln über mehrere Bilder verteilt auffrischen: alle auf einmal kostete rund 16 ms (ein Ruckler)
        if (_pending.Count > 0) PerfProbe.Time(GetType().Name, () => FillSome(_chunksPerFrame));
    }

    private static MultiMesh NewMultiMesh(Mesh mesh, bool colors, int capacity, Aabb box) => new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        UseColors = colors,
        UseCustomData = true, // x: örtlicher Wind des Felds
        Mesh = mesh,
        InstanceCount = capacity,
        VisibleInstanceCount = 0,
        CustomAabb = box,
    };

    /// <summary>Schreibt eine Instanz in den Puffer: Transform zeilenweise (3×4), dann Farbe und eigene Daten.</summary>
    private static void Put(float[] data, int at, in Transform3D xf, Color? color, float gust)
    {
        var b = xf.Basis;
        data[at + 0] = b.X.X; data[at + 1] = b.Y.X; data[at + 2] = b.Z.X; data[at + 3] = xf.Origin.X;
        data[at + 4] = b.X.Y; data[at + 5] = b.Y.Y; data[at + 6] = b.Z.Y; data[at + 7] = xf.Origin.Y;
        data[at + 8] = b.X.Z; data[at + 9] = b.Y.Z; data[at + 10] = b.Z.Z; data[at + 11] = xf.Origin.Z;
        int k = at + 12;
        if (color is { } c) { data[k] = c.R; data[k + 1] = c.G; data[k + 2] = c.B; data[k + 3] = c.A; k += 4; }
        data[k] = gust; data[k + 1] = 0; data[k + 2] = 0; data[k + 3] = 0;
    }

    private readonly Queue<(Layer Layer, Chunk Chunk, Color Color, bool Bare)> _pending = new();
    private int _chunksPerFrame = 1;

    /// <summary>Plant alle Kacheln zum Auffrischen ein; <paramref name="all"/> rechnet sie sofort (beim Start).</summary>
    private void Refresh(bool all = true)
    {
        var w = _host.Sim.World;
        _lastRefreshTick = w.Tick;
        var season = w.Date.Season;
        _pending.Clear();
        foreach (var layer in _layers)
        {
            var look = layer.Pop.Species.Look;
            var baseCol = new Color(look?.Color ?? "#4c6f38");
            var col = season == Sim.Core.Season.Autumn && look?.AutumnColor is { } ac ? new Color(ac) : baseCol;
            // Modellkrone: Mittelfarbe auf die Farbe der Art (bzw. das Herbstlaub) bringen
            if (layer.ModelAvg is { } avg) col = ModelLibrary.Tint(col, avg);
            bool bare = season == Sim.Core.Season.Winter && look?.AutumnColor != null; // Laub fällt im Winter
            foreach (var chunk in layer.Chunks) _pending.Enqueue((layer, chunk, col, bare));
        }
        // in etwa zehn Bildern fertig, also weit vor der nächsten Runde
        _chunksPerFrame = Mathf.Max(1, Mathf.CeilToInt(_pending.Count / 10f));
        if (all) FillSome(int.MaxValue);
    }

    private void FillSome(int max)
    {
        var exposure = _host.Sim.World.Ecology.WindExposure;
        while (max-- > 0 && _pending.TryDequeue(out var job))
        {
            var (layer, chunk, col, bare) = job;
            var pop = layer.Pop;
            int n = 0;
            foreach (int i in chunk.Fields)
            {
                float d = pop.Density[i];
                if (d < 0.05f) continue;
                int count = Mathf.Clamp(Mathf.CeilToInt(d * Slots), 1, Slots);
                float scale = 0.55f + 0.6f * Mathf.Clamp(d, 0, 1);
                for (int s = 0; s < count; s++)
                {
                    int k = i * Slots + s;
                    float sv = scale * (0.85f + 0.1f * s);
                    var p = layer.Pos[k]; p.Y = _t.Layers[i] * HexMetrics.LayerStep; // Schicht kann sich durch Erosion ändern
                    var xf = new Transform3D(Basis.Identity.Scaled(new Vector3(sv, sv, sv)).Rotated(Vector3.Up, k * 1.7f), p);
                    Put(chunk.TrunkData, n * TrunkStride, xf, null, exposure[i]);
                    Put(chunk.CrownData, n * CrownStride, xf, col.Darkened(((k * 7) % 5) * 0.03f), exposure[i]);
                    n++;
                }
            }
            chunk.Trunk.Buffer = chunk.TrunkData;
            chunk.Trunk.VisibleInstanceCount = n;
            chunk.Crown.Buffer = chunk.CrownData;
            chunk.Crown.VisibleInstanceCount = bare ? 0 : n;
        }
    }

    /// <summary>
    /// Fertiges Baummodell, so hoch wie die bisherige Grundform (Laubbaum ca. 9 m, Nadelbaum ca. 12 m);
    /// null für Büsche oder wenn die Datei fehlt.
    /// </summary>
    private static (Mesh Trunk, Mesh Crown)? ModelShape(string shape)
    {
        var (path, height) = shape switch
        {
            "Round" => (ModelLibrary.LeafTree, 3.1f),
            "Cone" => (ModelLibrary.PineTree, 3.9f),
            _ => ("", 0f),
        };
        if (path == "") return null;
        var trunk = ModelLibrary.FitHeight(path, height, keep: ModelLibrary.IsWood, tag: "stamm");
        var crown = ModelLibrary.FitHeight(path, height, keep: m => !ModelLibrary.IsWood(m), tag: "krone");
        if (trunk == null || crown == null) return null;
        return (trunk, crown);
    }

    private static (Mesh Trunk, Mesh Crown) BuildShape(string shape)
    {
        // Bäume deutlich größer als ein Busch und hoch über den Förmlingen (etwa 1,3 m): ausgewachsen 9 bis 12 m,
        // schlanker als breit hochgezogen (v), damit das Kronendach nicht alles zudeckt (Wunsch Adrian, 06.12.2026)
        float k = shape switch { "Bush" => 1.5f, _ => 3.2f };
        float v = shape == "Bush" ? 1f : 1.4f;
        var trunk = new CylinderMesh { TopRadius = 0.035f * k, BottomRadius = 0.05f * k, Height = 0.3f * k * v, RadialSegments = 5, Rings = 1 };
        Mesh crown = shape switch
        {
            "Cone" => new CylinderMesh { TopRadius = 0f, BottomRadius = 0.22f * k, Height = 0.75f * k * v, RadialSegments = 6, Rings = 1 },
            "Bush" => new SphereMesh { Radius = 0.16f * k, Height = 0.22f * k, RadialSegments = 6, Rings = 3 },
            _ => new SphereMesh { Radius = 0.22f * k, Height = 0.42f * k * v, RadialSegments = 6, Rings = 3 },
        };
        // Meshes um die Fußpunkte verschieben: Stamm steht auf dem Feld, Krone sitzt oben drauf
        float crownY = shape switch { "Cone" => 0.5f, "Bush" => 0.1f, _ => 0.48f } * k * v;
        return (Offset(trunk, 0.15f * k * v), Offset(crown, crownY));
    }

    private static Mesh Offset(Mesh m, float y)
    {
        var st = new SurfaceTool();
        st.CreateFrom(m, 0);
        var mesh = st.Commit();
        var mdt = new MeshDataTool();
        mdt.CreateFromSurface(mesh, 0);
        for (int v = 0; v < mdt.GetVertexCount(); v++) mdt.SetVertex(v, mdt.GetVertex(v) + new Vector3(0, y, 0));
        var result = new ArrayMesh();
        mdt.CommitToSurface(result);
        return result;
    }
}
