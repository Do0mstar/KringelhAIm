using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Auswertung;

/// <summary>
/// Schreibt die Übersicht ins Ereignis-Log: morgens Wetter und Tagesbilanz (Bestand je Art mit Geburten und Toden
/// seit gestern, Bewuchs, Lager), Aussterben und Wiederkehr einer Art, stündlich Hochwasser, und die Chronik des
/// Dorfs. Einzelereignisse (Tode, Entscheidungen, Bau, Äcker, Zuwanderung) schreiben die Systeme selbst.
/// Liest nur, verändert nichts; läuft als letztes System.
/// </summary>
public sealed class LogSystem : ISimSystem
{
    private readonly Dictionary<string, int> _lastCount = new();
    private readonly Dictionary<string, int> _lastBirths = new();
    private readonly Dictionary<string, int> _lastDeaths = new();
    private int _lastFlooded = -1;
    private ChronicleEntry? _lastChronicle;

    /// <summary>Ab dieser Wassertiefe (Einheiten) gilt ein Landfeld als überflutet.</summary>
    public float FloodDepth { get; set; } = 0.15f;

    public void Tick(World world)
    {
        var log = world.Log;
        if (log.Sink == null) return;
        var date = world.Date;
        int hour = Math.Max(1, world.Calendar.TicksPerDay / 24);

        if (log.On(LogTopic.Dorf)) MirrorChronicle(world);
        if (world.Tick % hour == 0 && log.On(LogTopic.Wasser)) Flood(world, date.IsNewDay);
        if (!date.IsNewDay) return;
        if (log.On(LogTopic.Wetter)) Weather(world);
        if (log.On(LogTopic.Bilanz) || log.On(LogTopic.Arten)) Balance(world);
        log.Flush();
    }

    private static void Weather(World world)
    {
        var w = world.Ecology.Weather;
        world.Log.Write(world, LogTopic.Wetter,
            $"{w.Kind switch { WeatherKind.Rain => "Regen", WeatherKind.Snow => "Schnee", WeatherKind.Cloudy => "bewölkt", _ => "klar" }}, {EventLog.Num(EcologyState.ToCelsius(w.Temperature), "0")} °C, Niederschlag {EventLog.Num(w.Precipitation)}, " +
            $"Wind {EventLog.Num(w.WindStrength * WindProfile.StormSpeed, "0.0")} m/s (Land {EventLog.Num(LandWind(world), "0.0")} m/s in 2 m) Richtung {EventLog.Num(w.WindDirection * 180f / MathF.PI, "0")}°, Nebel {EventLog.Num(w.Mist)}" +
            (w.IsDrought ? ", Dürre" : "") + (w.IsRainySeason ? ", Regenzeit" : ""));
    }

    /// <summary>Mittlerer Wind über Land in 2 m Höhe.</summary>
    private static float LandWind(World world)
    {
        var t = world.Terrain;
        float sum = 0; int n = 0;
        for (int i = 0; i < t.FieldCount; i++)
            if (t.Layers[i] > Welt.TerrainGrid.WaterLayer) { sum += world.Ecology.Wind[i]; n++; }
        return n > 0 ? sum / n : 0f;
    }

