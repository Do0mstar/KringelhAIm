using Godot;
using Kringelheim.Game;

namespace Kringelheim.Game.Tests;

/// <summary>Querverbindung: Punkt am Holz, waagrecht, Überstand, krumme Äste.</summary>
public class SpanMathTests
{
    private static readonly Vector3[] Straight = { new(-0.5f, 0, 0), new(0.5f, 0, 0) };
    private static readonly Vector3[] Crooked = { new(-1.1f, 0, 0), new(-0.4f, 0.1f, 0), new(0.3f, 0.14f, 0.05f), new(1.1f, 0, 0) };

    [Fact]
    public void Punkt_am_Holz_liegt_unter_dem_Zeiger()
    {
        // Pfosten steht 5 m vor der Kamera, der Strahl geht in 1,2 m Höhe knapp daneben vorbei
        var p = SpanMath.AlongWood(new Vector3(0.05f, 1.2f, 5), Vector3.Forward, Vector3.Zero, new Vector3(0, 2, 0));
        Assert.Equal(1.2f, p.Y, 4);
        Assert.Equal(0f, p.X, 4);
        // über das Ende hinaus bleibt der Punkt am Ende
        Assert.Equal(2f, SpanMath.AlongWood(new Vector3(0, 3, 5), Vector3.Forward, Vector3.Zero, new Vector3(0, 2, 0)).Y, 4);
    }

    [Fact]
    public void Punkt_am_Holz_passt_auch_beim_schraegen_Blick_auf_ein_schraeges_Holz()
    {
        Vector3 a = new(0.3f, 0, -0.2f), b = new(0.8f, 1.9f, 0.4f);
        var on = a.Lerp(b, 0.37f);
        var eye = new Vector3(4, 5, 6);
        Assert.True(SpanMath.AlongWood(eye, on - eye, a, b).DistanceTo(on) < 1e-3f);
    }

    [Fact]
    public void Gleiche_Hoehe_am_schraegen_Pfosten()
    {
        var p = SpanMath.AtHeight(new Vector3(0, 0, 0), new Vector3(0.4f, 2, 0), 0.9f);
        Assert.Equal(0.9f, p!.Value.Y, 4);
        Assert.Equal(0.18f, p.Value.X, 4);
        Assert.Null(SpanMath.AtHeight(Vector3.Zero, Vector3.Up, 1.5f));
    }

    [Fact]
    public void Am_Pfosten_liegt_der_Balken_zur_Kamera_hin_auf_einem_Balken_oben()
    {
        var side = SpanMath.Side(Vector3.Right, Vector3.Up, new Vector3(0.2f, 0.5f, 1));
        Assert.True(side.IsEqualApprox(Vector3.Back));
        var top = SpanMath.Side(Vector3.Right, Vector3.Forward, new Vector3(0, -1, 1));
        Assert.True(top.IsEqualApprox(Vector3.Up));
    }

    [Fact]
    public void Ueberstand_ist_auf_beiden_Seiten_gleich()
    {
        var (u, v) = SpanMath.Fit(Straight, 0.7f, 0.04f)!.Value;
        Assert.Equal(0.15f, u, 3);
        Assert.Equal(0.85f, v, 3);
    }

    [Fact]
    public void Zu_kurz_wird_abgelehnt_und_nie_gedehnt()
    {
        Assert.Null(SpanMath.Fit(Straight, 0.95f, 0.04f));
        Assert.NotNull(SpanMath.Fit(Straight, 0.9f, 0.04f));
        Assert.Null(SpanMath.Reach(Straight, new Vector3(-0.5f, 0, 0), 0f, 1.2f));
    }

    [Theory]
    [InlineData(0.8f)]
    [InlineData(1.5f)]
    [InlineData(2.0f)]
    public void Krummer_Ast_beruehrt_beide_Punkte(float dist)
    {
        var (u, v) = SpanMath.Fit(Crooked, dist, 0.04f)!.Value;
        Vector3 p0 = SpanMath.At(Crooked, u), p1 = SpanMath.At(Crooked, v);
        var q0 = new Vector3(0.3f, 1.1f, -0.4f);
        var q1 = q0 + new Vector3(0.6f, 0f, 0.8f) * dist;
        var com = new Vector3(0, 0.08f, 0.02f);
        var pose = SpanMath.Pose(p0, p1, q0, q1, com);
        Assert.True((pose * p0).DistanceTo(q0) < 1e-3f);
        Assert.True((pose * p1).DistanceTo(q1) < 1e-3f);
        // reine Drehung, nichts gedehnt oder gespiegelt
        Assert.Equal(1f, pose.Basis.Determinant(), 3);
        Assert.Equal(SpanMath.Length(Crooked) - v, u, 2);
        // der Schwerpunkt hängt unter der Linie
        Assert.True((pose * com).Y < q0.Y);
    }

    [Fact]
    public void Lage_geht_auch_senkrecht()
    {
        var pose = SpanMath.Pose(Straight[0], Straight[1], Vector3.Zero, Vector3.Up, Vector3.Zero);
        Assert.True((pose * Straight[1]).DistanceTo(Vector3.Up) < 1e-3f);
        Assert.Equal(1f, pose.Basis.Determinant(), 3);
    }
}
