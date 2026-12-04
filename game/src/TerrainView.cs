using Godot;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>Baut aus dem Höhenfeld des Kerns ein 3D-Mesh. Rein lesend.</summary>
public partial class TerrainView : MeshInstance3D
{
    [Export] public NodePath HostPath { get; set; } = "../SimulationHost";
    [Export] public float HeightScale { get; set; } = 6f;

    public override void _Ready()
    {
        var host = GetNode<SimulationHost>(HostPath);
        Mesh = BuildMesh(host.Sim.World.Terrain);
        var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f };
        MaterialOverride = mat;
        Position = new Vector3(-host.Sim.World.Terrain.Width / 2f, 0, -host.Sim.World.Terrain.Height / 2f);
    }

    private ArrayMesh BuildMesh(TerrainGrid t)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(int x, int y) => new(x, t[x, y] * HeightScale, y);
        void V(int x, int y) { st.SetColor(ColorFor(t[x, y])); st.AddVertex(P(x, y)); }

        for (int y = 0; y < t.Height - 1; y++)
        for (int x = 0; x < t.Width - 1; x++)
        {
            V(x, y); V(x + 1, y); V(x, y + 1);
            V(x + 1, y); V(x + 1, y + 1); V(x, y + 1);
        }
        st.GenerateNormals();
        return st.Commit();
    }

    private static Color ColorFor(float h) => h switch
    {
        < 0.38f => new Color("3d6e8c"), // Wasser
        < 0.42f => new Color("d8c98f"), // Ufer
        < 0.62f => new Color("6f9c4e"), // Wiese
        < 0.72f => new Color("4b7341"), // Wald
        _ => new Color("8a8478"),       // Fels
    };
}
