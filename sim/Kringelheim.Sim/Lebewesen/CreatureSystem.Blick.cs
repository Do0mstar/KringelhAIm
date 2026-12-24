using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Zusammensitzen am Feuer: Sitzplatz, Blick, Tagtraum und Bildblase (Plan Beziehungen, Schritt 1). Ändert weder
/// Bedürfnisse noch Wege und zieht aus einem eigenen Zufallsstrom, der Verlauf der Welt bleibt deshalb derselbe.
/// </summary>
public sealed partial class CreatureSystem
{
    private SimRandom? _gazeRng;

    /// <summary>So oft träumt jemand vor sich hin, statt ans Feuer oder zu den anderen zu schauen (Anteil).</summary>
    public float DreamShare { get; set; } = 0.15f;
    /// <summary>Über diesem Hunger oder Durst träumt niemand.</summary>
    public float DreamMaxNeed { get; set; } = 0.5f;

    private void Look(World world, Foermling f)
    {
        if (f.IsPlayer || f.Talk != null) return;
        if (f.Seat >= 0 && f.Action != ActionKind.Warm) (f.Seat, f.SeatFire) = (-1, 0);
        if (f.PictureUntil <= world.Tick) f.Picture = null;
        if (f.Action is ActionKind.Sleep or ActionKind.Flee or ActionKind.Alert)
        {
            f.Gaze = default;
            f.Picture = null;
            f.MissedArrival = -1;
            return;
        }
        if (world.Tick < f.GazeUntil) return;
        bool dreamt = f.Gaze.Kind == GazeKind.Dream;
        var rng = _gazeRng ??= SimRandom.Derive(world.Seed, 0xB11C_0001UL);
        if (f.Seat < 0)
        {
            f.MissedArrival = -1;
            f.Gaze = default;
            // im Vorbeigehen schaut man sich ab und zu an
            if (world.Tick % 5 == f.Id % 5 && rng.NextDouble() < 0.1f + 0.2f * f.Sociability
                && world.Village.Members.Find(m => m != f && m.Alive && NearTo(world, f, m, 2)) is { } other && PerceivesCreature(world, f, other, world.TimeOfDay))
                LookAt(world, f, new Gaze(GazeKind.Person, other.Id), rng.Range(2, 6));
            return;
        }
        // aus dem Traum erwacht: Da sitzt ja jemand, den er gar nicht kommen sah
        if (dreamt && f.MissedArrival >= 0)
        {
            int who = f.MissedArrival;
            f.MissedArrival = -1;
            if (world.Village.Members.Exists(m => m.Id == who && m.Alive && m.SeatFire == f.SeatFire && m.Seat >= 0))
            {
                LookAt(world, f, new Gaze(GazeKind.Person, who), rng.Range(6, 10));
                Show(world, f, new Picture(Sign.Question, who), 6);
                return;
            }
        }
        var others = world.Village.Members.Where(m => m != f && m.Alive && m.Seat >= 0 && m.SeatFire == f.SeatFire).ToList();
        double roll = rng.NextDouble();
        if (roll < DreamShare && !dreamt && f.Hunger < DreamMaxNeed && f.Thirst < DreamMaxNeed)
        {
            int ticks = rng.Range(10, 22);
            LookAt(world, f, new Gaze(GazeKind.Dream), ticks);
            Show(world, f, DreamOf(f, others, rng), ticks);
        }
        else if (others.Count > 0 && roll < DreamShare + 0.25f + 0.35f * f.Sociability)
            LookAt(world, f, new Gaze(GazeKind.Person, others[rng.Range(0, others.Count)].Id), rng.Range(3, 9));
        else
        {
            LookAt(world, f, new Gaze(GazeKind.Fire, f.TargetField), rng.Range(4, 11));
            if (f.Joy > 0.5f && rng.NextDouble() < 0.2) Show(world, f, new Picture(Sign.Note), 6); // summt vor sich hin
        }
    }

    /// <summary>Nur was er selbst kennt: jemanden aus der Runde, sein Bett, Essen, eine Melodie.</summary>
    private static Picture DreamOf(Foermling f, List<Foermling> others, SimRandom rng)
    {
        double roll = rng.NextDouble();
        if (f.Hunger > 0.3f && roll < 0.5) return new Picture(Sign.Food);
        if (f.OwnBed >= 0 && f.Tiredness > 0.4f && roll < 0.6) return new Picture(Sign.Bed);
        return others.Count > 0 && roll < 0.75 ? new Picture(Sign.None, others[rng.Range(0, others.Count)].Id) : new Picture(Sign.Note);
    }

    private static bool NearTo(World world, Foermling a, Foermling b, int fields) =>
        world.Terrain.CoordOf(a.Field).DistanceTo(world.Terrain.CoordOf(b.Field)) <= fields;

    private static void LookAt(World world, Foermling f, Gaze gaze, int ticks) => (f.Gaze, f.GazeUntil) = (gaze, world.Tick + ticks);

    private static void Show(World world, Foermling f, Picture picture, int ticks) => (f.Picture, f.PictureUntil) = (picture, world.Tick + ticks);

    /// <summary>Am Feuer angekommen: einen Platz nehmen und behalten, bis er geht. Wer schon sitzt und wach dabei ist, schaut kurz hin.</summary>
    private void TakeSeat(World world, Foermling f, Fire fire)
    {
        if (f.Seat >= 0 && f.SeatFire == fire.PlotId) return;
        (f.Seat, f.SeatFire) = (-1, 0);
        int seat = FireSeats.Choose(world, fire, f);
        if (seat < 0) return; // alles besetzt oder verbaut: er steht daneben
        (f.Seat, f.SeatFire) = (seat, fire.PlotId);
        f.GazeUntil = world.Tick; // gleich umschauen
        foreach (var m in world.Village.Members)
        {
            if (m == f || !m.Alive || m.Seat < 0 || m.SeatFire != fire.PlotId) continue;
            if (m.Gaze.Kind == GazeKind.Dream) m.MissedArrival = f.Id;
            else LookAt(world, m, new Gaze(GazeKind.Person, f.Id), 3 + m.Id % 4);
        }
        if (world.Log.On(LogTopic.Beziehung)) world.Log.Write(world, LogTopic.Beziehung, $"{Who(f)} setzt sich ans Feuer auf Feld {fire.Field}, Platz {seat}");
    }
}
