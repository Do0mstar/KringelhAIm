using System.Numerics;
using Kringelheim.Game;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game.Tests;

/// <summary>Knete (ADR 0026): ducken unter Niedrigem, schmal werden zwischen Engem, das Volumen bleibt.</summary>
public class KneteTests
{
    private const float H = 0.8f, R = 0.34f;
    private static CraftPart Post(int id, float x) => CraftPart.Stick(id, new(x, 0, 0), new(x, 1.2f, 0));

    [Fact]
    public void ImFreien_BleibtErWieErIst() =>
        Assert.Equal(Knete.Squeeze.None, Knete.Fit(new[] { Post(1, 1.5f) }, Vector3.Zero, H, R));

    [Fact]
    public void UnterNiedrigerStange_DucktErSich()
    {
        var fit = Knete.Fit(new[] { CraftPart.Stick(1, new(-1, 0.6f, 0), new(1, 0.6f, 0)) }, Vector3.Zero, H, R);
        Assert.InRange(fit.Tall * H, 0.45f, 0.57f);
        Assert.Equal(1f, fit.Narrow);
    }

    [Fact]
    public void UnterBlaetterdach_DucktErSich_AberNichtAufDemBett()
    {
        Assert.InRange(Knete.Fit(new[] { CraftPart.Leaves(1, new(0, 0.6f, 0)) }, Vector3.Zero, H, R).Tall, 0.5f, 0.72f);
        Assert.Equal(1f, Knete.Fit(new[] { CraftPart.Leaves(1, new(0, 0.04f, 0)) }, Vector3.Zero, H, R).Tall);
    }

    [Fact]
    public void ZwischenZweiPfosten_WirdErSchmal_QuerZurLuecke()
    {
        var fit = Knete.Fit(new[] { Post(1, -0.25f), Post(2, 0.25f) }, Vector3.Zero, H, R);
        Assert.InRange(fit.Narrow * R, 0.15f, 0.21f);
        Assert.Equal(1f, MathF.Abs(fit.Side.X), 2);
        Assert.Equal(1f, fit.Tall);
    }

    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(0.5f, 1f)]
    [InlineData(1f, 0.5f)]
    [InlineData(0.7f, 0.8f)]
    public void DasVolumenBleibt(float tall, float narrow)
    {
        var (up, across, along) = Knete.Shape(tall, narrow);
        Assert.Equal(1f, up * across * along, 2);
        Assert.True(tall > 0.98f || up <= tall + 0.001f);
    }
}
