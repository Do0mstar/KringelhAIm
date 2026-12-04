using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Temperatur je Feld: Lufttemperatur des Tages (Jahreszeit + Wetter) plus Tageslauf, minus Höhe,
/// plus nahe Wärmequellen. Felder folgen dem Zielwert träge; Wasser speichert Wärme länger als Land.
/// </summary>
public sealed class TemperatureSystem : ISimSystem
{
    public float DailySwing { get; set; } = 0.08f;     // ± um den Tagesmittelwert
    public float Lapse { get; set; } = 0.3f;           // Abkühlung von Küste bis Gipfel
    public float LandResponse { get; set; } = 12f;     // Angleichung pro Tag
    public float WaterResponse { get; set; } = 2f;
    public float HeatRadius { get; set; } = 3f;        // Felder

    public void Tick(World world)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        float dt = world.Calendar.DayFraction;
        float tod = world.Calendar.TimeOfDay(world.Tick);
        // wärmster Zeitpunkt am Nachmittag (ca. 15 Uhr), kältester vor Sonnenaufgang
        float diurnal = DailySwing * MathF.Cos(2 * MathF.PI * (tod - 0.625f));
        float air = eco.Weather.Temperature;
        float meanRate = Math.Min(1f, 1.5f * dt);

        for (int i = 0; i < t.FieldCount; i++)
        {
            bool wet = t.Layers[i] <= TerrainGrid.WaterLayer || eco.WaterDepth[i] > EcologyState.FloodDepth;
            float target = air + diurnal * (wet ? 0.3f : 1f) - Lapse * t.Elevation(i);
            float rate = Math.Min(1f, (wet ? WaterResponse : LandResponse) * dt);
            eco.Temperature[i] += (target - eco.Temperature[i]) * rate;
        }

        foreach (var (field, strength) in eco.HeatSources)
        {
            var c = t.CoordOf(field);
            int r = (int)MathF.Ceiling(HeatRadius);
            for (int dq = -r; dq <= r; dq++)
            for (int dr = Math.Max(-r, -dq - r); dr <= Math.Min(r, -dq + r); dr++)
            {
                var n = new HexCoord(c.Q + dq, c.R + dr);
                if (!t.InBounds(n)) continue;
                int dist = c.DistanceTo(n);
                var (col, row) = n.ToOffset();
                int j = row * t.Width + col;
                eco.Temperature[j] += strength * 0.3f * Math.Max(0f, 1f - dist / (HeatRadius + 1)) * Math.Min(1f, LandResponse * dt);
            }
        }

        for (int i = 0; i < t.FieldCount; i++)
        {
            eco.Temperature[i] = Math.Clamp(eco.Temperature[i], 0f, 1f);
            eco.MeanTemperature[i] += (eco.Temperature[i] - eco.MeanTemperature[i]) * meanRate;
        }
    }

    /// <summary>Startwerte ohne Einschwingen.</summary>
    public void Initialize(World world)
    {
        var eco = world.Ecology;
        for (int i = 0; i < world.Terrain.FieldCount; i++)
            eco.Temperature[i] = eco.MeanTemperature[i] =
                Math.Clamp(eco.Weather.Temperature - Lapse * world.Terrain.Elevation(i), 0f, 1f);
    }
}
