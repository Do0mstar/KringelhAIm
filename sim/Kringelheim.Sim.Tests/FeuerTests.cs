using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// M1 Schritt 4: Feuer — angezündet verbrennt eine Feuerstelle die Stöcke im Ring und das mitgebrachte Holz, glüht und geht
/// ohne Nachlegen aus (Chronik); die Stärke wärmt das Feld; Nachlegen verlängert und entflammt.
/// </summary>
public class FeuerTests
{
    /// <summary>
    /// Lichtung mit brennender Feuerstelle: drei Stöcke (9 Ast-Einheiten) und <paramref name="wood"/> dazu. Ohne Förmlinge,
    /// damit niemand nachlegt.
    /// </summary>
    private static (Simulation Sim, FireSystem Fire, Spot Spot) Burning(float wood = 10f, float fuelPerDay = 10f)
    {
        var sim = Lichtung.Create(1);
        sim.World.Creatures.All.Clear();
        var fire = sim.Creatures!.Fires!;
        fire.FuelPerDay = fuelPerDay;
        var spot = Lichtung.BuildFireplace(sim.World)!;
        Assert.Equal(wood, fire.Kindle(sim.World, spot, wood));
        return (sim, fire, spot);
    }

    private static void RunDays(Simulation sim, float days)
    {
        long ticks = (long)(days * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++) sim.Step();
    }

    private static float Branches(Simulation sim, int field) => sim.World.Stacks.Total(new[] { field }, g => g.Id == FireSystem.FuelGood);

    /// <summary>Stellt die Teile der Feuerstelle neu hin; ohne Teile wird sie abgebaut.</summary>
    private static void Rebuild(World w, int field, List<CraftPart> parts) => w.Building.CommitCraft(w, field, new[] { field }, parts);

    [Fact]
    public void OhneAnzuenden_BrenntNichts()
    {
        var sim = Lichtung.Create(1);
        sim.World.Creatures.All.Clear();
        var spot = Lichtung.BuildFireplace(sim.World)!;
        RunDays(sim, 1);
        Assert.False(sim.Creatures!.Fires!.FireOf(spot.Id)!.Warm);
        Assert.Equal(3, FireSystem.SticksIn(spot));
    }

    [Fact]
    public void Unversorgtes_FeuerWaermtDasFeld_UndGehtAus()
    {
        var (a, fires, spot) = Burning();
        var b = Lichtung.Create(1); // dieselbe Lichtung ohne Feuerstelle
        b.World.Creatures.All.Clear();
        var fire = fires.FireOf(spot.Id)!;
        Assert.True(fire.Lit);
        Assert.Equal(19f, fire.Fuel);
        Assert.Contains(a.World.Ecology.HeatSources, h => h.Field == spot.Field);

        RunDays(a, 1);
        RunDays(b, 1);
        Assert.True(a.World.Ecology.Temperature[spot.Field] > b.World.Ecology.Temperature[spot.Field] + 0.05f, "Das Feuer wärmt sein Feld nicht");

        // ohne Nachlegen: 19 Äste bei 10 je Tag (gut 1,9 Tage) plus 2 Stunden Glut, dann aus
        RunDays(a, 2);
        Assert.False(fire.Warm);
        Assert.DoesNotContain(a.World.Ecology.HeatSources, h => h.Field == spot.Field);
        Assert.Contains(a.World.Village.Chronicle, e => e.Text.Contains("ist erloschen"));
    }

    [Fact]
    public void Nachlegen_EntflammtEinErloschenesFeuer_UndHaeltEsAmBrennen()
    {
        var (sim, fires, spot) = Burning();
        var fire = fires.FireOf(spot.Id)!;
        RunDays(sim, 3);
        Assert.False(fire.Warm);

        Assert.Equal(25f, fires.AddFuel(sim.World, spot.Id, 25f));
        Assert.True(fire.Lit);
        Assert.Contains(sim.World.Ecology.HeatSources, h => h.Field == spot.Field);
        RunDays(sim, 2); // 25 Äste halten bei 10 je Tag länger als 2 Tage
        Assert.True(fire.Lit);
    }

