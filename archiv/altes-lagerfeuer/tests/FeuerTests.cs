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
        long max = 10L * sim.World.Calendar.TicksPerDay;
        for (long i = 0; i < max && !plot.Complete; i++) sim.Step();
        sim.Step(); // das Feuer zündet im Tick danach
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

        // ohne Nachlegen: 19 Äste bei 10 je Tag (gut 1,9 Tage) plus 2 Stunden Glut, dann aus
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

        Assert.Equal(25f, fire.AddFuel(sim.World, plot.Id, 25f));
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

        Assert.Equal(5f, fire.AddFuel(sim.World, plot.Id, 5f));
        Assert.True(fire.FireOf(plot.Id)!.Lit);
        Assert.Contains(sim.World.Ecology.HeatSources, h => h.Field == plot.Field);
        Assert.Contains(sim.World.Village.Chronicle, e => e.Text.Contains("wieder entfacht"));
    }

    [Fact]
    public void BrennstoffBleibtUnterDerHoechstmenge()
    {
        var (sim, fire, plot) = NewLichtung();
        UntilBuilt(sim, plot);
        Assert.True(fire.AddFuel(sim.World, plot.Id, 1000f) < 1000f);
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

    private static float AesteAuf(Simulation sim, int field) => sim.World.Stacks.Total(new[] { field }, g => g.Id == FireSystem.FuelGood);

    [Fact]
    public void Brennholz_EinAstHaeltEtwa20Minuten()
    {
        var (sim, fire, plot) = NewLichtung(1, 72f); // Vorgabe
        Assert.Equal(72f, new FireSystem().FuelPerDay);
        UntilBuilt(sim, plot);
        long built = sim.World.Tick;
        var f = fire.FireOf(plot.Id)!;
        Assert.True(f.Lit);
        long tpd = sim.World.Calendar.TicksPerDay;
        while (f.Lit) sim.Step();
        double stunden = 24.0 * (sim.World.Tick - built) / tpd;
        Assert.InRange(stunden, 5.0, 8.0); // 19 Äste zu je 20 Minuten: gut 6 Stunden

        // danach Glut: warm, aber ohne Flamme, und nach gut 2 Stunden aus
        Assert.True(f.Glow);
        Assert.True(f.Warm);
        Assert.Contains(sim.World.Ecology.HeatSources, h => h.Field == plot.Field);
        long glowStart = sim.World.Tick;
        while (f.Warm) sim.Step();
        Assert.InRange(24.0 * (sim.World.Tick - glowStart) / tpd, 1.0, 3.0);
    }

    [Fact]
    public void ErneutFertigPlanen_GibtKeinNeuesBrennholz()
    {
        var (sim, fire, plot) = NewLichtung();
        UntilBuilt(sim, plot);
        RunDays(sim, 4);
        Assert.False(fire.FireOf(plot.Id)!.Warm);

        plot.Reopen();
        sim.Step();
        Assert.True(plot.FinishPlanning());
        RunDays(sim, 0.2f);
        var f = fire.FireOf(plot.Id)!;
        Assert.False(f.Warm);
        Assert.Equal(0f, f.Fuel, 2);
    }

    [Fact]
    public void VerbranntesBrennholz_KommtBeimZuruecknehmenNichtWieder()
    {
        var (sim, fire, plot) = NewLichtung();
        UntilBuilt(sim, plot);
        RunDays(sim, 4); // alles verbrannt
        var holz = plot.Shapes.First(s => s.Material.Good == FireSystem.FuelGood);
        Assert.Equal(holz.Cost, holz.Spent, 2);
        float vorher = AesteAuf(sim, plot.Field);
        plot.Reopen();
        Assert.True(sim.World.Building.RemoveForm(sim.World, plot, holz.Id));
        Assert.Equal(vorher, AesteAuf(sim, plot.Field), 2);
    }

    [Fact]
    public void BrennholzIstErhalten_BisEsVerbrennt()
    {
        // Feuer brennt, dann wird der Bauraum entfernt: der unverbrannte Rest liegt als Stapel da
        var (sim, fire, plot) = NewLichtung();
        UntilBuilt(sim, plot);
        var f = fire.FireOf(plot.Id)!;
        float rest = f.Fuel;
        Assert.True(rest > 1f);
        float vorher = AesteAuf(sim, plot.Field);
        Assert.True(sim.World.Building.RemoveFormPlot(sim.World, plot.Field));
        sim.Step();
        Assert.Null(fire.FireOf(plot.Id));
        // Der Ast-Block selbst gibt nichts zurück (ist im Feuer), das Feuer gibt seinen Rest ab (minus ein Tick Brennen)
        Assert.InRange(AesteAuf(sim, plot.Field) - vorher, rest - 0.5f, rest + 0.01f);
    }

    [Fact]
    public void Feuer_LoeschtNurSeineEigeneWaermequelle()
    {
        var (sim, fire, plot) = NewLichtung();
        sim.World.Ecology.HeatSources.Add((plot.Field, 0.3f)); // z. B. ein Raum am selben Feld
        UntilBuilt(sim, plot);
        Assert.Equal(2, sim.World.Ecology.HeatSources.Count(h => h.Field == plot.Field));
        RunDays(sim, 4);
        Assert.False(fire.FireOf(plot.Id)!.Warm);
        Assert.Contains(sim.World.Ecology.HeatSources, h => h.Field == plot.Field && h.Strength == 0.3f);
    }

    [Fact]
    public void WiederInPlanung_RuhtDasFeuerMitSeinemBrennstoff()
    {
        var (sim, fire, plot) = NewLichtung();
        UntilBuilt(sim, plot);
        var f = fire.FireOf(plot.Id)!;
        plot.Reopen();
        sim.Step();
        float fuel = f.Fuel;
        Assert.False(f.Warm);
        RunDays(sim, 1);
        Assert.Equal(fuel, f.Fuel, 3);
        Assert.Equal(0f, fire.AddFuel(sim.World, plot.Id, 5f)); // nachlegen geht nur am fertigen Feuer
    }
}
