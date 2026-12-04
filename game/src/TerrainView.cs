using Godot;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Low-Poly-Terrassen aus den Höhenschichten des Kerns: flache Kacheln, senkrechte
/// Klippen zwischen den Schichten, dazu eine Wasserfläche. Rein lesend.
/// </summary>
public partial class TerrainView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public float LevelStep { get; set; } = 1.0f;

    private static readonly Color[] TopColors =
    {
        new("b8a878"), // 0 Gewässergrund
        new("e2d39b"), // 1 Ufer
        new("8cc063"), // 2 Wiese
        new("6fa84f"), // 3 Wiese hoch
        new("4f8a45"), // 4 Wald
        new("9a9384"), // 5 Fels
    };
    private static readonly Color CliffColor = new("8a6f55");
    private static readonly Color CliffRock = new("7a7468");

    public override void _Ready()
    {
        var t = GetNode<SimulationHost>(HostPath).Sim.World.Terrain;

        var ground = new MeshInstance3D
        {
            Mesh = BuildTerrain(t),
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f,
            },
        };
        AddChild(ground);

        var water = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(t.Width, t.Height) },
            Position = new Vector3(t.Width / 2f, LevelStep * 0.7f, t.Height / 2f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.25f, 0.55f, 0.75f, 0.72f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.1f, Metallic = 0.1f,
            },
        };
        AddChild(water);

        Position = new Vector3(-t.Width / 2f, 0, -t.Height / 2f);
    }

    private ArrayMesh BuildTerrain(TerrainGrid t)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col)
        {
            st.SetNormal(n); st.SetColor(col);
            st.AddVertex(a); st.AddVertex(b); st.AddVertex(d);
            st.AddVertex(b); st.AddVertex(c); st.AddVertex(d);
        }

        int Lvl(int x, int y) => t.InBounds(x, y) ? t.LevelAt(x, y) : -1;

        for (int y = 0; y < t.Height; y++)
        for (int x = 0; x < t.Width; x++)
        {
            int l = t.LevelAt(x, y);
            float h = l * LevelStep;
            var top = TopColors[System.Math.Min(l, TopColors.Length - 1)];
            // leichte Variation pro Kachel gegen Fliesenlook
            float v = ((x * 73856093) ^ (y * 19349663)) % 7 / 100f;
            top = top.Lightened(v);
            Quad(new(x, h, y), new(x + 1, h, y), new(x + 1, h, y + 1), new(x, h, y + 1), Vector3.Up, top);

            var wall = l >= 5 ? CliffRock : CliffColor;
            // Klippen zu tieferen Nachbarn (Rand der Welt fällt eine Schicht unter 0 ab)
            float Low(int nx, int ny) => Lvl(nx, ny) * LevelStep;
            if (Lvl(x, y - 1) < l) { float b = Low(x, y - 1); Quad(new(x + 1, h, y), new(x, h, y), new(x, b, y), new(x + 1, b, y), Vector3.Back * -1, wall); }
            if (Lvl(x, y + 1) < l) { float b = Low(x, y + 1); Quad(new(x, h, y + 1), new(x + 1, h, y + 1), new(x + 1, b, y + 1), new(x, b, y + 1), Vector3.Back, wall); }
            if (Lvl(x - 1, y) < l) { float b = Low(x - 1, y); Quad(new(x, h, y), new(x, h, y + 1), new(x, b, y + 1), new(x, b, y), Vector3.Left, wall); }
            if (Lvl(x + 1, y) < l) { float b = Low(x + 1, y); Quad(new(x + 1, h, y + 1), new(x + 1, h, y), new(x + 1, b, y), new(x + 1, b, y + 1), Vector3.Right, wall); }
        }
        return st.Commit();
    }
}