    [Fact]
    public void BrennstoffBleibtUnterDerHoechstmenge()
    {
        var (sim, fires, spot) = Burning();
        Assert.Equal(fires.MaxFuel - 19f, fires.AddFuel(sim.World, spot.Id, 1000f));
        Assert.Equal(fires.MaxFuel, fires.FireOf(spot.Id)!.Fuel);
    }

    [Fact]
    public void EinAstHaeltEtwa20Minuten_DanachGlut()
    {
        var (sim, fires, spot) = Burning(fuelPerDay: new FireSystem().FuelPerDay);
        Assert.Equal(72f, fires.FuelPerDay);
        var fire = fires.FireOf(spot.Id)!;
        double Hours(long since) => 24.0 * (sim.World.Tick - since) / sim.World.Calendar.TicksPerDay;
        long start = sim.World.Tick;
        while (fire.Lit) sim.Step();
        Assert.InRange(Hours(start), 5.0, 8.0); // 19 Äste zu je 20 Minuten: gut 6 Stunden

        // Glut: warm, aber ohne Flamme, und nach gut 2 Stunden aus
        Assert.True(fire.Glow);
        Assert.Contains(sim.World.Ecology.HeatSources, h => h.Field == spot.Field);
        long glow = sim.World.Tick;
        while (fire.Warm) sim.Step();
        Assert.InRange(Hours(glow), 1.0, 3.0);
    }

    [Fact]
    public void VerbrannteStoecke_BrennenNichtNocheinmal()
    {
        var (sim, fires, spot) = Burning(0f);
        RunDays(sim, 2);
        Assert.False(fires.FireOf(spot.Id)!.Warm);
        // im Baumodus nur bestätigt: dieselben Teile, dieselbe Feuerstelle
        Rebuild(sim.World, spot.Field, Lichtung.FireplaceParts());
        Assert.Same(spot, sim.World.Building.SpotById(spot.Id));
        Assert.Equal(0, FireSystem.SticksIn(spot));
        fires.Kindle(sim.World, spot, 0f);
        Assert.False(fires.FireOf(spot.Id)!.Warm);
    }

    [Fact]
    public void Abgebaut_BleibtDasUnverbrannteHolzLiegen()
    {
        var (sim, fires, spot) = Burning();
        float rest = fires.FireOf(spot.Id)!.Fuel, before = Branches(sim, spot.Field);
        Rebuild(sim.World, spot.Field, new());
        sim.Step();
        Assert.Null(fires.FireOf(spot.Id));
        Assert.Equal(rest, Branches(sim, spot.Field) - before, 2);
        Assert.DoesNotContain(sim.World.Ecology.HeatSources, h => h.Field == spot.Field);
    }

    [Fact]
    public void LaubZuNah_RuhtDasFeuerMitSeinemBrennstoff()
    {
        var (sim, fires, spot) = Burning();
        var parts = Lichtung.FireplaceParts();
        parts.Add(CraftPart.Leaves(50, new System.Numerics.Vector3(0, 0.9f, 0)));
        Rebuild(sim.World, spot.Field, parts);
        Assert.Equal("Laub zu nah am Feuer", spot.Shape.Problem);
        var fire = fires.FireOf(spot.Id)!;
        float fuel = fire.Fuel;
        RunDays(sim, 1);
        Assert.False(fire.Warm);
        Assert.Equal(fuel, fire.Fuel, 3);
        Assert.Equal(0f, fires.AddFuel(sim.World, spot.Id, 5f));
    }

    [Fact]
    public void Feuer_LoeschtNurSeineEigeneWaermequelle()
    {
        var (sim, fires, spot) = Burning();
        sim.World.Ecology.HeatSources.Add((spot.Field, 0.3f)); // z. B. ein Raum am selben Feld
        RunDays(sim, 3);
        Assert.False(fires.FireOf(spot.Id)!.Warm);
        Assert.Equal((spot.Field, 0.3f), Assert.Single(sim.World.Ecology.HeatSources, h => h.Field == spot.Field));
    }

    [Fact]
    public void FeuerIstDeterministisch()
    {
        (float, float) Stand()
        {
            var (sim, fires, spot) = Burning();
            RunDays(sim, 1.95f);
            var f = fires.FireOf(spot.Id)!;
            return (f.Fuel, f.Intensity);
        }
        Assert.Equal(Stand(), Stand());
    }
}
