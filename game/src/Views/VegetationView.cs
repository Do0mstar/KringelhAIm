using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt Gehölze einzeln: je Feld bis zu drei Bäume oder Büsche pro Art, Anzahl und Größe nach Dichte.
/// Eine MultiMesh je Art und Bauteil (Stamm, Krone). Aktualisiert einmal am Tag.
/// </summary>
public partial class VegetationView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";

    private const int Slots = 3;
    private SimulationHost _host = null!;
    private TerrainGrid _t = null!;
    private readonly List<(PlantPopulation Pop, MultiMesh Trunk, MultiMesh Crown, Vector3[] Pos, Color? ModelAvg)> _layers = new();
    private long _lastRefreshTick = -1000;
    [Export] public int RefreshTicks { get; set; } = 100;

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _t = _host.Sim.World.Terrain;
        Position = GetNode<Node3D>(TerrainPath).Position;
        // für Bildprüfungen von Häusern: "-- --ohne-baeume" blendet die Bäume aus
        if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "--ohne-baeume")) Visible = false;

        int speciesIndex = 0;
        foreach (var pop in _host.Sim.World.Ecology.Plants)
        {
            speciesIndex++;
            if (pop.Species.Stratum != Stratum.Canopy) continue;
            var shape = pop.Species.Look?.Shape ?? "Round";
            // Probe: Laub- und Nadelbaum als fertige CC0-Modelle, aufgeteilt in Holz (Stamm) und Rest (Krone)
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
            var trunk = NewMultiMesh(trunkMesh, false);
            var crown = NewMultiMesh(crownMesh, true);
            // Modelle werden auf die Farben des Spiels umgefärbt (Stamm: Palette, Krone: Farbe der Art), ihre
            // Schattierung zwischen den Flächen bleibt erhalten
            var trunkMat = modelled
                ? Cutaway.Material(ModelLibrary.Tint(Palette.Trunk, ModelLibrary.AverageColor(trunkMesh)), vertexColor: true, roughness: 0.95f, sway: 0.15f * sw, localWind: true)
                : Cutaway.Material(Palette.Trunk, roughness: 0.95f, sway: 0.15f * sw, localWind: true);
            AddChild(new MultiMeshInstance3D { Multimesh = trunk, MaterialOverride = trunkMat });
            AddChild(new MultiMeshInstance3D { Multimesh = crown, MaterialOverride = Cutaway.Material(Colors.White, vertexColor: true, sway: 0.35f * sw, localWind: true) });
            _layers.Add((pop, trunk, crown, pos, modelled ? ModelLibrary.AverageColor(crownMesh) : null));
        }
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_host.Sim.World.Tick - _lastRefreshTick >= RefreshTicks) Refresh();
    }

    private MultiMesh NewMultiMesh(Mesh mesh, bool colors) => new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        UseColors = colors,
        UseCustomData = true, // x: örtlicher Wind des Felds
        Mesh = mesh,
        InstanceCount = _t.FieldCount * Slots,
    };

    private void Refresh()
    {
        var w = _host.Sim.World;
        _lastRefreshTick = w.Tick;
        var season = w.Date.Season;
        foreach (var (pop, trunk, crown, pos, modelAvg) in _layers)
        {
            var look = pop.Species.Look;
            var baseCol = new Color(look?.Color ?? "#4c6f38");
            var col = season == Sim.Core.Season.Autumn && look?.AutumnColor is { } ac ? new Color(ac) : baseCol;
            // Modellkrone: Mittelfarbe auf die Farbe der Art (bzw. das Herbstlaub) bringen
            if (modelAvg is { } avg) col = ModelLibrary.Tint(col, avg);
            bool bare = season == Sim.Core.Season.Winter && look?.AutumnColor != null; // Laub fällt im Winter
            var hidden = new Transform3D(Basis.Identity.Scaled(Vector3.Zero), Vector3.Zero);
            var exposure = w.Ecology.WindExposure;

            for (int i = 0; i < _t.FieldCount; i++)
            {
                float d = pop.Density[i];
                int count = d < 0.05f ? 0 : Mathf.Clamp(Mathf.CeilToInt(d * Slots), 1, Slots);
                float scale = 0.55f + 0.6f * Mathf.Clamp(d, 0, 1);
                for (int s = 0; s < Slots; s++)
                {
                    int k = i * Slots + s;
                    if (s >= count) { trunk.SetInstanceTransform(k, hidden); crown.SetInstanceTransform(k, hidden); continue; }
                    float sv = scale * (0.85f + 0.1f * s);
                    var p = pos[k]; p.Y = _t.Layers[i] * HexMetrics.LayerStep; // Schicht kann sich durch Erosion ändern
                    var xf = new Transform3D(Basis.Identity.Scaled(new Vector3(sv, sv, sv)).Rotated(Vector3.Up, k * 1.7f), p);
                    trunk.SetInstanceTransform(k, xf);
                    crown.SetInstanceTransform(k, bare ? hidden : xf);
                    var gust = new Color(exposure[i], 0, 0, 0);
                    trunk.SetInstanceCustomData(k, gust);
                    crown.SetInstanceCustomData(k, gust);
                    crown.SetInstanceColor(k, col.Darkened(((k * 7) % 5) * 0.03f));
                }
            }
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
