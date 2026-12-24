using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Auswertung;

/// <summary>Ergebnis eines Dorfjahrs für den Vergleich mit und ohne Töpferei.</summary>
/// <param name="ThirstyDays">Förmling-Tage mit großem Durst (stündlich gemessen, Durst ab <see cref="ThirstStats.Thirsty"/>).</param>
/// <param name="ThirstNotes">Chronik-Einträge „hat großen Durst“.</param>
public sealed record ToepferLauf(ulong Seed, bool Pottery, int PitField, int PitDistance, int Workshop, int Start, int End, int ThirstDeaths, int OtherDeaths,
    double ThirstyDays, int ThirstNotes, int Vessels, int FilledAtEnd, float Sips, float BestSkill, string Best, ulong Checksum);

/// <summary>
/// Vergleich (Töpfern): dieselbe Welt, ein Dorfjahr ab der Ankunft, einmal mit Lehmplatz, Töpfertisch und Feuerstelle,
/// einmal nur mit Tisch und Feuerstelle (ohne Lehm keine Schalen). Gemessen werden Durst-Tode und Durst in der Chronik.
/// </summary>
public static class ToepferVergleich
{
    public static ToepferLauf Run(int width, int height, ulong seed, int days, bool pottery, int warmupDays = 5)
    {
        var sim = SimulationSetup.CreateStandard(width, height, seed, migration: false);
        var w = sim.World;
        for (long i = 0; i < (long)warmupDays * w.Calendar.TicksPerDay; i++) sim.Step();
        SimulationSetup.Arrive(sim);
        w.Village.SetGatherGoal(w, "aeste", Lichtung.BranchTarget);
        w.Village.SetGatherGoal(w, "feldstein", Lichtung.StoneTarget);
        var (pit, shop) = Toepferei.Build(w, pit: pottery);
        var t = w.Terrain;
        int pitDistance = pit < 0 ? -1 : t.CoordOf(pit).DistanceTo(t.CoordOf(w.Village.StorageFields[0]));
        var members = w.Village.Members.ToList();
        int start = members.Count;
        int hour = Math.Max(1, w.Calendar.TicksPerDay / 24);
        double thirsty = 0;
        int notes = 0;
        long seen = w.Tick;
        for (long i = 0; i < (long)days * w.Calendar.TicksPerDay; i++)
        {
            sim.Step();
            // die Chronik hält nur die letzten Einträge: neue gleich mitzählen
            var c = w.Village.Chronicle;
            for (int k = c.Count - 1; k >= 0 && c[k].Tick > seen; k--) if (c[k].Text.EndsWith("hat großen Durst.")) notes++;
            if (c.Count > 0) seen = Math.Max(seen, c[^1].Tick);
            if (i % hour == 0) thirsty += w.Village.Members.Count(m => m.Alive && m.Thirst >= ThirstStats.Thirsty) / 24.0;
        }
        var best = members.MaxBy(m => m.PotterySkill)!;
        ulong sum = 17;
        foreach (var m in members) sum = sum * 31 + (ulong)m.Field + (ulong)BitConverter.SingleToInt32Bits(m.Thirst);
        return new ToepferLauf(seed, pottery, pit, pitDistance, shop, start, w.Village.Members.Count(m => m.Alive),
            members.Count(m => !m.Alive && m.Cause == DeathCause.Thirst), members.Count(m => !m.Alive && m.Cause != DeathCause.Thirst),
            thirsty, notes,
            w.Village.Vessels.Count, w.Village.Vessels.Count(x => x.Water > 0.5f), w.Village.VesselSips, best.PotterySkill,
            best.PotsMade == 0 ? "–" : $"{best.Name}: {best.PotsMade} Stück", sum);
    }
}
