using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// M1 Schritt 4: Feuer — eine fertige Feuerstelle zündet mit dem eingebauten Brennholz, verbrennt ihren Brennstoff,
/// glüht und geht ohne Nachlegen aus (Chronik); die Stärke wärmt das Feld; Nachlegen verlängert und entflammt.
/// </summary>
public class FeuerTests
{
    /// <summary>Lichtung mit Beispiel-Feuerstelle; hoher Verbrauch, damit ein Lauf kurz bleibt.</summary>
    private static (Simulation Sim, FireSystem Fire, FormPlot Plot) NewLichtung(ulong seed = 1, float fuelPerDay = 10f)
    {
        var sim = Lichtung.Create(seed);
        var plot = Lichtung.PlanFireplace(sim.World)!;
        var fire = sim.Systems.OfType<FireSystem>().First();
        fire.FuelPerDay = fuelPerDay;
        return (sim, fire, plot);
    }

    private static void RunDays(Simulation sim, float days)
    {
        long ticks = (long)(days * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++) sim.Step();
    }

    private static void UntilBuilt(Simulation sim, FormPlot plot)
    {
        for (int d = 0; d < 10 && !plot.Complete; d++) RunDays(sim, 1);
        Assert.True(plot.Complete, "Die Förmlinge bauen die Feuerstelle nicht fertig");
    }

    [Fact]
    public void Unversorgtes_FeuerGehtAusUndWaermtDasFeld()
    {
        var (a, fireA, plotA) = NewLichtung();
        var (b, _, _) = NewLichtung(); // dieselbe Lichtung ohne Feuerstelle
        UntilBuilt(a, plotA);
        var fire = fireA.FireOf(plotA.Id);
        Assert.NotNull(fire);
        Assert.True(fire.Lit);
        Assert.Contains(a.World.Ecology.HeatSources, h => h.Field == plotA.Field);

        // gleiche Zeit laufen lassen: am Feuer=wärmer als dieselbe Stelle ohne Feuer
        RunDays(a, 1);
        RunDays(b, 1);
        Assert.True(a.World.Ecology.Temperature[plotA.Field] > b.World.Ecology.Temperature[plotA.Field] + 0.05f,
            "Das Feuer wärmt sein Feld nicht");

        // ohne Nachlegen: 19 Äste bei 10 je Tag (gut 1,9 Tage) plus halbe Tag Glut, dann aus
        RunDays(a, 4);
        Assert.False(fire.Lit);
        Assert.DoesNotContain(a.World.Ecology.HeatSources, h => h.Field == plotA.Field);
        Assert.Contains(a.World.Village.Chronicle, e => e.Text.Contains("ist erloschen"));
    }

    [Fact]
    public void NachlaengernHaeltDasFeuerAmBrennen()
    {
        var (sim, fire, plot) = NewLichtung();
        UntilBuilt(sim, plot);
        RunDays(sim, 3); // 19 Äste bei 10 je Tag sind gut 1,9 Tage Brenndauer
        Assert.False(fire.FireOf(plot.Id)!.Lit);

        Assert.True(fire.AddFuel(sim.World, plot.Id, 25f));
        Assert.True(fire.FireOf(plot.Id)!.Lit);
        RunDays(sim, 2); // 25 Äste halten bei 10 je Tag länger als 2 Tage
        Assert.True(fire.FireOf(plot.Id)!.Lit);
    }

    [Fact]
    public void NachlaengernEntflammtEinErloschenesFeuer()
    {
        var (sim, fire, plot) = NewLichtung();
        UntilBuilt(sim, plot);
        RunDays(sim, 4);
        Assert.False(fire.FireOf(plot.Id)!.Lit);

        Assert.True(fire.AddFuel(sim.World, plot.Id, 5f));
        Assert.True(fire.FireOf(plot.Id)!.Lit);
        Assert.Contains(sim.World.Ecology.HeatSources, h => h.Field == plot.Field);
        Assert.Contains(sim.World.Village.Chronicle, e => e.Text.Contains("wieder entfacht"));
    }

    [Fact]
    public void BrennstoffBleibtUnterDerHoechstmenge()
    {
        var (sim, fire, plot) = NewLichtung();
        UntilBuilt(sim, plot);
        Assert.True(fire.AddFuel(sim.World, plot.Id, 1000f));
        Assert.Equal(fire.MaxFuel, fire.FireOf(plot.Id)!.Fuel);
    }

    [Fact]
    public void OhneBrennholzWirdKeinFeuer()
    {
        var sim = Lichtung.Create(1);
        var plot = Lichtung.PlanFireplace(sim.World, withFuel: false)!;
        Assert.False(plot.Planned); // die Regel „Brennholz im Ring“ fehlt: nicht fertig planbar
        RunDays(sim, 5);
        Assert.False(plot.Complete);
        Assert.Empty(sim.Systems.OfType<FireSystem>().First().Fires);
    }

    [Fact]
    public void FeuerIstDeterministisch()
    {
        (float Fuel, float Intensity, long Tick) Stand(ulong seed)
        {
            var (sim, fire, plot) = NewLichtung(seed);
            UntilBuilt(sim, plot);
            RunDays(sim, 6);
            var f = fire.FireOf(plot.Id);
            return (f?.Fuel ?? -1f, f?.Intensity ?? -1f, sim.World.Tick);
        }
        Assert.Equal(Stand(1), Stand(1));
    }
}