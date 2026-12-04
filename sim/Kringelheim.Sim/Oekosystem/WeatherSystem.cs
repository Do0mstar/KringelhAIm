using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Würfelt jeden Morgen das Tageswetter aus. Die Regenwahrscheinlichkeit hängt von der Jahreszeit
/// und von einer langsam wandernden Großwetterlage ab, aus der Dürren und Regenzeiten entstehen.
/// </summary>
public sealed class WeatherSystem : ISimSystem
{
    private static readonly float[] RainChance = { 0.45f, 0.25f, 0.5f, 0.35f }; // Frühling, Sommer, Herbst, Winter
    private readonly SimRandom _rng;
    private float _dayOffset;

    public WeatherSystem(SimRandom rng) => _rng = rng;

    public void Tick(World world)
    {
        var date = world.Date;
        var w = world.Ecology.Weather;

        if (date.IsNewDay)
        {
            // Großwetterlage: träge Zufallswanderung in [-1, 1]
            w.Spell = Math.Clamp(w.Spell * 0.93f + (float)(_rng.NextDouble() - 0.5) * 0.35f, -1f, 1f);
            _dayOffset = (float)(_rng.NextDouble() - 0.5) * 0.12f + w.Spell * -0.04f;

            double roll = _rng.NextDouble();
            float chance = Math.Clamp(RainChance[(int)date.Season] * (1f + 0.9f * w.Spell), 0.02f, 0.95f);
            w.Precipitation = roll < chance ? 0.3f + 0.7f * (float)_rng.NextDouble() : 0f;
            w.Kind = w.Precipitation > 0 ? WeatherKind.Rain : roll < chance + 0.2 ? WeatherKind.Cloudy : WeatherKind.Clear;
        }

        w.Temperature = Math.Clamp(Calendar.SeasonalTemperature(date.YearFraction) + _dayOffset, 0f, 1f);
        if (w.Precipitation > 0)
            w.Kind = w.Temperature < Calendar.FreezingPoint ? WeatherKind.Snow : WeatherKind.Rain;
    }
}
