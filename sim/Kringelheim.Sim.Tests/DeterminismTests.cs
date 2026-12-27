using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

[Collection("FieldParallel")]
public class DeterminismTests
{
    private static ulong Run(ulong seed, int ticks)
    {
        var sim = new Simulation(new World(48, 48, seed));
        for (int i = 0; i < ticks; i++) sim.Step();
        return sim.World.Checksum();
    }

    [Fact]
    public void MehrereKerne_RechnenBitgleichZuEinemKern()
    {
        // Groß genug, dass die Feldschleifen tatsächlich verteilt werden (FieldParallel)
        ulong RunWith(int threads)
        {
            int before = FieldParallel.MaxThreads;
            FieldParallel.MaxThreads = threads;
            try
            {
                var sim = Kringelheim.Sim.SimulationSetup.CreateStandard(96, 64, 7, demoBuildings: true);
                for (int i = 0; i < 1200; i++) sim.Step();
                return sim.World.Checksum();
            }
            finally { FieldParallel.MaxThreads = before; }
        }
        Assert.Equal(RunWith(1), RunWith(4));
    }

    [Fact]
    public void GleicherSeed_ErgibtGleicheWelt() => Assert.Equal(Run(42, 200), Run(42, 200));

    [Fact]
    public void AndererSeed_ErgibtAndereWelt() => Assert.NotEqual(Run(42, 0), Run(43, 0));

    [Fact]
    public void FesterZeitschritt_TicktUnabhaengigVonFrameRate()
    {
        var a = new Simulation(new World(8, 8, 1), ticksPerSecond: 10);
        var b = new Simulation(new World(8, 8, 1), ticksPerSecond: 10);
        for (int i = 0; i < 60; i++) a.Advance(1.0 / 60);   // 60 FPS, 1 s
        for (int i = 0; i < 144; i++) b.Advance(1.0 / 144); // 144 FPS, 1 s
        Assert.InRange(a.World.Tick, 9, 10);
        Assert.InRange(b.World.Tick, 9, 10);
    }
}
