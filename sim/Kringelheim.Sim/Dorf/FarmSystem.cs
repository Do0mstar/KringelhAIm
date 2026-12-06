using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Dorf;

/// <summary>
/// Pflegt die Äcker: auf gesäten Äckern wächst nur die angebaute Art (Unkraut und Schösslinge werden
/// entfernt), und die Pflege lässt sie zusätzlich wachsen, abhängig von Wärme und Feuchte.
/// Geht die Saat ein, etwa im Frost oder in der Dürre, muss neu gesät werden.
/// </summary>
public sealed class FarmSystem : ISimSystem
{
    public int Interval { get; set; } = 20;
    /// <summary>Unter dieser Dichte gilt die Saat als eingegangen.</summary>
    public float DeadBelow { get; set; } = 0.01f;
    /// <summary>Zusätzliches Wachstum je Tag durch Pflege (Gießen, Jäten), bei voller Wärme.</summary>
    public float TendGrowth { get; set; } = 0.35f;
    /// <summary>Auch bei unpassender Feuchte hält die Pflege so viel Wachstum (Gießen, Gräben).</summary>
    public float TendMoistureFloor { get; set; } = 0.35f;

    public void Tick(World world)
    {
        var v = world.Village;
        if (v.Farms.Count == 0 || world.Tick % Interval != 0) return;
        var eco = world.Ecology;
        float dt = world.Calendar.LifeFraction * Interval; // Lebensuhr: Wachstum und Absterben im Jahreszeiten-Takt
        foreach (var plot in v.Farms.Values)
        {
            if (plot.Stage != FarmStage.Sown) continue;
            int i = plot.Field;
            foreach (var pop in eco.Plants)
            {
                if (pop.Species.Id != plot.Crop) { pop.Density[i] = 0f; continue; }
                var s = pop.Species;
                float d = pop.Density[i];
                if (d < DeadBelow)
                {
                    pop.Density[i] = 0f; plot.Stage = FarmStage.Tilled; v.FarmVersion++;
                    if (world.Log.On(LogTopic.Acker)) world.Log.Write(world, LogTopic.Acker, $"Acker {i}: {s.Name} ist eingegangen (Feuchte {EventLog.Num(eco.Moisture[i])}, Temperatur {EventLog.Num(eco.MeanTemperature[i])})");
                    continue;
                }
                float warmth = Math.Clamp((eco.MeanTemperature[i] - s.MinTemp) / 0.3f, 0f, 1f);
                float fit = Math.Max(TendMoistureFloor, s.MoistureFit(eco.Moisture[i]));
                pop.Density[i] = Math.Min(1f, d + TendGrowth * warmth * fit * d * (1f - d) * dt);
            }
        }
    }
}
