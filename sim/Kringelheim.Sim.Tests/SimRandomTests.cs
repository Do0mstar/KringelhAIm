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
}
