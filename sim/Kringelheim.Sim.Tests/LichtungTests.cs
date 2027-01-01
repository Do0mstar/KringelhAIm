using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Tests;

/// <summary>Teststand „Lichtung“ (Meilenstein 1, Schritt 1): Äste und Feldsteine sammeln und ins Lager tragen.</summary>
public class LichtungTests
{
    [Fact]
    public void Lichtung_LaeuftBitgleich()
    {
        Assert.Equal(Lichtung.Run(5, 1f).Checksum, Lichtung.Run(5, 1f).Checksum);
        Assert.NotEqual(Lichtung.Run(5, 1f).Checksum, Lichtung.Run(6, 1f).Checksum);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void AesteUndFeldsteine_WerdenGesammeltUndInsLagerGetragen(ulong seed)
    {
        var r = Lichtung.Run(seed, 3f);
        // mehr, als anfangs herumlag (6 Äste, 3 Feldsteine): der Rest kommt aus dem Wald und vom Boden
        Assert.True(r.StoredOf("aeste") > 6f, $"Äste im Lager: {r.StoredOf("aeste")}");
        Assert.True(r.StoredOf("feldstein") > 3f, $"Feldsteine im Lager: {r.StoredOf("feldstein")}");
        // die herumliegenden Stapel sind ins Lager getragen, und über das Sammelziel hinaus wird nicht gesammelt
        Assert.Equal(0f, r.LooseOf("aeste"));
        Assert.Equal(0f, r.LooseOf("feldstein"));
        Assert.True(r.StoredOf("aeste") <= Lichtung.BranchTarget + GoodsCatalog.Get("aeste").Carry, $"Äste im Lager: {r.StoredOf("aeste")}");
        Assert.Equal(2, r.Alive);
    }

    [Fact]
    public void AesteAuflesen_FaelltKeineBaeume()
    {
        var r = Lichtung.Run(1, 3f);
        Assert.True(r.CanopyAfter < r.CanopyBefore);
        Assert.True(r.CanopyAfter > r.CanopyBefore * 0.999f, $"Gehölz {r.CanopyBefore} → {r.CanopyAfter}");
    }

    [Fact]
    public void Spielfigur_SammeltNichtVonSelbstFuerSammelziele()
    {
        var sim = Lichtung.Create(2);
        var w = sim.World;
        var player = w.Village.Player!;
        for (int i = 0; i < 2 * w.Calendar.TicksPerDay; i++)
        {
            sim.Step();
            Assert.Equal(-1, player.WorkGoal);
        }
    }

    [Fact]
    public void FesteJahreszeit_GiltAuchFuerChronikTicks()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        // Der normale Kalender steht am Tick 0 im Frühling; die Lichtung hält Sommer fest.
        Assert.Equal(Season.Spring, w.Calendar.DateAt(0).Season);
        var shown = w.DateAt(0);
        Assert.Equal(Season.Summer, shown.Season);
        Assert.Equal(w.Calendar.DaysPerSeason / 2, shown.DayOfSeason);
        Assert.Equal(shown, w.Date); // Tick 0: Kopfleiste und Chronik zeigen dasselbe
        // Eine Chronik-Zeile von Tick 0 bekommt dieselbe feste Jahreszeit wie die Kopfleiste
        w.Village.Record(0, "Test");
        Assert.Equal(shown.Season, w.DateAt(w.Village.Chronicle[^1].Tick).Season);
    }

    [Fact]
    public void Sammelziel_NurFuerSammelbareGueter_UndNullNimmtIhnZurueck()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        Assert.Null(w.Village.SetGatherGoal(w, "beeren", 10)); // Beeren pflückt man, sie haben keinen Fundort
        Assert.Equal(2, w.Village.GatherGoals.Count);
        Assert.Null(w.Village.SetGatherGoal(w, "aeste", 0));
        Assert.Single(w.Village.GatherGoals);
    }
}
