using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Auswertung;

/// <summary>
/// Teststand „Runde am Feuer“ (Plan Beziehungen, Schritt 0): die Lichtung (<see cref="Lichtung"/>) mit der Spielfigur und
/// fünf Förmlingen von fester Persönlichkeit, einem brennenden Feuer und genug zu essen, um 17 Uhr. Gleicher Seed, gleicher Verlauf.
/// </summary>
public static class Runde
{
    public const float StartHour = 17f;

    /// <summary>Vorgegebene Persönlichkeit, damit sich Szenen gezielt auslösen lassen.</summary>
    public sealed record Person(string Name, float Courage, float Diligence, float Sociability);

    public static readonly IReadOnlyList<Person> Standard = new Person[]
    {
        new("Bero", 0.5f, 0.5f, 0.9f), new("Fenja", 0.8f, 0.4f, 0.7f), new("Kip", 0.2f, 0.3f, 0.6f),
        new("Tilda", 0.6f, 0.8f, 0.5f), new("Vera", 0.4f, 0.6f, 0.3f),
    };

    public static (Simulation Sim, Fire Fire) Create(ulong seed, double ticksPerSecond = 10, IReadOnlyList<Person>? people = null)
    {
        people ??= Standard;
        var sim = Lichtung.Create(seed, ticksPerSecond);
        var w = sim.World;
        var t = w.Terrain;
        int home = w.Village.StorageFields[0];
        // einen Förmling bringt die Lichtung mit
        for (int i = 1; i < people.Count; i++) sim.Creatures!.SpawnFoermling(w, t.NeighborIndices[home * 6 + i], people[i].Name);
        foreach (var (f, p) in w.Village.Members.Where(m => !m.IsPlayer).Zip(people))
            (f.Courage, f.Diligence, f.Sociability) = (p.Courage, p.Diligence, p.Sociability);
        foreach (var goal in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, goal.Good.Id, 0); // Feierabend

        var plot = Lichtung.PlanFireplace(w, field: home - 2 * Lichtung.Size + 1)!;
        foreach (var b in plot.Shapes.ToList()) { b.Delivered = b.Cost; w.Building.CompleteForm(w, plot, b); }
        while (w.TimeOfDay * 24f < StartHour) sim.Step();
        var fires = sim.Creatures!.Fires!;
        fires.FuelPerDay = 30f; // brennt bis spät in die Nacht, ohne dass jemand nachlegt
        fires.AddFuel(w, plot.Id, fires.MaxFuel);
        foreach (var f in w.Village.Members) (f.Hunger, f.Thirst, f.Tiredness, f.Carried, f.CarriedAmount) = (0.1f, 0.1f, 0.2f, null, 0f);
        return (sim, fires.FireOf(plot.Id)!);
    }
}
