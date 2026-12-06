using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt die Förmlinge als einfache Formen (Kreis, Dreieck, Quadrat) mit Augen, dem, was sie tragen,
/// und einer Gedankenblase. Über der Spielfigur schwebt ein Rhombus.
/// </summary>
public partial class VillagerView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath CreaturesPath { get; set; } = "../CreatureView";

    private SimulationHost _host = null!;
    private CreatureView _creatures = null!;
    private readonly Dictionary<Foermling, Figure> _figures = new();

    private sealed class Figure
    {
        public Node3D Root = null!;
        public Node3D Body = null!;
        public MeshInstance3D Load = null!;
        public Label3D Bubble = null!;
        public float Yaw;
    }

    private static readonly Color[] Colors =
    {
        new("#c97b5a"), new("#d6b25e"), new("#7a9e6b"), new("#6c8fb0"), new("#a77bb0"), new("#c9877f"), new("#8fb0a5"), new("#b59a6e"),
    };

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _creatures = GetNode<CreatureView>(CreaturesPath);
        Position = _creatures.Position;
    }

    public override void _Process(double delta)
    {
        var w = _host.Sim.World;
        var v = w.Village;
        foreach (var f in v.Members)
            if (!_figures.ContainsKey(f)) _figures[f] = Create(f);

        var gone = new List<Foermling>();
        foreach (var (f, fig) in _figures)
        {
            if (!f.Alive) { fig.Root.QueueFree(); gone.Add(f); continue; }
            var pos = _creatures.LocalPositionOf(f);
            fig.Root.Position = pos;
            if (f.PreviousField != f.Field)
            {
                var d = _creatures.LocalPositionOf(f) - HexMetrics.Center(w.Terrain, f.PreviousField, w.Terrain.Layers[f.PreviousField]);
                if (d.LengthSquared() > 0.0001f) fig.Yaw = Mathf.Atan2(-d.X, -d.Z);
            }
            fig.Body.Rotation = new Vector3(0, Mathf.LerpAngle(fig.Body.Rotation.Y, fig.Yaw, 0.2f), 0);
            bool sleeping = f.Action == ActionKind.Sleep;
            fig.Body.Scale = sleeping ? new Vector3(1.1f, 0.6f, 1.1f) : Vector3.One;
            // kleines Hüpfen beim Gehen
            float mp = f.MoveProgressAt(_host.Sim.Alpha);
            float hop = mp < 1f ? Mathf.Abs(Mathf.Sin(mp * Mathf.Pi * 2f)) * 0.04f : 0f;
            fig.Body.Position = new Vector3(0, hop, 0);

            fig.Load.Visible = f.Carried != null && f.CarriedAmount > 0.01f;
            if (fig.Load.Visible && fig.Load.MaterialOverride is StandardMaterial3D lm)
                lm.AlbedoColor = new Color(f.Carried!.Look?.Color ?? "#888888");

            string? thought = Thoughts.Bubble(f, w);
            fig.Bubble.Visible = thought != null;
            if (thought != null) fig.Bubble.Text = thought;
        }
        foreach (var f in gone) _figures.Remove(f);
    }

    private Figure Create(Foermling f)
    {
        var fig = new Figure { Root = new Node3D { Name = f.Name } };
        AddChild(fig.Root);
        fig.Body = new Node3D();
        fig.Root.AddChild(fig.Body);

        var color = Colors[f.Id % Colors.Length];
        var mat = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.8f };
        const float h = 0.42f; // etwa 1,3 m
        Mesh body = f.Shape switch
        {
            FormShape.Circle => new SphereMesh { Radius = h * 0.42f, Height = h * 0.84f, RadialSegments = 12, Rings = 6 },
            FormShape.Triangle => new CylinderMesh { TopRadius = 0.01f, BottomRadius = h * 0.42f, Height = h, RadialSegments = 3 },
            _ => new BoxMesh { Size = new Vector3(h * 0.7f, h * 0.8f, h * 0.7f) },
        };
        float centerY = f.Shape switch { FormShape.Circle => h * 0.42f, FormShape.Triangle => h * 0.5f, _ => h * 0.4f };
        fig.Body.AddChild(new MeshInstance3D { Mesh = body, MaterialOverride = mat, Position = new Vector3(0, centerY, 0) });

        // Augen nach vorn (-Z)
        var eyeMat = new StandardMaterial3D { AlbedoColor = new Color("#202020"), Roughness = 0.4f };
        float eyeY = f.Shape == FormShape.Triangle ? h * 0.42f : h * 0.5f;
        float eyeZ = f.Shape switch { FormShape.Circle => -h * 0.36f, FormShape.Triangle => -h * 0.2f, _ => -h * 0.36f };
        for (int s = -1; s <= 1; s += 2)
            fig.Body.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.035f, 0.05f, 0.02f) }, MaterialOverride = eyeMat,
                Position = new Vector3(s * 0.045f, eyeY, eyeZ),
            });

        // Getragenes: ein Bündel auf dem Kopf
        fig.Load = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.16f, 0.1f, 0.16f) },
            MaterialOverride = new StandardMaterial3D { Roughness = 0.9f },
            Position = new Vector3(0, h + 0.07f, 0), Visible = false,
        };
        fig.Body.AddChild(fig.Load);

        if (f.IsPlayer)
            fig.Root.AddChild(new MeshInstance3D
            {
                Mesh = new PrismMesh { Size = new Vector3(0.12f, 0.16f, 0.12f) },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.85f, 0.35f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                Position = new Vector3(0, h + 0.3f, 0), RotationDegrees = new Vector3(180, 0, 0),
            });

        fig.Bubble = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 36, OutlineSize = 10, PixelSize = 0.004f,
            Modulate = new Color(1, 1, 1), OutlineModulate = new Color(0.1f, 0.1f, 0.1f, 0.8f),
            Position = new Vector3(0, h + (f.IsPlayer ? 0.5f : 0.3f), 0), NoDepthTest = true, Visible = false,
        };
        fig.Root.AddChild(fig.Bubble);
        return fig;
    }
}
