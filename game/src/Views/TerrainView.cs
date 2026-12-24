using System;
using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Views;

/// <summary>
/// Diorama-Gelände: Sechsecksäulen mit sichtbaren Schichtkanten (statisch), Deckflächen eingefärbt
/// nach Boden, Bewuchs, Trockenheit und Schnee (täglich aktualisiert), dazu Meer und Oberflächenwasser.
/// Rein lesend.
/// </summary>
public partial class TerrainView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public int WaterRefreshTicks { get; set; } = 3;

    private SimulationHost _host = null!;
    private TerrainGrid _t = null!;
    private ArrayMesh _topMesh = null!, _waterMesh = null!;
    private Godot.Collections.Array _topArrays = null!;
    private Color[] _topColors = null!;
    private byte[]? _topColorBytes;
    private uint[]? _topPacked;
    private Color[] _groundLook = null!, _canopyLook = null!;
    private long _lastColorTick = -1000, _lastWaterTick = -1;
    private int _version;
    private MeshInstance3D _walls = null!;
    [Export] public int ColorRefreshTicks { get; set; } = 50;

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _t = _host.Sim.World.Terrain;
        var size = HexMetrics.WorldSize(_t);
        Position = new Vector3(-size.X / 2f + 0.5f, 0, -size.Y / 2f + HexMetrics.Radius);

        _version = _t.Version;
        _walls = new MeshInstance3D { Mesh = BuildWalls(), MaterialOverride = Matte() };
        AddChild(_walls);
        _topMesh = new ArrayMesh();
        BuildTops();
        AddChild(new MeshInstance3D { Mesh = _topMesh, MaterialOverride = Matte() });

        // Meer: genau so groß wie die Welt-Platte (Land liegt darüber)
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = size },
            Position = new Vector3(size.X / 2f - 0.5f, EcologyState.SeaLevel * HexMetrics.LayerStep, size.Y / 2f - HexMetrics.Radius),
            MaterialOverride = _seaMat,
        });
        _waterMesh = new ArrayMesh();
        AddChild(new MeshInstance3D { Mesh = _waterMesh, MaterialOverride = _pondMat });

        _groundLook = new Color[_host.Sim.World.Ecology.Plants.Count];
        _canopyLook = new Color[_groundLook.Length];
        for (int p = 0; p < _groundLook.Length; p++)
            _groundLook[p] = new Color(_host.Sim.World.Ecology.Plants[p].Species.Look?.Color ?? "#6f8f4a");

        RefreshTops();
        RefreshWater();
    }

    public override void _Process(double delta)
    {
        var w = _host.Sim.World;
        if (_t.Version != _version)
        {
            // Schichten haben sich geändert (Erosion): Geometrie neu bauen
            _version = _t.Version;
            _walls.Mesh = BuildWalls();
            BuildTops();
            RefreshTops();
        }
        if (w.Tick - _lastColorTick >= ColorRefreshTicks) PerfProbe.Time("TerrainView.Tops", RefreshTops);
        if (w.Tick - _lastWaterTick >= WaterRefreshTicks) PerfProbe.Time("TerrainView.Water", RefreshWater);
    }

    // Gelände wird nicht geschnitten, aber vom Nebel verschleiert
    private static Material Matte() => Cutaway.Material(Colors.White, vertexColor: true, roughness: 0.92f, cuttable: false);

    private readonly StandardMaterial3D _seaMat = WaterMaterial(), _pondMat = WaterMaterial();

    /// <summary>Deckkraft des Wassers (Bauen im Wasser: Grund und Pfähle sichtbar); null stellt die gewohnte wieder her.</summary>
    public void SetWaterAlpha(float? alpha)
    {
        var c = Palette.Water with { A = alpha ?? Palette.Water.A };
        _seaMat.AlbedoColor = c;
        _pondMat.AlbedoColor = c;
    }

    private static StandardMaterial3D WaterMaterial() => new()
    {
        AlbedoColor = Palette.Water,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 0.15f, Metallic = 0.05f,
    };

    private ArrayMesh BuildWalls()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var nb = _t.NeighborIndices;
        for (int i = 0; i < _t.FieldCount; i++)
        {
            int layer = _t.Layers[i];
            var center = HexMetrics.Center(_t, i, 0);
            for (int e = 0; e < 6; e++)
            {
                int j = nb[i * 6 + e];
                int lower = j < 0 ? -2 : _t.Layers[j]; // Weltrand: Platte reicht unter den Meeresgrund
                if (lower >= layer) continue;
                var c0 = center + HexMetrics.Corners[e];
                var c1 = center + HexMetrics.Corners[(e + 1) % 6];
                var n = HexMetrics.EdgeNormal(e);
                // je Schicht ein eigenes Band, abwechselnd heller/dunkler: sichtbare Schichtkanten
                for (int l = layer; l > lower; l--)
                {
                    float top = l * HexMetrics.LayerStep, bottom = (l - 1) * HexMetrics.LayerStep;
                    float elev = (float)Mathf.Max(l, 0) / (_t.LayerCount - 1);
                    var baseCol = elev > 0.55f ? Palette.WallRock : Palette.WallEarth;
                    var col = (l & 1) == 0 ? baseCol : baseCol.Darkened(0.08f);
                    if (l == layer) col = col.Lightened(0.06f); // Oberkante betonen
                    st.SetNormal(n); st.SetColor(col);
                    var a = new Vector3(c1.X, top, c1.Z); var b = new Vector3(c0.X, top, c0.Z);
                    var c = new Vector3(c0.X, bottom, c0.Z); var d = new Vector3(c1.X, bottom, c1.Z);
                    st.AddVertex(a); st.AddVertex(b); st.AddVertex(d);
                    st.AddVertex(b); st.AddVertex(c); st.AddVertex(d);
                }
            }
        }
        return st.Commit();
    }

    private void BuildTops()
    {
        int n = _t.FieldCount;
        var verts = new Vector3[n * 18];
        var normals = new Vector3[n * 18];
        _topColors = new Color[n * 18];
        for (int i = 0; i < n; i++)
        {
            var center = HexMetrics.Center(_t, i, _t.Layers[i]);
            for (int k = 0; k < 6; k++)
            {
                int v = i * 18 + k * 3;
                verts[v] = center;
                verts[v + 1] = center + HexMetrics.Corners[k];
                verts[v + 2] = center + HexMetrics.Corners[(k + 1) % 6];
                normals[v] = normals[v + 1] = normals[v + 2] = Vector3.Up;
            }
        }
        _topArrays = new Godot.Collections.Array();
        _topArrays.Resize((int)Mesh.ArrayType.Max);
        _topArrays[(int)Mesh.ArrayType.Vertex] = verts;
        _topArrays[(int)Mesh.ArrayType.Normal] = normals;
    }

    private void RefreshTops()
    {
        var w = _host.Sim.World;
        var eco = w.Ecology;
        _lastColorTick = w.Tick;
        bool autumn = w.Date.Season == Sim.Core.Season.Autumn;
        var plants = eco.Plants;
        bool[] ground = new bool[plants.Count];
        for (int p = 0; p < plants.Count; p++) ground[p] = plants[p].Species.Stratum == Stratum.Ground;
        bool first = _topMesh.GetSurfaceCount() == 0;
        _topPacked ??= new uint[_t.FieldCount * 18];
        var building = w.Building;
        building.IsClay(w, 0); // Lehmkarte einmal vorab, nicht in den parallelen Schleifen

        // jedes Feld unabhängig: auf alle Kerne verteilt (auf 192×128 sonst rund 10 ms je Auffrischung)
        System.Threading.Tasks.Parallel.For(0, _t.FieldCount, i =>
        {
            float elev = _t.Elevation(i);
            var col = Palette.Soil(elev);

            // Bodendecker: gewichtete Mischfarbe nach Dichte
            float groundTotal = 0, canopyTotal = 0; Color mix = new(0, 0, 0);
            for (int p = 0; p < plants.Count; p++)
            {
                float d = plants[p].Density[i];
                if (ground[p]) { mix += _groundLook[p] * d; groundTotal += d; }
                else canopyTotal += d;
            }
            if (groundTotal > 0.001f)
            {
                var veg = mix / groundTotal; veg.A = 1;
                col = col.Lerp(veg, Mathf.Clamp(groundTotal * 1.2f, 0, 1));
            }
            if (autumn) col = col.Lerp(Palette.Dry, 0.15f);
            if (elev > 0) col = col.Lerp(Palette.Dry, Mathf.Clamp((0.3f - eco.Moisture[i]) / 0.3f, 0, 1) * 0.5f);
            if (building.IsClay(w, i)) col = col.Lerp(Palette.Clay, 0.75f);
            col = col.Darkened(Mathf.Clamp(canopyTotal, 0, 1) * 0.12f);
            col = col.Lerp(Palette.Snow, Mathf.Clamp(eco.Snow[i] * 2.5f, 0, 1));

            // leichte Variation je Feld gegen den Fliesenlook
            float v = (((uint)i * 2654435761u) >> 28) / 15f * 0.05f;
            col = col.Lightened(v);
            if (first) for (int k = 0; k < 18; k++) _topColors[i * 18 + k] = col;
            // Ecke als RGBA8 (Bytefolge R, G, B, A), so wie Godot die Farben im Attribut-Puffer ablegt
            uint packed = Byte(col.R) | Byte(col.G) << 8 | Byte(col.B) << 16 | Byte(col.A) << 24;
            for (int k = 0; k < 18; k++) _topPacked[i * 18 + k] = packed;
        });

        if (first)
        {
            _topArrays[(int)Mesh.ArrayType.Color] = _topColors;
            _topMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, _topArrays);
            return;
        }
        // Danach nur noch die Farben hochladen: Sie bilden allein den Attribut-Puffer (je Ecke 4 Bytes).
        // Die ganze Fläche neu anzulegen kostete auf 192×128 zusätzlich rund 25 ms und ruckelte bei hohem Tempo.
        _topColorBytes ??= new byte[_topPacked.Length * 4];
        System.Buffer.BlockCopy(_topPacked, 0, _topColorBytes, 0, _topColorBytes.Length);
        _topMesh.SurfaceUpdateAttributeRegion(0, 0, _topColorBytes);
    }

    private static uint Byte(float c) => (uint)Mathf.RoundToInt(Mathf.Clamp(c, 0f, 1f) * 255f);

    private void RefreshWater()
    {
        var w = _host.Sim.World;
        _lastWaterTick = w.Tick;
        var eco = w.Ecology;
        var depth = eco.WaterDepth;
        var verts = new List<Vector3>();
        for (int i = 0; i < _t.FieldCount; i++)
        {
            // Bäche sind flach, aber sichtbar: Felder mit Abfluss zeigen auch dünnes Wasser (ADR 0014)
            if (_t.Layers[i] <= 0 || depth[i] < (eco.IsStream(i) ? 0.005f : 0.08f)) continue;
            // dünne Wasserfilme leicht anheben, damit sie sichtbar sind
            float h = _t.Layers[i] + Mathf.Max(depth[i], 0.12f);
            var center = HexMetrics.Center(_t, i, h);
            for (int k = 0; k < 6; k++)
            {
                verts.Add(center);
                verts.Add(center + HexMetrics.Corners[k]);
                verts.Add(center + HexMetrics.Corners[(k + 1) % 6]);
            }
        }
        _waterMesh.ClearSurfaces();
        if (verts.Count == 0) return;
        using var arrays = new Godot.Collections.Array(); // bis zum Ende festhalten, siehe SpaceQuery
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        var normals = new Vector3[verts.Count];
        Array.Fill(normals, Vector3.Up);
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        _waterMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }
}
