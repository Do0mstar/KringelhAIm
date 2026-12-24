using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>Die beigelegte Startwelt muss sich exakt so weiterentwickeln wie die gerechnete.</summary>
public class WorldSnapshotTests
{
    private static Simulation Fresh(ulong seed = 7) => SimulationSetup.CreateStandard(64, 48, seed);

    private static void Run(Simulation sim, int ticks) { for (int i = 0; i < ticks; i++) sim.Step(); }

    private static MemoryStream Save(Simulation sim)
    {
        var ms = new MemoryStream();
        WorldSnapshot.Save(sim, ms);
        ms.Position = 0;
        return ms;
    }

    [Fact]
    public void Geladen_LaeuftNachDerAnkunftBitgleichWeiter()
    {
        var original = Fresh();
        Run(original, 3000);
        var file = Save(original);
        var loaded = Fresh();
        Run(loaded, 40); // auch Reste eines anderen Stands müssen vollständig überschrieben werden
        WorldSnapshot.Load(loaded, file);
        Assert.Equal(WorldSnapshot.Dump(original), WorldSnapshot.Dump(loaded));

        foreach (var sim in new[] { original, loaded }) { SimulationSetup.Arrive(sim); Run(sim, 1500); }
        Assert.Equal(original.World.Checksum(), loaded.World.Checksum());
        // Nicht nur die Prüfsumme: jedes Feld jedes Objekts
        Assert.Equal(WorldSnapshot.Dump(original), WorldSnapshot.Dump(loaded));
    }

    [Fact]
    public void Kurven_LesenDenGeladenenBewuchs()
    {
        var original = Fresh();
        Run(original, 500);
        var loaded = Fresh();
        WorldSnapshot.Load(loaded, Save(original));
        foreach (var (a, b) in original.Statistics!.Series.Zip(loaded.Statistics!.Series))
            Assert.Equal(a.Read(original.World), b.Read(loaded.World));
        Assert.Contains(loaded.Statistics.Series, s => s.Group == "Bewuchs" && s.Read(loaded.World) > 0);
    }

    [Fact]
    public void AndereWeltOderKaputteDatei_WirdAbgelehnt()
    {
        var file = Save(Fresh());
        Assert.Throws<SnapshotMismatchException>(() => WorldSnapshot.Load(Fresh(8), file));
        var half = new MemoryStream(file.ToArray()[..(int)(file.Length / 2)]);
        Assert.ThrowsAny<Exception>(() => WorldSnapshot.Load(Fresh(), half));
    }

    [Fact]
    public void NachDerAnkunft_WirdNichtGespeichert()
    {
        var sim = Fresh();
        SimulationSetup.Arrive(sim);
        Assert.Throws<InvalidOperationException>(() => Save(sim));
    }
}
