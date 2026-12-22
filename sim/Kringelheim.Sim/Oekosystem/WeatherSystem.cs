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

    /// <summary>Nur für den Teststand: klar, trocken und windstill, Temperatur genau nach Jahreszeit. Standard aus.</summary>
    public bool Fixed { get; set; }

    public void Tick(World world)
    {
        var date = world.Date;
        var w = world.Ecology.Weather;
        if (Fixed)
        {
            w.Kind = WeatherKind.Clear;
            w.Precipitation = w.Spell = w.WindStrength = w.Mist = 0f;
            w.Temperature = Calendar.SeasonalTemperature(date.YearFraction);
            return;
        }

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
        UpdateWind(world, w);
        UpdateMist(world, w);
    }

    private static readonly float[] SeasonWind = { 0.3f, 0.2f, 0.4f, 0.35f }; // Frühling, Sommer, Herbst, Winter
    private SimRandom? _windRng;

    /// <summary>
    /// Wind: stündlich wählt die Großwetterlage ein neues Ziel (Stärke um den Wert der Jahreszeit, Richtung dreht
    /// ein wenig); dazwischen gleitet der Wind jeden Tick dorthin, so frischt er auf und flaut ab statt zu springen.
    /// Herbst und Regen sind windiger. Eigener Zufall aus dem Seed, damit das übrige Wetter davon unberührt bleibt.
    /// Böen und das Wiegen im Einzelnen sind Sache der Darstellung; den Wind je Feld rechnet
    /// <see cref="WindSystem"/> (ADR 0011).
    /// </summary>
    private void UpdateWind(World world, WeatherState w)
    {
        int hour = Math.Max(1, world.Calendar.TicksPerDay / 24);
        if (world.Tick % hour == 0)
        {
            _windRng ??= SimRandom.Derive(world.Seed, 0x57494E44UL);
            float season = SeasonWind[(int)world.Date.Season] + (w.Precipitation > 0 ? 0.25f * w.Precipitation + 0.1f : 0f);
            float swing = (float)(_windRng.NextDouble() - 0.5) * 0.3f;
            _windTarget = Math.Clamp(_windTarget + (season - _windTarget) * 0.3f + swing, 0f, 1f);
            _windTargetDir += (float)(_windRng.NextDouble() - 0.5) * 0.5f;
        }
        // Gleiten: Zeitkonstante etwa zwei Stunden für die Stärke, drei für die Richtung
        float k = 1f / (2f * hour);
        w.WindStrength = Math.Clamp(w.WindStrength + (_windTarget - w.WindStrength) * k, 0f, 1f);
        float turn = MathF.IEEERemainder(_windTargetDir - w.WindDirection, 2f * MathF.PI);
        w.WindDirection = MathF.IEEERemainder(w.WindDirection + turn * k * 0.67f, 2f * MathF.PI);
    }

    private float _windTarget = 0.25f, _windTargetDir = 0.6f;

    /// <summary>
    /// Bodennebel: bildet sich in der Nacht, ist bei Sonnenaufgang am dichtesten und löst sich bis zum Vormittag auf.
    /// Dichter nach Regen und in feuchten Zeiten, schwächer bei Wind und Frost.
    /// </summary>
    private static void UpdateMist(World world, WeatherState w)
    {
        float tod = world.TimeOfDay;
        // Verlauf über den Tag: ab 22 Uhr langsam, Höhepunkt gegen 6 Uhr, bis 10 Uhr fort
        float night = tod >= 0.9f ? (tod - 0.9f) / 0.35f : tod < 0.25f ? (tod + 0.1f) / 0.35f : tod < 0.42f ? 1f - (tod - 0.25f) / 0.17f : 0f;
        night = Math.Clamp(night, 0f, 1f);
        float humid = Math.Clamp(0.45f + 0.35f * w.Spell + (w.Precipitation > 0 ? 0.3f : 0f), 0f, 1f);
        float calm = Math.Clamp(1f - 1.6f * w.WindStrength, 0f, 1f);
        float frost = w.Temperature < Calendar.FreezingPoint ? 0.5f : 1f;
        w.Mist = night * humid * calm * frost;
    }
}
