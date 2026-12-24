using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Töpfern (docs/plan-freies-basteln.md): Gefäße brennen im Feuer, solange es mit Flamme brennt, und gehen mit dem, der
/// sie trägt. Lässt er sie stehen (andere Handlung, tot), stehen sie, wo er war. Formen (<see cref="Form"/>) ruft das
/// Verhalten der Förmlinge; Größe und Schönheit hängen am Können, mit etwas eigenem Zufall (abgeleitet, ADR-Regel in
/// CLAUDE.md: verschiebt keine andere Zufallsfolge).
/// </summary>
public sealed class PotterySystem : ISimSystem
{
    /// <summary>So lange (Tage) muss ein Gefäß im brennenden Feuer stehen.</summary>
    public float FireDays { get; set; } = 0.15f;
    /// <summary>So viel vom Rest bis zum vollen Können lernt er mit jedem Gefäß.</summary>
    public float SkillGain { get; set; } = 0.12f;

    private readonly SimRandom _rng;

    public PotterySystem(ulong worldSeed) => _rng = SimRandom.Derive(worldSeed, 0x7097_7E21UL);

    public void Tick(World world)
    {
        var v = world.Village;
        if (v.Vessels.Count == 0) return;
        float dt = world.Calendar.DayFraction;
        foreach (var x in v.Vessels)
        {
            if (x.Carrier >= 0)
            {
                var m = v.Members.Find(f => f.Id == x.Carrier);
                if (m != null && m.Alive && m.Action == ActionKind.Potter) { x.Field = m.Field; continue; }
                if (m != null) x.Field = m.Field;
                x.Carrier = -1;
                v.VesselVersion++;
            }
            if (x.State != VesselState.Firing) continue;
            if (!world.Building.Fires.Any(f => f.Field == x.Field && f.Lit)) continue;
            x.Burnt += dt / FireDays;
            if (x.Burnt < 1f) continue;
            x.State = VesselState.Fired;
            v.VesselVersion++;
            string text = $"Im Feuer ist eine {x.Look}e {x.Name} von {x.Maker} gebrannt.";
            v.Record(world.Tick, text);
            if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, text);
        }
    }

    /// <summary>Formt aus einer Einheit Lehm ein Gefäß am Töpfertisch; der Töpfer lernt dabei.</summary>
    public Vessel Form(World world, Foermling f, int field)
    {
        float s = f.PotterySkill;
        float size = Math.Clamp(0.08f + 0.85f * s + 0.2f * ((float)_rng.NextDouble() - 0.5f), 0f, 1f);
        float beauty = Math.Clamp(0.05f + 0.9f * s + 0.3f * ((float)_rng.NextDouble() - 0.5f), 0f, 1f);
        var v = world.Village;
        var x = new Vessel { Id = v.NextVesselId++, Size = size, Beauty = beauty, Maker = f.Name, Field = field };
        v.Vessels.Add(x);
        v.VesselVersion++;
        f.PotterySkill = s + SkillGain * (1f - s);
        f.PotsMade++;
        return x;
    }

    /// <summary>Ein Zufallswurf fürs Töpfern (Steckenbleiben im Lehm).</summary>
    internal bool Chance(float p) => _rng.NextDouble() < p;
}
