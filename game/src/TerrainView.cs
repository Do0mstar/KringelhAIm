using Godot;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Stellt die Felder des Kerns als Low-Poly-Sechseck-Säulen dar: flache Deckfläche auf ihrer
/// Schicht, senkrechte Klippen zu tieferen Nachbarn, dazu eine Wasserfläche. Rein lesend.
/// </summary>
public partial class TerrainView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public float LayerStep { get; set; } = 0.8f;

    /// <summary>Abstand Mitte–Ecke, so dass benachbarte Mittelpunkte 1 auseinanderliegen.</summary>
    private const float HexRadius = 0.57735027f;

    private static readonly Color[] TopColors =
    {
        new("b8a878"), // 0 Gewässergrund
        new("e2d39b"), // 1 Ufer
        new("8cc063"), // 2 Wiese
        new("6fa84f"), // 3 Wiese hoch
        new("4f8a45"), // 4 Wald
        new("9a9384"), // 5 Fels
    };
    private static readonly Color CliffEarth = new("8a6f55");
    private static readonly Color CliffRock = new("7a7468");

    public override void _Ready()
    {
        var t = GetNode<SimulationHost>(HostPath).Sim.World.Terrain;

        AddChild(new MeshInstance3D
        {
            Mesh = BuildTerrain(t),
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f,
            },
        });

        float worldW = t.Width + 0.5f, worldD = (t.Height - 1) * 0.8660254f + 2 * HexRadius;
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(worldW, worldD) },
            Position = new Vector3(worldW / 2f - 0.5f, LayerStep * 0.7f, worldD / 2f - HexRadius),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.25f, 0.55f, 0.75f, 0.72f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.1f, Metallic = 0.1f,
            },
        });

        Position = new Vector3(-worldW / 2f, 0, -worldD / 2f);
    }

    private ArrayMesh BuildTerrain(TerrainGrid t)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Ecke k liegt bei 60°·k − 30° (Spitze oben); Kante i zwischen Ecke i und i+1 zeigt in Richtung i.
        var corner = new Vector3[6];
        var edgeNormal = new Vector3[6];
        for (int k = 0; k < 6; k++)
        {
            float a = Mathf.DegToRad(60 * k - 30);
            corner[k] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * HexRadius;
            float e = Mathf.DegToRad(60 * k);
            edgeNormal[k] = new Vector3(Mathf.Cos(e), 0, Mathf.Sin(e));
        }

        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Color col)
        {
            st.SetNormal(n); st.SetColor(col);
            st.AddVertex(a); st.AddVertex(b); st.AddVertex(c);
        }

        for (int row = 0; row < t.Height; row++)
        for (int col = 0; col < t.Width; col++)
        {
            var hex = HexCoord.FromOffset(col, row);
            int layer = t.LayerAt(col, row);
            float h = layer * LayerStep;
            var (cx, cz) = hex.Center();
            var center = new Vector3(cx, h, cz);

            // leichte Farbvariation pro Feld gegen den Fliesenlook
            float v = ((col * 73856093) ^ (row * 19349663)) % 7 / 100f;
            var top = TopColors[System.Math.Min(layer, TopColors.Length - 1)].Lightened(v);
            for (int k = 0; k < 6; k++)
                Tri(center, center + corner[k], center + corner[(k + 1) % 6], Vector3.Up, top);

            var wall = layer >= 5 ? CliffRock : CliffEarth;
            for (int i = 0; i < 6; i++)
            {
                var n = hex.Neighbor(i);
                int nLayer = t.InBounds(n) ? t.LayerAt(n) : -1; // Weltrand fällt unter Schicht 0 ab
                if (nLayer >= layer) continue;
                float low = nLayer * LayerStep;
                var c0 = center + corner[i];
                var c1 = center + corner[(i + 1) % 6];
                var b0 = new Vector3(c0.X, low, c0.Z);
                var b1 = new Vector3(c1.X, low, c1.Z);
                Tri(c1, c0, b1, edgeNormal[i], wall);
                Tri(c0, b0, b1, edgeNormal[i], wall);
            }
        }
        return st.Commit();
    }
}
