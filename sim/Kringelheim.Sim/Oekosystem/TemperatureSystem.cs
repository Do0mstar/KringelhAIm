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

        Approach(t, eco, air, diurnal, dt, 0, t.FieldCount); // billig je Feld: verteilen lohnt nicht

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

        ClampAndAverage(eco, meanRate, 0, t.FieldCount);
    }

    /// <summary>Felder folgen dem Zielwert träge .</summary>
    private void Approach(TerrainGrid t, EcologyState eco, float air, float diurnal, float dt, int start, int end)
    {
        var layers = t.Layers;
        var water = eco.WaterDepth;
        var temperature = eco.Temperature;
        float lapse = Lapse;
        float wetRate = Math.Min(1f, WaterResponse * dt), dryRate = Math.Min(1f, LandResponse * dt);
        for (int i = start; i < end; i++)
        {
            bool wet = layers[i] <= TerrainGrid.WaterLayer || water[i] > EcologyState.FloodDepth;
            float target = air + diurnal * (wet ? 0.3f : 1f) - lapse * t.Elevation(i);
            float rate = wet ? wetRate : dryRate;
            temperature[i] += (target - temperature[i]) * rate;
        }
    }

    private static void ClampAndAverage(EcologyState eco, float meanRate, int start, int end)
    {
        var temperature = eco.Temperature;
        var mean = eco.MeanTemperature;
        for (int i = start; i < end; i++)
        {
            temperature[i] = Math.Clamp(temperature[i], 0f, 1f);
            mean[i] += (temperature[i] - mean[i]) * meanRate;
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
