using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt Boote (ADR 0015): geplant als heller Umriss am Ufer, der sich mit herangetragenem Holz füllt; fertig als
/// Holzboot, das am Liegeplatz auf dem Wasser schaukelt oder unter dem Förmling mitfährt, der damit fischt.
/// </summary>
public partial class BoatView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";
    [Export] public NodePath CreaturesPath { get; set; } = "../CreatureView";

    private SimulationHost _host = null!;
    private CreatureView _creatures = null!;
    private readonly Dictionary<Boat, MeshInstance3D> _hulls = new();
    private static readonly StandardMaterial3D WoodMat = new() { AlbedoColor = new Color("#7a5a3a"), Roughness = 0.9f };
    private static readonly StandardMaterial3D PlanMat = new()
    {
        AlbedoColor = new Color(0.97f, 0.92f, 0.72f, 0.7f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 0.9f,
    };
    private static readonly Mesh Hull = BuildHull();
    private float _time;

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _creatures = GetNode<CreatureView>(CreaturesPath);
        Position = GetNode<Node3D>(TerrainPath).Position;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        var w = _host.Sim.World;
        var t = w.Terrain;
        var v = w.Village;

        // neue Boote anlegen, abgebaute entfernen
        foreach (var b in v.Boats)
            if (!_hulls.ContainsKey(b))
            {
                var mi = new MeshInstance3D { Mesh = Hull };
                AddChild(mi);
                _hulls[b] = mi;
            }
        var gone = new List<Boat>();
        foreach (var (b, mi) in _hulls)
            if (!v.Boats.Contains(b)) { mi.QueueFree(); gone.Add(b); }
        foreach (var b in gone) _hulls.Remove(b);

        foreach (var (b, mi) in _hulls)
        {
            bool built = b.Stage == BoatStage.Built;
            mi.MaterialOverride = built ? WoodMat : PlanMat;
            // geplant: wächst mit dem Holz von halb bis ganz
            // Einbaum etwa 4 m lang (gut eine Feldbreite); geplant wächst er mit dem Holz von halb bis ganz
            float s = 2.2f * (built ? 1f : 0.5f + 0.5f * Mathf.Clamp(b.Delivered / b.Cost, 0f, 1f));
            Vector3 pos;
            float yaw;
            var user = b.UserId >= 0 ? v.Members.Find(m => m.Id == b.UserId) : null;
            if (user != null)
            {
                pos = _creatures.LocalPositionOf(user);
                pos.Y = HexMetrics.Center(t, user.Field, _creatures.StandHeight(user.Field, true)).Y;
                var prev = HexMetrics.Center(t, user.PreviousField, 0f);
                var cur = HexMetrics.Center(t, user.Field, 0f);
                var d = cur - prev;
                yaw = d.LengthSquared() > 0.0001f ? Mathf.Atan2(-d.X, -d.Z) : mi.Rotation.Y;
            }
            else
            {
                // am Liegeplatz: halb auf dem Wasser neben dem Ufer, längs zur Uferkante
                int water = -1;
                for (int k = 0; k < 6 && water < 0; k++)
                {
                    int j = t.NeighborIndices[b.Dock * 6 + k];
                    if (j >= 0 && Boat.IsWater(w, j)) water = j;
                }
                var dock = HexMetrics.Center(t, b.Dock, t.Layers[b.Dock]);
                if (water >= 0 && built)
                {
                    var wc = HexMetrics.Center(t, water, _creatures.StandHeight(water, true));
                    pos = dock.Lerp(wc, 0.6f);
                    pos.Y = wc.Y;
                    var d = wc - dock;
                    yaw = Mathf.Atan2(-d.X, -d.Z) + Mathf.Pi / 2f;
                }
                else
                {
                    // geplant oder Wasser weg: auf dem Ufer
                    pos = water >= 0 ? dock.Lerp(HexMetrics.Center(t, water, t.Layers[b.Dock]), 0.25f) : dock;
                    yaw = 0f;
                }
            }
            // leichtes Schaukeln auf dem Wasser
            float bob = built ? Mathf.Sin(_time * 1.7f + b.Id) * 0.006f : 0f;
            mi.Position = pos + new Vector3(0, bob, 0);
            mi.Rotation = new Vector3(built ? Mathf.Sin(_time * 1.3f + b.Id) * 0.04f : 0f, yaw, 0f);
            mi.Scale = new Vector3(s, s, s);
            mi.Visible = v.IsKnown(b.Dock);
        }
    }

    /// <summary>Einbaum: langer flacher Rumpf mit spitzem Bug und Heck, Blick nach -z.</summary>
    private static Mesh BuildHull()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Add(PrimitiveMesh m, Vector3 at, Vector3 scale, float yaw = 0f)
        {
            var tmp = new SurfaceTool();
            tmp.CreateFrom(m, 0);
            st.AppendFrom(tmp.Commit(), 0, new Transform3D(Basis.Identity.Scaled(scale).Rotated(Vector3.Up, yaw), at));
        }
        var box = new BoxMesh { Size = Vector3.One };
        // Boden und Bordwände
        Add(box, new Vector3(0, 0.01f, 0), new Vector3(0.16f, 0.025f, 0.42f));
        Add(box, new Vector3(-0.075f, 0.035f, 0), new Vector3(0.025f, 0.06f, 0.42f));
        Add(box, new Vector3(0.075f, 0.035f, 0), new Vector3(0.025f, 0.06f, 0.42f));
        // spitze Enden
        for (int e = -1; e <= 1; e += 2)
            Add(box, new Vector3(0, 0.03f, e * 0.23f), new Vector3(0.11f, 0.06f, 0.11f), Mathf.Pi / 4f);
        // Sitzbank
        Add(box, new Vector3(0, 0.045f, 0.05f), new Vector3(0.14f, 0.015f, 0.05f));
        st.GenerateNormals();
        return st.Commit();
    }
}
