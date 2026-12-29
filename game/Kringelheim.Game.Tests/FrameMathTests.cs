using Kringelheim.Game;
using static Kringelheim.Game.FrameMath;

namespace Kringelheim.Game.Tests;

/// <summary>Regeln des Tragwerks: Halt, freie Strecke, Last, Streben.</summary>
public class FrameMathTests
{
    private static Member Post() => new(-1f, 1f, 0f, 0.04f, 40f, Ground: -0.7f);
    private static Member Beam(float len, float r = 0.04f) => new(-len / 2, len / 2, 1f, r, 40f);

    private static (List<Member>, List<Tie>) Bridge(float span)
    {
        float s = span / 2;
        var m = new List<Member> { Post(), Post(), Post(), Post(), Beam(span + 0.2f), Beam(span + 0.2f) };
        var t = new List<Tie> { new(4, -s, 0, 0), new(4, s, 1, 0), new(5, -s, 2, 0), new(5, s, 3, 0) };
        for (int i = 0; i < 7; i++)
        {
            float x = -s + span * (i + 1) / 8f;
            m.Add(Beam(0.8f, 0.025f));
            t.Add(new(m.Count - 1, -0.3f, 4, x));
            t.Add(new(m.Count - 1, 0.3f, 5, x));
        }
        return (m, t);
    }

    [Fact]
    public void Bruecke_mit_Stuetzen_haelt()
    {
        var (m, t) = Bridge(2.4f);
        var (r, tie) = Solve(m, t, Array.Empty<Load>());
        Assert.All(r, x => Assert.True(x.Holds && x.Use < 1f));
        Assert.All(tie, u => Assert.InRange(u, 0f, 0.99f));
    }

    [Fact]
    public void Zu_weit_ohne_Stuetze_ist_rot_und_eine_Stuetze_in_der_Mitte_hilft()
    {
        var m = new List<Member> { Post(), Post(), Beam(3.3f) };
        var t = new List<Tie> { new(2, -1.5f, 0, 0), new(2, 1.5f, 1, 0) };
        var r = Solve(m, t, Array.Empty<Load>()).Members[2];
        Assert.True(r.Use > 1f);
        Assert.Equal(Reason.Span, r.Why);
        m.Add(Post());
        t.Add(new(2, 0f, 3, 0));
        Assert.True(Solve(m, t, Array.Empty<Load>()).Members[2].Use < Warn);
    }

    [Fact]
    public void Ohne_Verbindung_zum_Boden_kein_Halt()
    {
        var m = new List<Member> { Post(), Beam(1f), Beam(1f) };
        var r = Solve(m, new List<Tie> { new(1, 0, 2, 0) }, Array.Empty<Load>()).Members;
        Assert.True(r[0].Holds);
        Assert.False(r[1].Holds || r[2].Holds);
    }

    [Fact]
    public void Gewicht_in_der_Mitte_bricht_den_Balken_irgendwann()
    {
        var (m, t) = Bridge(2f);
        Assert.True(Solve(m, t, new[] { new Load(4, 0f, 150f) }).Members[4].Use < 1f);
        var r = Solve(m, t, new[] { new Load(4, 0f, 900f) }).Members[4];
        Assert.True(r.Use > 1f);
        Assert.Equal(Reason.Load, r.Why);
    }

    /// <summary>Adrian, 29.12.2026: Querstreben machten die Brücke schlechter statt besser.</summary>
    [Theory]
    [InlineData(-1f)]
    [InlineData(0f)]
    [InlineData(0.6f)]
    public void Eine_Strebe_macht_den_Balken_nie_schwaecher(float where)
    {
        var (m, t) = Bridge(2.4f);
        var load = new[] { new Load(4, 0.2f, 200f) };
        float before = Solve(m, t, load).Members[4].Use;
        m.Add(new Member(-1f, 1f, 0.8f, 0.03f, 25f));
        t.Add(new(m.Count - 1, -0.9f, 0, -0.4f));
        t.Add(new(m.Count - 1, 0.9f, 4, where));
        Assert.True(Solve(m, t, load).Members[4].Use <= before + 1e-4f);
    }

    [Fact]
    public void Last_kommt_unten_vollstaendig_an()
    {
        var m = new List<Member> { Post(), Post(), Beam(2f) };
        var t = new List<Tie> { new(2, -1f, 0, 0), new(2, 1f, 1, 0) };
        var tie = Solve(m, t, new[] { new Load(2, 0.5f, 100f) }).TieUse;
        Assert.Equal(140f, tie.Sum() * TieForce, 1);
        Assert.True(tie[1] > tie[0]);
    }
}
