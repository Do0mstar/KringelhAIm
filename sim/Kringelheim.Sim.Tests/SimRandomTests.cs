using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>Zufallsströme: neue Systeme dürfen die Folgen bestehender nicht verschieben.</summary>
public class SimRandomTests
{
    [Fact]
    public void Derive_LiestKeinenAnderenStrom()
    {
        var a = new SimRandom(42);
        var b = new SimRandom(42);
        _ = SimRandom.Derive(42, 0xABCDUL).NextULong();
        Assert.Equal(a.NextULong(), b.NextULong());
        Assert.Equal(a.State, b.State);
    }

    [Fact]
    public void Derive_GleichesSalzGleicheFolge_AnderesSalzAndere()
    {
        Assert.Equal(SimRandom.Derive(7, 1).NextULong(), SimRandom.Derive(7, 1).NextULong());
        Assert.NotEqual(SimRandom.Derive(7, 1).NextULong(), SimRandom.Derive(7, 2).NextULong());
    }

    [Fact]
    public void Fork_RueckteDenElternstromWeiter()
    {
        // Darum gehört ein neues System nicht an einen Fork: Es verschiebt alle späteren Forks.
        var a = new SimRandom(42);
        var b = new SimRandom(42);
        _ = b.Fork(99);
        Assert.NotEqual(a.Fork(1).NextULong(), b.Fork(1).NextULong());
    }

    // Grundfunktionen: gleicher Seed => gleiche Folge, NextDouble und Range bleiben in ihrem Bereich.

    [Fact]
    public void NextULong_GleichesSalzGleicheFolge()
    {
        var a = new SimRandom(123456789);
        var b = new SimRandom(123456789);
        for (var i = 0; i < 1000; i++)
        {
            Assert.Equal(a.NextULong(), b.NextULong());
        }
        Assert.Equal(a.State, b.State);
    }

    [Fact]
    public void NextULong_AnderesSalzAndereFolge()
    {
        var a = new SimRandom(1);
        var b = new SimRandom(2);
        var folgenA = new ulong[1000];
        var folgenB = new ulong[1000];
        for (var i = 0; i < 1000; i++)
        {
            folgenA[i] = a.NextULong();
            folgenB[i] = b.NextULong();
        }
        Assert.NotEqual(folgenA[0], folgenB[0]);
        Assert.NotEqual(folgenA, folgenB);
    }

    [Fact]
    public void NextDouble_LiegtImmerIn0bis1()
    {
        var r = new SimRandom(42);
        for (var i = 0; i < 10_000; i++)
        {
            double d = r.NextDouble();
            Assert.True(d >= 0.0, $"NextDouble unter 0: {d}");
            Assert.True(d < 1.0, $"NextDouble bei oder über 1: {d}");
        }
    }

    [Fact]
    public void Range_LiegtImmerInMinBisMax()
    {
        var r = new SimRandom(42);
        var bereiche = new[] { (0, 5), (-3, 3), (7, 8), (100, 1000) };
        foreach (var (min, max) in bereiche)
        {
            for (var i = 0; i < 1000; i++)
            {
                int wert = r.Range(min, max);
                Assert.InRange(wert, min, max - 1);
            }
        }
    }

    [Fact]
    public void Range_KleinerBereichTrifftAlleWerte()
    {
        // Bereich 0–5: In 10 000 Ziehungen muss jeder Wert des Bereichs mindestens einmal vorkommen.
        var r = new SimRandom(42);
        var gesehen = new bool[5];
        for (var i = 0; i < 10_000; i++)
        {
            gesehen[r.Range(0, 5)] = true;
        }
        for (var wert = 0; wert < gesehen.Length; wert++)
        {
            Assert.True(gesehen[wert], $"Der Wert {wert} wurde in 10 000 Ziehungen nie gezogen.");
        }
    }

    [Fact]
    public void Range_UngueltigeGrenzenWerfen()
    {
        var r = new SimRandom(42);
        // Leerer Bereich: min == max.
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => r.Range(3, 3));
        Assert.Equal("maxExclusive", ex.ParamName);
        // Auch min > max ist ungültig.
        Assert.Throws<ArgumentOutOfRangeException>(() => r.Range(5, 3));
    }
}
