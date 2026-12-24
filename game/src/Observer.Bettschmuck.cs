using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Game;

/// <summary>Was ein Förmling an sein eigenes Bett gestellt hat (ADR 0028): Kissen und Wimpel in seiner Farbe, Blumen, bunte Steine.</summary>
public partial class Observer
{
    private static void AddDecor(Stand s, Spot bed, Color color)
    {
        float soft = bed.Site.Parts.Where(p => bed.Shape.Parts.Contains(p.Id)).Select(p => p.Top).DefaultIfEmpty(bed.Shape.Center.Y).Average() - bed.Shape.Center.Y;
        // z zeigt zum Kopfende, dorthin blickt er im Liegen
        var root = new Node3D { Name = "Schmuck", Position = new Vector3(bed.Shape.Center.X, bed.Shape.Center.Y, bed.Shape.Center.Z), Rotation = new Vector3(0, Mathf.Atan2(Mathf.Cos(bed.Shape.Angle), Mathf.Sin(bed.Shape.Angle)), 0) };
        float half = bed.Shape.Size / 2f, side = bed.Shape.Size * 0.4f;
        MeshInstance3D Put(Mesh mesh, Vector3 at, Color c)
        {
            var m = new MeshInstance3D { Mesh = mesh, Position = at, MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.9f } };
            root.AddChild(m);
            return m;
        }
        foreach (var d in bed.Decor)
            switch (d)
            {
                case Decor.Pillow:
                    var pillow = Put(new SphereMesh { Radius = 0.2f, Height = 0.4f, RadialSegments = 10, Rings = 5 }, new Vector3(0, soft + 0.03f, half - 0.06f), color.Lightened(0.25f));
                    pillow.Scale = new Vector3(1.1f, 0.35f, 0.65f);
                    break;
                case Decor.Flowers:
                    for (int i = 0; i < 5; i++)
                    {
                        var at = new Vector3(side + 0.05f * (i % 2), 0, half - 0.12f * i);
                        float h = 0.16f + 0.03f * (i * 2 % 3);
                        Put(new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.01f, Height = h, RadialSegments = 5 }, at with { Y = h / 2f }, new Color(0.3f, 0.5f, 0.2f));
                        Put(new SphereMesh { Radius = 0.04f, Height = 0.06f, RadialSegments = 7, Rings = 3 }, at with { Y = h }, i % 2 == 0 ? new Color(0.95f, 0.8f, 0.25f) : new Color(0.9f, 0.5f, 0.6f));
                    }
                    break;
                case Decor.Pennant:
                    var foot = new Vector3(-side, 0, half);
                    Put(new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.02f, Height = 0.9f, RadialSegments = 6 }, foot with { Y = 0.45f }, new Color(0.45f, 0.3f, 0.17f));
                    var flag = Put(new PrismMesh { Size = new Vector3(0.22f, 0.32f, 0.015f) }, foot + new Vector3(-0.16f, 0.78f, 0), color);
                    flag.Rotation = new Vector3(0, 0, Mathf.Pi / 2f);
                    break;
                case Decor.Pebbles:
                    for (int i = 0; i < 6; i++)
                    {
                        var stone = Put(new SphereMesh { Radius = 0.05f, Height = 0.07f, RadialSegments = 7, Rings = 3 }, new Vector3(-side, 0.02f, half - 0.18f - 0.13f * i),
                            new[] { new Color(0.75f, 0.45f, 0.35f), new Color(0.55f, 0.65f, 0.7f), new Color(0.85f, 0.8f, 0.65f) }[i % 3]);
                        stone.RotationDegrees = new Vector3(0, i * 47f, 0);
                    }
                    break;
            }
        s.View.AddChild(root);
        s.Fish.Add(root);
    }
}
