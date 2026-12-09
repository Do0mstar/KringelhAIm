using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Auswertung;

/// <summary>Ergebnis einer Hochwasser-Messung (siehe <see cref="FloodSurvey"/>).</summary>
public sealed record FloodReport(
    ulong Seed, int Days, float RainPerYear, int Layer1Fields,
    float PeakLayer1, float PeakLayer2, float MeanLayer1, float OftenLayer1, float OftenLayer2,
    float DrinkableSummer, float DrinkableAll, float ArrivalFlooded, float ArrivalAreaFlooded, int RiverBedFields = 0);

/// <summary>
/// Misst Hochwasser ohne Bildschirm: einmal am Tag, welcher Anteil der Landfelder je Schicht mehr als
/// <see cref="Depth"/> Wasser trägt, wie oft jedes Feld nass ist, und wie viele Felder Trinkwasser bieten.
/// Bachbetten aus dem Weltbau (ADR 0014) zählen nicht zu den Schichten: Dass sie Wasser führen, ist kein Hochwasser.
/// Liest nur, verändert nichts.
/// </summary>
public sealed class FloodSurvey
{
    /// <summary>Ab dieser Wassertiefe (Schichthöhen, also etwa m) zählt ein Landfeld als überflutet, wie im Ereignis-Log.</summary>
    public float Depth { get; init; } = 0.15f;
    /// <summary>Ab dieser Wassertiefe ist ein Feld eine Trinkstelle (wie <c>CreatureSystem.DrinkDepth</c>).</summary>
    public float DrinkDepth { get; init; } = 0.01f;

    private int[] _floodedDays = Array.Empty<int>();
    private int _days, _summerDays;
    private float _peak1, _peak2, _sum1, _drinkSummer, _drinkAll, _rain;

    /// <summary>Wie oft jedes Feld bisher überflutet war (Anteil der gemessenen Tage).</summary>
    public float FloodedShare(int field) => _days == 0 ? 0f : (float)_floodedDays[field] / _days;

    /// <summary>Einmal am Tag aufrufen. <paramref name="rainDepth"/>: Schichthöhen je Tag bei vollem Regen.</summary>
    public void Sample(World world, float rainDepth)
    {
        var t = world.Terrain;
        var w = world.Ecology.WaterDepth;
        int n = t.FieldCount;
        if (_floodedDays.Length != n) _floodedDays = new int[n];
        int land = 0, l1 = 0, l2 = 0, f1 = 0, f2 = 0, drink = 0;
        for (int i = 0; i < n; i++)
        {
            int layer = t.Layers[i];
            if (layer <= TerrainGrid.WaterLayer) continue;
            land++;
            if (w[i] > DrinkDepth) drink++;
            bool flooded = w[i] > Depth;
            if (flooded) _floodedDays[i]++;
            if (t.RiverBed[i]) continue;
            if (layer == 1) { l1++; if (flooded) f1++; }
            else if (layer == 2) { l2++; if (flooded) f2++; }
        }
        _days++;
        float s1 = l1 == 0 ? 0 : (float)f1 / l1, s2 = l2 == 0 ? 0 : (float)f2 / l2;
        _peak1 = Math.Max(_peak1, s1);
        _peak2 = Math.Max(_peak2, s2);
        _sum1 += s1;
        float d = land == 0 ? 0 : (float)drink / land;
        _drinkAll += d;
        if (world.Date.Season == Season.Summer) { _drinkSummer += d; _summerDays++; }
        var weather = world.Ecology.Weather;
        if (weather.Kind == WeatherKind.Rain) _rain += weather.Precipitation * rainDepth;
    }

    /// <summary>Fasst zusammen; <paramref name="arrivalField"/> ist der Ort, den die Ankunft jetzt wählen würde.</summary>
    public FloodReport Report(World world, int arrivalField)
    {
        var t = world.Terrain;
        int l1 = 0, l2 = 0, o1 = 0, o2 = 0;
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.RiverBed[i]) continue;
            bool often = _floodedDays[i] * 2 > _days;
            if (t.Layers[i] == 1) { l1++; if (often) o1++; }
            else if (t.Layers[i] == 2) { l2++; if (often) o2++; }
        }
        float area = 0; int areaCount = 0;
        if (arrivalField >= 0)
            foreach (var h in t.CoordOf(arrivalField).Spiral(2))
            {
                var (col, row) = h.ToOffset();
                if (!t.InBounds(col, row)) continue;
                area += FloodedShare(row * t.Width + col);
                areaCount++;
            }
        return new FloodReport(world.Seed, _days, _rain * world.Calendar.DaysPerYear / Math.Max(1, _days), l1,
            _peak1, _peak2, _days == 0 ? 0 : _sum1 / _days,
            l1 == 0 ? 0 : (float)o1 / l1, l2 == 0 ? 0 : (float)o2 / l2,
            _summerDays == 0 ? 0 : _drinkSummer / _summerDays, _days == 0 ? 0 : _drinkAll / _days,
            arrivalField < 0 ? 0 : FloodedShare(arrivalField), areaCount == 0 ? 0 : area / areaCount,
            t.RiverBed.Count(b => b));
    }
}
