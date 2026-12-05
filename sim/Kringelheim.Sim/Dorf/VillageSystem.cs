using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Dorf;

/// <summary>
/// Hält das Heimatdorf auf Stand: bekanntes Gebiet um die Spielfigur, Vorräte im Lager, und die Chronik
/// (Jahreszeiten, Tode, Not der Förmlinge, leeres Lager).
/// </summary>
public sealed class VillageSystem : ISimSystem
{
    private readonly Dictionary<(Foermling, string), long> _lastNote = new();
    private bool _hadFood = true;
    private long _lastCold = long.MinValue / 2;

    public void Tick(World world)
    {
        var v = world.Village;
        if (!v.HasArrived) return;
        var t = world.Terrain;
        long tick = world.Tick;
        int day = world.Calendar.TicksPerDay;

        if (v.Player is { Alive: true } p && tick % 5 == 0) v.Reveal(t, p.Field, v.SightRadius);

        if (tick % 10 == 0)
        {
            v.StorageFood = world.Stacks.Total(v.StorageFields, g => g.IsFood);
            // mit Abstand zwischen leer und wieder gefüllt, damit die Chronik nicht flattert
            if (_hadFood && v.StorageFood < 0.5f && v.StorageFields.Count > 0)
            {
                v.Record(tick, "Im Lager ist nichts mehr zu essen.");
                _hadFood = false;
            }
            else if (!_hadFood && v.StorageFood >= 10f * Math.Max(1, v.Members.Count)) _hadFood = true;
        }

        var date = world.Date;
        if (date.IsNewDay && date.DayOfSeason == 0 && tick > 0) v.Record(tick, $"{SeasonName(date.Season)} beginnt.");

        for (int i = v.Members.Count - 1; i >= 0; i--)
        {
            var m = v.Members[i];
            if (!m.Alive)
            {
                v.Record(tick, $"{m.Name}{(m.IsPlayer ? ", die Spielfigur," : "")} ist {DeathText(m.Cause)}.");
                v.Members.RemoveAt(i);
                continue;
            }
            if (tick % 25 != 0) continue;
            if (m.Hunger > 0.75f) Note(v, m, tick, day, "hat großen Hunger");
            if (m.Thirst > 0.75f) Note(v, m, tick, day, "hat großen Durst");
        }

        // Kälte: ein Eintrag fürs ganze Dorf, sobald Förmlinge Schaden nehmen, höchstens einmal am Tag
        if (tick % 25 == 0 && tick - _lastCold >= day)
        {
            var cold = v.Members.Where(m => m.Alive && world.Ecology.Temperature[m.Field] < m.Species.ColdTolerance).Select(m => m.Name).ToList();
            if (cold.Count > 0)
            {
                _lastCold = tick;
                v.Record(tick, cold.Count == 1 ? $"{cold[0]} friert." : $"{string.Join(", ", cold.SkipLast(1))} und {cold[^1]} frieren.");
            }
        }
    }

    /// <summary>Höchstens einmal am Tag dieselbe Not eines Förmlings in die Chronik.</summary>
    private void Note(VillageState v, Foermling m, long tick, int ticksPerDay, string what)
    {
        if (_lastNote.TryGetValue((m, what), out long last) && tick - last < ticksPerDay) return;
        _lastNote[(m, what)] = tick;
        v.Record(tick, $"{m.Name} {what}.");
    }

    public static string SeasonName(Season s) => s switch
    {
        Season.Spring => "Der Frühling", Season.Summer => "Der Sommer", Season.Autumn => "Der Herbst", _ => "Der Winter",
    };

    public static string DeathText(DeathCause c) => c switch
    {
        DeathCause.Hunger => "verhungert", DeathCause.Thirst => "verdurstet", DeathCause.Cold => "erfroren",
        DeathCause.Age => "an Altersschwäche gestorben", DeathCause.Eaten => "von einem Raubtier getötet worden", _ => "gestorben",
    };
}
