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

    /// <summary>
    /// Adrians Vergleichsprofile (docs/beziehungsstern.md, 5), Reihenfolge wie <see cref="Feeling"/>: Romantik, Zuneigung,
    /// Vertrauen, Verbundenheit, Fürsorge, Respekt.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, float[] Star)> Profiles = new (string, float[])[]
    {
        ("Bester Freund", new float[] { 0, 95, 95, 90, 80, 65 }), ("Frisch verliebt", new float[] { 95, 75, 30, 10, 40, 60 }),
        ("Langjährige Partnerschaft", new float[] { 65, 85, 95, 100, 95, 80 }), ("Elternteil auf eigene Tochter", new float[] { 0, 95, 60, 100, 100, 40 }),
        ("Lehrling auf Mentor", new float[] { 0, 60, 85, 55, 20, 100 }), ("Respektierter Rivale", new float[] { 0, 15, 30, 35, 5, 95 }),
        ("Bruder nach schwerem Streit", new float[] { 0, 5, 15, 95, 70, 30 }), ("Entfremdeter Partner", new float[] { 10, 20, 5, 95, 60, 45 }),
    };

    /// <summary>Eine eigene Beziehung zu <paramref name="other"/> mit den Werten eines <see cref="Profiles">Vergleichsprofils</see>.</summary>
    public static Bond ProfileBond(string profile, string other)
    {
        var bond = new Bond(1, other, 0f, 0);
        bond.Set(0, Profiles.Single(p => p.Name == profile).Star);
        return bond;
    }

    /// <summary>
    /// Zum Ansehen des Sterns: Die Spielfigur empfindet für jeden Förmling eines der <see cref="Profiles"/>, hat mit ihm
    /// schon gegessen und geredet und ahnt nur einen Teil davon, wie er sie sieht.
    /// </summary>
    public static void GiveProfiles(World w)
    {
        if (w.Village.Player is not { } me) return;
        if (me.Action == Lebewesen.ActionKind.Sleep) me.Action = Lebewesen.ActionKind.Wander; // im Schlaf bekäme sie nichts mit
        var others = w.Village.Members.Where(m => m != me).ToList();
        for (int i = 0; i < others.Count; i++)
        {
            SocialSystem.BondTo(w, me, others[i]).Set(w.Tick, Profiles[i % Profiles.Count].Star);
            w.Village.Social.Report(w, EncounterKind.Meal, me, others[i]);
            if (i % 2 == 0) w.Village.Social.Report(w, EncounterKind.Gift, me, others[i]);
            else w.Village.Social.Report(w, EncounterKind.SkillShown, me, others[i], Skill.Fire);
        }
        if (others.Count > 1) w.Village.Social.Report(w, EncounterKind.Quarrel, others[0], others[1]);
    }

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
