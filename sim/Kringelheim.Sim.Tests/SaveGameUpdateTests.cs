using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Ein Spielstand aus einem älteren Programm: Felder und Systeme sind dazugekommen oder weggefallen. Die Datei wird dafür
/// aus dem heutigen Stand geschrieben und in den Bytes umbenannt; für den Leser ist ein umbenanntes Feld eines, das
/// entfallen ist, und eines, das neu ist.
/// </summary>
public class SaveGameUpdateTests
{
    private static Simulation Reload(Simulation sim, params (string Old, string New)[] renames)
    {
        var bytes = WorldSnapshot.Dump(sim);
        foreach (var (old, now) in renames)
        {
            Assert.Equal(old.Length, now.Length); // die Länge steht vor dem Text
            byte[] a = System.Text.Encoding.UTF8.GetBytes(old), b = System.Text.Encoding.UTF8.GetBytes(now);
            int at = bytes.AsSpan().IndexOf(a);
            Assert.True(at >= 0, old + " steht nicht in der Datei");
            for (; at >= 0; at = bytes.AsSpan().IndexOf(a)) b.CopyTo(bytes, at);
        }
        var fresh = Auswertung.Lichtung.Create(sim.World.Seed);
        WorldSnapshot.ReadState(fresh, new BinaryReader(new MemoryStream(bytes)), strict: false);
        return fresh;
    }

    private static Simulation Played()
    {
        var sim = Auswertung.Lichtung.Create(3);
        for (int i = 0; i < 400; i++) sim.Step();
        return sim;
    }

    [Fact]
    public void NeuesFeld_BehaeltSeinenAnfangswert()
    {
        var sim = Played();
        foreach (var m in sim.World.Village.Members) { m.OwnBed = 42; m.Joy = 0.7f; }
        var loaded = Reload(sim, ("<OwnBed>k__BackingField", "<OwnXyz>k__BackingField"));
        Assert.All(loaded.World.Village.Members, m => Assert.Equal((-1, 0.7f), (m.OwnBed, m.Joy)));
        for (int i = 0; i < 300; i++) loaded.Step();
    }

    [Fact]
    public void EntfallenerTyp_WirdUeberlesen()
    {
        // Gedächtnis für Plätze: Feld und Typ heißen im alten Programm anders
        var sim = Played();
        Auswertung.Lichtung.BuildFireplace(sim.World);
        for (int i = 0; i < 300; i++) sim.Step();
        Assert.Contains(sim.World.Village.Members, m => m.KnownSpots.Count > 0);
        var loaded = Reload(sim, ("Foermling.Spots", "Foermling.Xpots"), ("Dorf.KnownSpot", "Dorf.KnownXyzt"));
        Assert.All(loaded.World.Village.Members, m => Assert.Empty(m.KnownSpots));
        for (int i = 0; i < 300; i++) loaded.Step();
    }

    [Fact]
    public void NeuesSystem_LaeuftMit()
    {
        var sim = Played();
        var old = new Simulation(sim.World, sim.TicksPerSecond) { Creatures = sim.Creatures, Statistics = sim.Statistics };
        foreach (var s in sim.Systems) if (s is not Bauen.CraftSystem) old.Add(s);
        var loaded = Reload(old);
        Assert.Equal(sim.Systems.Select(s => s.GetType()), loaded.Systems.Select(s => s.GetType()));
        for (int i = 0; i < 300; i++) loaded.Step();
    }

    [Fact]
    public void UmsortierteAufzaehlung_GehtNachNamen()
    {
        var sim = Played();
        sim.World.Village.Members[0].LastFun = Dorf.FunKind.Bed;
        // im alten Programm hieß der heutige Wert "Bed" noch anders: Er lässt sich nicht zuordnen und wird abgelehnt statt vertauscht
        var e = Assert.Throws<SnapshotMismatchException>(() => Reload(sim, ("BadBed", "BadXyz"), ("\u0003Bed", "\u0003Bxd")));
        Assert.Contains("FunKind.Bxd", e.Message);
    }

    [Fact]
    public void Schnappschuss_BleibtStreng()
    {
        var sim = Played();
        var bytes = WorldSnapshot.Dump(sim);
        int at = bytes.AsSpan().IndexOf("<OwnBed>"u8);
        bytes[at + 1] = (byte)'X';
        Assert.Throws<SnapshotMismatchException>(() => WorldSnapshot.ReadState(Auswertung.Lichtung.Create(3), new BinaryReader(new MemoryStream(bytes)), strict: true));
    }
}
