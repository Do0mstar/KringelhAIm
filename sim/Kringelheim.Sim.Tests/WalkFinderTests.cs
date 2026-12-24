using System.Numerics;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Sim.Tests;

/// <summary>Worauf Förmlinge laufen können: Brücken, Rampen, Stockwerke aus frei gelegten Teilen.</summary>
public class WalkFinderTests
{
    [Fact]
    public void EineEinzelneStange_TraegtNiemanden_WieAuchImmerSieLiegt()
    {
        for (int i = 0; i < 40; i++)
        {
            float a = i * 0.13f, x = i * 0.017f;
            var way = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 0.8f;
            var at = new Vector3(x, 0.9f, x * 0.7f);
            Assert.DoesNotContain(WalkFinder.Find(new[] { CraftPart.Stick(1, at - way, at + way) }, (_, _) => 0f).Nodes, n => n.Deck);
        }
    }

    /// <summary>Belag aus Querstöcken entlang x von <paramref name="from"/> bis <paramref name="to"/>.</summary>
    public static List<CraftPart> Deck(int firstId, Vector3 from, Vector3 to, float spacing = 0.12f, float width = 0.6f)
    {
        var list = new List<CraftPart>();
        int n = (int)MathF.Round(Vector3.Distance(from, to) / spacing);
        for (int i = 0; i <= n; i++)
        {
            var at = Vector3.Lerp(from, to, i / (float)n);
            list.Add(CraftPart.Stick(firstId + i, at - new Vector3(0, 0, width / 2f), at + new Vector3(0, 0, width / 2f)));
        }
        return list;
    }

    /// <summary>Bach zwischen x = -1 und 1: dort trägt der Boden nicht.</summary>
    private static float? Brook(float x, float z) => MathF.Abs(x) < 1f ? null : 0f;

    private static List<Vector3> Way(WalkMap m, Vector3 from, Vector3 to) => m.Path(m.Nearest(from, 0.3f), m.Nearest(to, 0.3f));

    [Fact]
    public void Bruecke_FuehrtUeberDenBach_OhneSieGehtEsNicht()
    {
        var bridge = WalkFinder.Find(Deck(1, new(-1.3f, 0.1f, 0), new(1.3f, 0.1f, 0)), Brook);
        var way = Way(bridge, new(-1.6f, 0, 0), new(1.6f, 0, 0));
        Assert.NotEmpty(way);
        Assert.All(way.Where(p => MathF.Abs(p.X) < 0.9f), p => Assert.True(p.Y > 0.1f));
        Assert.Empty(Way(WalkFinder.Find(Deck(1, new(-1.3f, 0.1f, 0), new(0.2f, 0.1f, 0)), Brook), new(-1.6f, 0, 0), new(1.6f, 0, 0)));
    }

    [Fact]
    public void ZuGrosseLuecken_ZuSchmal_OderZuHoch_TraegtNicht()
    {
        List<Vector3> Over(List<CraftPart> parts) => Way(WalkFinder.Find(parts, Brook), new(-1.6f, 0, 0), new(1.6f, 0, 0));
        Assert.Empty(Over(Deck(1, new(-1.3f, 0.1f, 0), new(1.3f, 0.1f, 0), spacing: 0.4f)));
        Assert.Empty(Over(new List<CraftPart> { CraftPart.Stick(1, new(-1.4f, 0.1f, 0), new(1.4f, 0.1f, 0)) }));
        Assert.Empty(Over(Deck(1, new(-1.3f, 0.7f, 0), new(1.3f, 0.7f, 0))));
    }

    [Fact]
    public void Rampe_FuehrtInsObereStockwerk_UndDarunterGehtManHindurch()
    {
        var parts = Deck(1, new(0f, 1.0f, 0), new(1.5f, 1.0f, 0), width: 1.2f);
        var top = new Vector3(1f, 1.04f, 0);
        Assert.Empty(Way(WalkFinder.Find(parts, (_, _) => 0f), new(-1.7f, 0, 0), top));
        parts.AddRange(Deck(50, new(-1.6f, 0.05f, 0), new(-0.05f, 0.97f, 0)));
        var map = WalkFinder.Find(parts, (_, _) => 0f);
        Assert.NotEmpty(Way(map, new(-1.9f, 0, 0), top));
        Assert.NotEmpty(Way(map, new(1f, 0, 0.9f), new(1f, 0, 0))); // unter dem Boden geht man geduckt hindurch
    }

    [Fact]
    public void Reihenfolge_IstEgal()
    {
        var parts = Deck(1, new(-1.3f, 0.1f, 0), new(1.3f, 0.1f, 0));
        var a = WalkFinder.Find(parts, Brook);
        var b = WalkFinder.Find(Enumerable.Reverse(parts).ToList(), Brook);
        Assert.Equal(a.Nodes, b.Nodes);
    }
}