    private void Balance(World world)
    {
        var cs = world.Creatures;
        var counts = new Dictionary<string, (string Name, int N)>();
        foreach (var c in cs.All)
        {
            if (!c.Alive || c is Foermling) continue;
            counts[c.Species.Id] = counts.TryGetValue(c.Species.Id, out var had) ? (had.Name, had.N + 1) : (c.Species.Name, 1);
        }
        var deaths = new Dictionary<string, int>();
        foreach (var ((species, _), n) in cs.DeathCounts) deaths[species] = deaths.GetValueOrDefault(species) + n;

        // Arten, die es gibt oder gab
        foreach (var id in _lastCount.Keys.Where(k => !counts.ContainsKey(k)).ToList()) counts[id] = (NameOf(world, id), 0);
        var parts = new List<string>();
        foreach (var (id, (name, n)) in counts.OrderBy(k => k.Key))
        {
            int born = cs.BirthCounts.GetValueOrDefault(id) - _lastBirths.GetValueOrDefault(id);
            int died = deaths.GetValueOrDefault(id) - _lastDeaths.GetValueOrDefault(id);
            parts.Add($"{name} {n} (+{born}/−{died})");
            if (_lastCount.TryGetValue(id, out int before) && world.Log.On(LogTopic.Arten))
            {
                if (before > 0 && n == 0) world.Log.Write(world, LogTopic.Arten, $"{name} ist ausgestorben (gestern noch {before}). Tode zuletzt: {RecentCauses(cs, id)}");
                else if (before == 0 && n > 0) world.Log.Write(world, LogTopic.Arten, $"{name} ist wieder da ({n})");
            }
            _lastCount[id] = n;
            _lastBirths[id] = cs.BirthCounts.GetValueOrDefault(id);
            _lastDeaths[id] = deaths.GetValueOrDefault(id);
        }
        if (!world.Log.On(LogTopic.Bilanz)) return;
        world.Log.Write(world, LogTopic.Bilanz, "Tiere: " + string.Join(", ", parts));
        world.Log.Write(world, LogTopic.Bilanz, "Bewuchs: " + string.Join(", ",
            world.Ecology.Plants.Select(p => $"{p.Species.Name} {EventLog.Num(p.Density.Sum(), "0")}")));
        var v = world.Village;
        if (v.Members.Count > 0)
            world.Log.Write(world, LogTopic.Bilanz, $"Dorf: {v.Members.Count} Förmlinge, Essbares im Lager {EventLog.Num(v.StorageFood, "0")}, " +
                $"Äcker {v.Farms.Count} ({v.Farms.Values.Count(f => f.Stage == FarmStage.Sown)} gesät), Baupläne {world.Building.Plans.Count()}");
    }

    private static string NameOf(World world, string id) =>
        world.Creatures.RecentDeaths.FirstOrDefault(c => c.Species.Id == id)?.Species.Name ?? id;

    private static string RecentCauses(CreatureState cs, string id) =>
        string.Join(", ", cs.RecentDeaths.Where(c => c.Species.Id == id).Take(5).Select(c => c.Cause.ToString())) is { Length: > 0 } s ? s : "unbekannt";

    /// <summary>Überflutete Landfelder: meldet, wenn sich die Zahl deutlich ändert, und einmal am Tag.</summary>
    private void Flood(World world, bool daily)
    {
        var t = world.Terrain;
        var depth = world.Ecology.WaterDepth;
        int flooded = 0;
        float max = 0f;
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer || depth[i] < FloodDepth) continue;
            flooded++;
            max = Math.Max(max, depth[i]);
        }
        int change = flooded - Math.Max(0, _lastFlooded);
        bool big = _lastFlooded >= 0 && Math.Abs(change) >= Math.Max(10, _lastFlooded / 4);
        if (!big && !(daily && flooded > 0) && _lastFlooded >= 0) return;
        string trend = !big ? "" : change > 0 ? " · Wasser steigt" : " · Wasser fällt";
        world.Log.Write(world, LogTopic.Wasser, $"{flooded} Landfelder überflutet (tiefste Stelle {EventLog.Num(max)}){trend}");
        _lastFlooded = flooded;
    }

    private void MirrorChronicle(World world)
    {
        var list = world.Village.Chronicle;
        if (list.Count == 0 || ReferenceEquals(list[^1], _lastChronicle)) return;
        int start = _lastChronicle == null ? 0 : list.LastIndexOf(_lastChronicle) + 1;
        for (int i = start; i < list.Count; i++) world.Log.Write(world, LogTopic.Dorf, "Chronik: " + list[i].Text);
        _lastChronicle = list[^1];
    }
}
