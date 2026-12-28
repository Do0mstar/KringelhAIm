using Godot;
using Kringelheim.Game;

namespace Kringelheim.Game.Tests;

/// <summary>Kamera: Größe, Zoom zum Zeiger und „Ganzer Bau“ rechnen in der Perspektive richtig.</summary>
public class CameraMathTests
{
    private const float Fov = 28f, Aspect = 16f / 9f;
    private static readonly Basis View = CameraRig.Look(45f, 35f);

    /// <summary>Lage im Bild (−1..1) für die Perspektive.</summary>
    private static Vector2 Project(Vector3 p, Vector3 focus, float size)
    {
        var d = p - (focus + View.Z * CameraMath.Distance(size, Fov));
        float half = CameraMath.SizeAt(-d.Dot(View.Z), Fov) / 2f;
        return new Vector2(d.Dot(View.X) / (half * Aspect), d.Dot(View.Y) / half);
    }

    [Fact]
    public void Bildhoehe_am_Blickpunkt_ist_in_der_Perspektive_dieselbe()
    {
        var focus = new Vector3(3, 1, -2);
        Assert.Equal(1f, Project(focus + View.Y * 1.05f, focus, 2.1f).Y, 3);
    }

    [Theory]
    [InlineData(0.9f)]
    [InlineData(1.1f)]
    [InlineData(4f)]
    public void Zoom_laesst_den_Punkt_unter_dem_Zeiger_an_seinem_Platz(float factor)
    {
        var focus = new Vector3(3, 1, -2);
        var anchor = new Vector3(2.4f, 0.2f, -2.9f);
        var before = Project(anchor, focus, 2.1f);
        var after = Project(anchor, CameraMath.ZoomAbout(focus, anchor, factor), 2.1f * factor);
        Assert.True(before.DistanceTo(after) < 1e-3f, $"{before} → {after}");
    }

    [Fact]
    public void Gleiten_auf_eine_Hoehe_bleibt_auf_dem_Blickstrahl()
    {
        var p = new Vector3(1, 5, 1);
        var q = CameraMath.SlideTo(p, -View.Z, 2f);
        Assert.Equal(2f, q.Y, 4);
        Assert.True((q - p).Cross(View.Z).Length() < 1e-3f);
    }

    [Fact]
    public void Ganzer_Bau_liegt_im_freien_Teil_des_Bildes()
    {
        var free = new CameraMath.Frame(-0.4f, 0.95f, -0.75f, 0.85f);
        var points = new List<Vector3>();
        foreach (float x in new[] { -2f, 2.5f })
            foreach (float y in new[] { 0f, 1.6f })
                foreach (float z in new[] { -1.5f, 3f }) points.Add(new Vector3(x, y, z));
        var (focus, size) = CameraMath.Fit(points, View, Vector3.Zero, 2.1f, Fov, Aspect, free);
        foreach (var p in points)
        {
            var at = Project(p, focus, size);
            Assert.InRange(at.X, free.Left - 1e-3f, free.Right + 1e-3f);
            Assert.InRange(at.Y, free.Bottom - 1e-3f, free.Top + 1e-3f);
        }
        Assert.InRange(size, 2.1f, 12f); // nicht unnötig weit weg
    }

    [Fact]
    public void Passt_der_Bau_schon_bleibt_die_gewohnte_Sicht()
    {
        var focus = new Vector3(0, 0.3f, 0);
        var fit = CameraMath.Fit(new[] { Vector3.Zero, new Vector3(0.3f, 0.2f, 0) }, View, focus, 2.1f, Fov, Aspect, new CameraMath.Frame(-0.4f, 0.95f, -0.75f, 0.85f));
        Assert.Equal((focus, 2.1f), fit);
    }
}
