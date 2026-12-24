using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt Stapel als kleine Haufen (je Gut eine Farbe, mehr Kisten bei mehr Menge) und Lagerfelder
/// als sechseckigen Rahmen am Boden.
/// </summary>
public partial class StackView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";

    private SimulationHost _host = null!;
    private int _stackVersion = -1, _storageVersion = -1, _knownVersion = -1, _vesselVersion = -1;
    private double _wait;
    private readonly Dictionary<string, StandardMaterial3D> _mats = new();
    private static readonly StandardMaterial3D FrameMat = new() { AlbedoColor = new Color("#e8d9a8"), Roughness = 0.7f };
    private static readonly BoxMesh Crate = new() { Size = new Vector3(0.11f, 0.08f, 0.11f) };
    private static readonly TorusMesh Frame = new() { InnerRadius = 0.5f, OuterRadius = 0.56f, Rings = 6, RingSegments = 4 };

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        Position = GetNode<Node3D>(TerrainPath).Position;
    }

    public override void _Process(double delta)
    {
        _wait -= delta;
        var w = _host.Sim.World;
        if (_wait > 0 || (w.Stacks.Version == _stackVersion && w.Village.StorageVersion == _storageVersion && w.Village.KnownVersion == _knownVersion && w.Village.VesselVersion == _vesselVersion)) return;
        _wait = 0.25;
        _stackVersion = w.Stacks.Version;
        _storageVersion = w.Village.StorageVersion;
        _knownVersion = w.Village.KnownVersion;
        _vesselVersion = w.Village.VesselVersion;
        foreach (var child in GetChildren()) child.QueueFree();

        var t = w.Terrain;
        foreach (int field in w.Village.StorageFields)
            AddChild(new MeshInstance3D
            {
                Mesh = Frame, MaterialOverride = FrameMat,
                Position = HexMetrics.Center(t, field, t.Layers[field]) + new Vector3(0, 0.01f, 0),
                Scale = new Vector3(1, 0.15f, 1),
            });

        foreach (var group in w.Stacks.All.GroupBy(s => s.Field))
        {
            if (!w.Village.IsKnown(group.Key)) continue;
            var center = HexMetrics.Center(t, group.Key, t.Layers[group.Key]);
            int g = 0;
            foreach (var s in group)
            {
                var mat = Mat(s.Good.Look?.Color ?? "#888888");
                // je Gut ein eigener Haufen um die Feldmitte; bis zu 9 Kisten, gestapelt
                float a = g++ * 2.1f + 0.4f;
                var at = center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.22f;
                int crates = Math.Clamp((int)Math.Ceiling(s.Amount / 25f), 1, 9);
                for (int k = 0; k < crates; k++)
                {
                    int layer = k / 4, slot = k % 4;
                    var off = new Vector3((slot % 2 - 0.5f) * 0.12f, 0.04f + layer * 0.085f, (slot / 2 - 0.5f) * 0.12f);
                    AddChild(new MeshInstance3D { Mesh = Crate, MaterialOverride = mat, Position = at + off });
                }
            }
        }
        Vessels(w);
    }

    /// <summary>
    /// Schalen und Töpfe (Töpfern): je Stück eine kleine Schale, so groß wie geformt; frisch lehmfarben, im Feuer glühend,
    /// gebrannt terrakotta, hübsche heller und glatter. Mit Wasser schimmert oben eine Wasserfläche. Getragene zeigt der Träger nicht.
    /// </summary>
    private void Vessels(Sim.Core.World w)
    {
        var t = w.Terrain;
        foreach (var group in w.Village.Vessels.Where(x => x.Carrier < 0).GroupBy(x => x.Field))
        {
            if (!w.Village.IsKnown(group.Key)) continue;
            var center = HexMetrics.Center(t, group.Key, t.Layers[group.Key]);
            int k = 0;
            foreach (var x in group)
            {
                float r = 0.035f + 0.04f * x.Size, h = 0.05f + 0.06f * x.Size; // etwas größer als echt, sonst sieht man sie aus der Höhe nicht
                float a = k * 0.75f + 2.6f, ring = 0.36f + 0.1f * (k / 8);
                k++;
                var at = center + new Vector3(Mathf.Cos(a) * ring, h / 2f, Mathf.Sin(a) * ring);
                var color = x.State switch
                {
                    Sim.Dorf.VesselState.Raw => "#a9805a",
                    Sim.Dorf.VesselState.Firing => "#d2582e",
                    _ => new Color("7e5038").Lerp(new Color("cf7a4c"), x.Beauty).ToHtml(false),
                };
                // krumme Stücke stehen schief
                float tilt = (1f - x.Beauty) * 0.25f * Mathf.Sin(x.Id * 2.3f);
                AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r * 0.65f, Height = h, RadialSegments = 10, Rings = 1 },
                    MaterialOverride = Mat(color), Position = at, Rotation = new Vector3(tilt, 0, tilt * 0.5f),
                });
                if (x.Water > 0.5f)
                    AddChild(new MeshInstance3D
                    {
                        Mesh = new CylinderMesh { TopRadius = r * 0.85f, BottomRadius = r * 0.85f, Height = 0.004f, RadialSegments = 10, Rings = 1 },
                        MaterialOverride = WaterMat, Position = at + new Vector3(0, h / 2f - 0.004f, 0), Rotation = new Vector3(tilt, 0, tilt * 0.5f),
                    });
            }
        }
    }

    private static readonly StandardMaterial3D WaterMat = new() { AlbedoColor = new Color("4f8fae"), Roughness = 0.1f };

    private StandardMaterial3D Mat(string color)
    {
        if (!_mats.TryGetValue(color, out var m)) _mats[color] = m = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = 0.85f };
        return m;
    }
}
