using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// M1 Schritt 6: Treffpunkt — Förmlinge kommen abends von selbst ans brennende Feuer, aber nur zu einem gesehenen oder
/// gemerkten (ADR 0020); die Wärme macht Freude, und Freude macht Lust aufs Bauen (Adrian).
/// </summary>
public class TreffpunktTests
{
    /// <summary>Lichtung mit einer sofort fertigen, brennenden Feuerstelle auf <paramref name="field"/> (Vorgabe: neben dem Lager).</summary>
    private static (Simulation Sim, FormPlot Plot) LitFire(int? field = null, ulong seed = 1)
    {
        var sim = Lichtung.Create(seed);
        var w = sim.World;
        var plot = Lichtung.PlanFireplace(w, field: field)!;
        foreach (var b in plot.Shapes.ToList()) { b.Delivered = b.Cost; w.Building.CompleteForm(w, plot, b); }
        Assert.True(plot.Complete);
        var fires = sim.Systems.OfType<FireSystem>().First();
        sim.Step();
        fires.AddFuel(w, plot.Id, 30f); // brennt die ganze Nacht
        return (sim, plot);
    }

    private static void RunUntilHour(Simulation sim, float hour)
    {
        var w = sim.World;
        while (MathF.Abs(w.Calendar.TimeOfDay(w.Tick) * 24f - hour) > 0.05f) sim.Step();
    }

    private static void RunHours(Simulation sim, float hours)
    {
        long ticks = (long)(hours / 24f * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++) sim.Step();
    }

    private static IEnumerable<Foermling> Others(World w) => w.Village.Members.Where(m => !m.IsPlayer && m.Alive);

    private static int Distance(World w, int a, int b) => w.Terrain.CoordOf(a).DistanceTo(w.Terrain.CoordOf(b));

    [Fact]
    public void Abends_KommenFoermlingeAnsBrennendeFeuer_UndFreuenSich()
    {
        var (sim, plot) = LitFire();
        var w = sim.World;
        RunUntilHour(sim, 17.5f);
        var fires = sim.Systems.OfType<FireSystem>().First();
        fires.AddFuel(w, plot.Id, 30f);
        bool warmed = false;
        long ticks = (long)(6.5f / 24f * w.Calendar.TicksPerDay); // bis kurz vor Mitternacht
        for (long i = 0; i < ticks && !warmed; i++)
        {
            sim.Step();
            warmed = Others(w).Any(f => f.Action == ActionKind.Warm && Distance(w, f.Field, plot.Field) <= 1 && f.Joy > 0.2f);
        }
        Assert.True(warmed, "Abends kommt niemand ans Feuer");
        Assert.All(Others(w), f => Assert.Equal(plot.Field, f.KnownFire));
    }

    [Fact]
    public void OhneFeuer_GehtNiemandHin()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        RunUntilHour(sim, 17.5f);
        RunHours(sim, 4f);
        Assert.All(w.Village.Members, f => Assert.NotEqual(ActionKind.Warm, f.Action));
        Assert.All(w.Village.Members, f => Assert.Equal(0f, f.Joy));
    }

    [Fact]
    public void EinUngesehenesFeuer_LocktNicht()
    {
        // Feuer am Rand der Lichtung, weit außerhalb der Sicht vom Lager aus (ADR 0020)
        var sim0 = Lichtung.Create(1);
        var w0 = sim0.World;
        int storage = w0.Village.StorageFields[0];
        int far = Enumerable.Range(0, w0.Terrain.FieldCount)
            .Where(i => Distance(w0, i, storage) >= 12 && w0.Building.CanPlanForms(w0, i))
            .OrderBy(i => Distance(w0, i, storage)).First();
        var (sim, plot) = LitFire(far);
        var w = sim.World;
        // die Förmlinge bleiben beim Lager: kein Sammelziel, das sie dorthin führt
        foreach (var goal in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, goal.Good.Id, 0);
        RunUntilHour(sim, 17.5f);
        long ticks = (long)(4f / 24f * w.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++)
        {
            sim.Step();
            foreach (var f in Others(w))
                if (f.Action == ActionKind.Warm) Assert.True(f.KnownFire >= 0, "geht zu einem Feuer, das er nie gesehen hat");
        }
        Assert.All(Others(w), f => Assert.True(f.KnownFire < 0 || Distance(w, f.Field, far) <= CreatureSystem.FireSightRange + 3));
    }

    [Fact]
    public void ErinnertesFeuerIstAus_ErVergisstEs()
    {
        var (sim, plot) = LitFire();
        var w = sim.World;
        var f = Others(w).First();
        // Feuer ausgehen lassen, aber er glaubt, es brennt noch (Erinnerung darf falsch sein)
        sim.Systems.OfType<FireSystem>().First().FuelPerDay = 1000f;
        RunHours(sim, 3f);
        Assert.False(sim.Systems.OfType<FireSystem>().First().FireOf(plot.Id)!.Warm);
        f.KnownFire = plot.Field;
        RunUntilHour(sim, 18f);
        RunHours(sim, 4f);
        Assert.Equal(-1, f.KnownFire);
        Assert.Equal(0f, f.Joy);
    }

    [Fact]
    public void Freude_MachtLustAufsBauen_UndKlingtAb()
    {
        var sim = Lichtung.Create(1);
        var f = Others(sim.World).First();
        var eval = new UtilityEvaluator();
        var p = new Perception { IsVillager = true, WorkField = 5, WorkUrgency = 2, Wakefulness = 1f, StorageField = -1, FireField = -1 };
        float ohne = eval.Score(f, ActionKind.Work, p);
        f.Joy = 1f;
        float mit = eval.Score(f, ActionKind.Work, p);
        Assert.True(mit >= ohne * 1.4f, $"Freude hilft nicht: {ohne} → {mit}");

        // ohne Feuer klingt sie ab: halb in einem Tag
        RunHours(sim, 24f);
        Assert.InRange(f.Joy, 0.4f, 0.6f);
    }

    [Fact]
    public void Treffpunkt_IstDeterministisch()
    {
        (int, float, long) Stand()
        {
            var (sim, _) = LitFire();
            RunUntilHour(sim, 20f);
            var w = sim.World;
            return (Others(w).Count(m => m.Action == ActionKind.Warm), Others(w).Sum(m => m.Joy), w.Tick);
        }
        Assert.Equal(Stand(), Stand());
    }
}
