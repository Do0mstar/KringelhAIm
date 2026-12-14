using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt Fische (ADR 0015) als dunkle Umrisse knapp unter der Wasseroberfläche: je Feld bis zu zwei Fische einer Art,
/// Anzahl nach Dichte. Sie ziehen im Shader kleine Kreise und schlagen mit dem Schwanz, die CPU setzt die Lage nur
/// beim Auffrischen. Eine MultiMesh je Art.
/// </summary>
public partial class FishView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";
    [Export] public int RefreshTicks { get; set; } = 50;

    private const int Slots = 2;
    private SimulationHost _host = null!;
    private TerrainGrid _t = null!;
    private readonly List<(FishPopulation Pop, MultiMesh Mesh)> _layers = new();
    private long _lastRefreshTick = -1000;
    private readonly List<Transform3D> _xf = new();
    private readonly List<Color> _custom = new();

    private const string SwimShader = @"
shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled;
uniform vec4 albedo : source_color;
void vertex() {
    float phase = INSTANCE_CUSTOM.x * 6.2831;
    float speed = 0.35 + INSTANCE_CUSTOM.y * 0.5;
    float radius = INSTANCE_CUSTOM.z;
    float a = TIME * speed + phase;
    vec3 v = VERTEX;
    // Schwanzschlag: je weiter hinten (+z), desto mehr seitlich
    v.x += sin(TIME * 7.0 + phase * 3.0) * 0.35 * max(v.z, 0.0);
    // Blick (-z) in Laufrichtung des Kreises: Drehung um y mit pi - a
    float th = 3.14159 - a;
    float c = cos(th), s = sin(th);
    v = vec3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
    VERTEX = v + vec3(cos(a) * radius, 0.0, sin(a) * radius);
}
void fragment() {
    ALBEDO = albedo.rgb;
    ROUGHNESS = 0.6;
}";

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _t = _host.Sim.World.Terrain;
        Position = GetNode<Node3D>(TerrainPath).Position;
        var shader = new Shader { Code = SwimShader };
        foreach (var pop in _host.Sim.World.Ecology.Fish)
        {
            var look = pop.Species.Look;
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true,
                Mesh = BuildFish(look?.Size ?? 0.12f),
                InstanceCount = 0,
            };
            var mat = new ShaderMaterial { Shader = shader };
            mat.SetShaderParameter("albedo", new Color(look?.Color ?? "#5a6a72").Darkened(0.45f));
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _layers.Add((pop, mm));
        }
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_host.Sim.World.Tick - _lastRefreshTick >= RefreshTicks) PerfProbe.Time(GetType().Name, Refresh);
    }

    private void Refresh()
    {
        var w = _host.Sim.World;
        _lastRefreshTick = w.Tick;
        var depth = w.Ecology.WaterDepth;
        int speciesIndex = 0;
        foreach (var (pop, mm) in _layers)
        {
            speciesIndex++;
            _xf.Clear();
            _custom.Clear();
            var d = pop.Density;
            for (int i = 0; i < _t.FieldCount; i++)
            {
                float di = d[i];
                // dünne Bestände zeigen kaum etwas, nur dichte Fischgründe fallen auf
                int count = di < 0.25f ? 0 : di < 0.65f ? 1 : Slots;
                if (count == 0) continue;
                uint seen = (uint)(i * 2654435761u) ^ (uint)(speciesIndex * 40503);
                seen ^= seen >> 15; seen *= 0x2c1b3c6d; seen ^= seen >> 12;
                if ((seen & 0xffff) / 65535f > 0.2f + 0.8f * di * di) continue;
                bool sea = _t.Layers[i] <= TerrainGrid.WaterLayer;
                // knapp unter der Oberfläche, wie TerrainView sie zeichnet
                float surface = sea ? EcologyState.SeaLevel : _t.Layers[i] + Mathf.Max(depth[i], 0.12f);
                var c = HexMetrics.Center(_t, i, surface);
                // knapp über der Oberfläche als dunkler Umriss: unter dem fast deckenden Wasser wären sie unsichtbar
                c.Y += 0.006f;
                for (int s = 0; s < count; s++)
                {
                    // feste Pseudo-Zufallslage je Feld, Platz und Art
                    uint h = (uint)(i * 73856093 ^ s * 19349663 ^ speciesIndex * 83492791);
                    h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                    float a = (h & 0xffff) / 65535f * Mathf.Tau, r = ((h >> 16) & 0xff) / 255f * 0.14f;
                    var p = c + new Vector3(Mathf.Cos(a) * r, 0.002f * s, Mathf.Sin(a) * r);
                    float scale = 1.4f + 0.5f * Mathf.Clamp(di, 0f, 1f);
                    _xf.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(scale, scale, scale)), p));
                    _custom.Add(new Color((h & 0x3ff) / 1023f, ((h >> 10) & 0xff) / 255f, 0.08f + ((h >> 20) & 0xff) / 255f * 0.08f, 0));
                }
            }
            mm.InstanceCount = _xf.Count;
            for (int k = 0; k < _xf.Count; k++)
            {
                mm.SetInstanceTransform(k, _xf[k]);
                mm.SetInstanceCustomData(k, _custom[k]);
            }
        }
    }

    /// <summary>Flacher Fischkörper mit Schwanzflosse, Kopf nach -z.</summary>
    private static Mesh BuildFish(float size)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Add(PrimitiveMesh m, Vector3 at, Vector3 scale)
        {
            var tmp = new SurfaceTool();
            tmp.CreateFrom(m, 0);
            st.AppendFrom(tmp.Commit(), 0, new Transform3D(Basis.Identity.Scaled(scale), at));
        }
        float s = size;
        Add(new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 3 }, Vector3.Zero, new Vector3(s * 0.32f, s * 0.14f, s));
        Add(new PrismMesh { Size = Vector3.One }, new Vector3(0, 0, s * 0.6f), new Vector3(s * 0.4f, s * 0.04f, s * 0.3f));
        st.GenerateNormals();
        return st.Commit();
    }
}
