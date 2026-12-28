using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Tests;

/// <summary>Speichern, laden, weiterspielen: Der geladene Stand muss sich genauso weiterentwickeln wie der gespeicherte (ADR 0031).</summary>
public class SaveGameTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 20, 15, 0);

    private static void Run(Simulation sim, int ticks) { for (int i = 0; i < ticks; i++) sim.Step(); }

    private static MemoryStream Save(Simulation sim, byte[]? game = null)
    {
        var ms = new MemoryStream();
        SaveGame.Write(sim, ms, Now, game ?? Array.Empty<byte>());
        ms.Position = 0;
        return ms;
    }

    private static void LaeuftGleichWeiter(Simulation original, int ticks)
    {
        var loaded = SaveGame.Read(Save(original)).Sim;
        Assert.Equal(WorldSnapshot.Dump(original), WorldSnapshot.Dump(loaded));
        Run(original, ticks);
        Run(loaded, ticks);
        Assert.Equal(original.World.Checksum(), loaded.World.Checksum());
        Assert.Equal(WorldSnapshot.Dump(original), WorldSnapshot.Dump(loaded));
    }

    [Fact]
    public void InselMitDorf_LaeuftBitgleichWeiter()
    {
        var sim = SimulationSetup.CreateStandard(64, 48, 7);
        Run(sim, 1500);
        SimulationSetup.Arrive(sim);
        var v = sim.World.Village;
        v.SetGatherGoal(sim.World, "aeste", 30);
        foreach (int f in Enumerable.Range(0, sim.World.Terrain.FieldCount).Where(f => v.IsKnown(f) && !v.Storage[f]).Take(60)) v.PlanFarm(sim.World, f, "wildgetreide", 3);
        int dock = Enumerable.Range(0, sim.World.Terrain.FieldCount).FirstOrDefault(f => Boat.IsShore(sim.World, f) && v.IsKnown(f), -1);
        if (dock >= 0) v.PlanBoat(sim.World, dock, 3);
        Run(sim, 900);
        LaeuftGleichWeiter(sim, 1500);
    }

    [Fact]
    public void RundeAmFeuer_LaeuftBitgleichWeiter()
    {
        // Begegnungen, Erinnerungen, Gespräche und Sperrfristen sind mittendrin
        var (sim, _) = Runde.Create(11);
        Run(sim, 60);
        for (int i = 0; i < 400 && !sim.World.Village.Members.Exists(m => m.Talk != null); i++) sim.Step();
        Assert.Contains(sim.World.Village.Members, m => m.Talk != null);
        Assert.Contains(sim.World.Village.Members, m => m.Bonds.Count > 0);
        LaeuftGleichWeiter(sim, 1500);
    }

    [Fact]
    public void Toepferei_LaeuftBitgleichWeiter()
    {
        var sim = Lichtung.Create(3);
        Lichtung.AddAnimals(sim, 3);
        Lichtung.BuildFireplace(sim.World);
        sim.World.Stacks.Put(sim.World.Village.StorageFields[0], GoodsCatalog.Get("aeste"), 60f);
        Toepferei.Build(sim.World, forceClay: true);
        for (int i = 0; i < 4000 && sim.World.Village.Vessels.Count == 0; i++) sim.Step();
        Assert.NotEmpty(sim.World.Village.Vessels);
        LaeuftGleichWeiter(sim, 1000);
    }

    [Fact]
    public void KatalogeKommenAusDemProgramm()
    {
        var sim = Lichtung.Create(3);
        sim.World.Stacks.Put(5, GoodsCatalog.SeedOf(sim.World.Ecology.Plants[0].Species), 4);
        var loaded = SaveGame.Read(Save(sim)).Sim.World;
        Assert.Same(GoodsCatalog.SeedOf(loaded.Ecology.Plants[0].Species), loaded.Stacks.On(5).Single(s => s.Good.Id.StartsWith("saat_")).Good);
        Assert.Same(GoodsCatalog.Get("beeren"), loaded.Stacks.On(loaded.Village.StorageFields[0]).First(s => s.Good.Id == "beeren").Good);
        // Kein Katalogeintrag darf als Kopie im Spielstand landen
        string types = System.Text.Encoding.UTF8.GetString(WorldSnapshot.Dump(sim));
        foreach (var t in new[] { typeof(Good), typeof(Bauen.BuildMaterial), typeof(Bauen.Recipe) }) Assert.DoesNotContain(t.FullName + ", ", types);
    }

    [Fact]
    public void KopfUndSpielteil_KommenUnveraendertZurueck()
    {
        var sim = Lichtung.Create(3);
        Run(sim, 300);
        var file = Save(sim, new byte[] { 1, 2, 3 });
        var info = SaveGame.ReadInfo(file);
        Assert.Equal((WorldKind.Clearing, 3UL, sim.World.Tick, 2, Now), (info.Kind, info.Seed, info.Tick, info.Villagers, info.SavedAt));
        file.Position = 0;
        Assert.Equal(new byte[] { 1, 2, 3 }, SaveGame.Read(file).Game);
    }

    [Fact]
    public void KaputteDatei_WirdVerstaendlichAbgelehnt()
    {
        var bytes = Save(Lichtung.Create(3)).ToArray();
        Assert.Throws<SnapshotMismatchException>(() => SaveGame.Read(new MemoryStream(bytes[..(bytes.Length / 2)])));
        Assert.Throws<SnapshotMismatchException>(() => SaveGame.Read(new MemoryStream(bytes[..10])));
        Assert.Throws<SnapshotMismatchException>(() => SaveGame.ReadInfo(new MemoryStream(new byte[200])));
    }
}
