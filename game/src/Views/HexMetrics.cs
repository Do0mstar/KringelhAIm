using Godot;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Views;

/// <summary>Umrechnung Feld ↔ 3D-Position. Benachbarte Feldmitten liegen 1 auseinander.</summary>
public static class HexMetrics
{
    public const float Radius = 0.57735027f; // Mitte–Ecke
    public const float LayerStep = 1f / 3f;  // Höhe einer Schicht (1 m) bei 1 Einheit = Feldbreite (3 m)

    public static readonly Vector3[] Corners = BuildCorners();

    public static Vector3 Center(TerrainGrid t, int index, float layerHeight)
    {
        var (x, z) = t.CoordOf(index).Center();
        return new Vector3(x, layerHeight * LayerStep, z);
    }

    /// <summary>Ecke k bei 60°·k − 30° (Spitze oben); Kante i liegt zwischen Ecke i und i+1 und zeigt in Richtung i.</summary>
    private static Vector3[] BuildCorners()
    {
        var c = new Vector3[6];
        for (int k = 0; k < 6; k++)
        {
            float a = Mathf.DegToRad(60 * k - 30);
            c[k] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Radius;
        }
        return c;
    }

    public static Vector3 EdgeNormal(int i)
    {
        float e = Mathf.DegToRad(60 * i);
        return new Vector3(Mathf.Cos(e), 0, Mathf.Sin(e));
    }

    /// <summary>Weltgröße der Insel in Einheiten (Breite, Tiefe).</summary>
    public static Vector2 WorldSize(TerrainGrid t) => new(t.Width + 0.5f, (t.Height - 1) * 0.8660254f + 2 * Radius);

    /// <summary>Feld unter einem Punkt der Ebene, oder -1.</summary>
    public static int FieldAt(TerrainGrid t, Vector3 p)
    {
        int row = Mathf.RoundToInt(p.Z / 0.8660254f);
        int best = -1; float bestD = float.MaxValue;
        for (int r = row - 1; r <= row + 1; r++)
        {
            if (r < 0 || r >= t.Height) continue;
            int col0 = Mathf.RoundToInt(p.X - 0.5f * (r & 1));
            for (int c = col0 - 1; c <= col0 + 1; c++)
            {
                if (c < 0 || c >= t.Width) continue;
                var (x, z) = HexCoord.FromOffset(c, r).Center();
                float d = (x - p.X) * (x - p.X) + (z - p.Z) * (z - p.Z);
                if (d < bestD) { bestD = d; best = r * t.Width + c; }
            }
        }
        return best;
    }
}
