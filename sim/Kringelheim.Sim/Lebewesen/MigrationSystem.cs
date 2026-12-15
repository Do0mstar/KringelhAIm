using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Zuwanderung aus dem Umland: Ist eine Art in der Welt fast oder ganz verschwunden, kommt zu Beginn
/// einer Jahreszeit mit etwas Glück eine kleine Gruppe über einen offenen Kartenrand, hinter dem das Land
/// weitergeht. So bleibt die Artenvielfalt erhalten, und Zusammenbrüche werden zu Zyklen.
/// </summary>
public sealed class MigrationSystem : ISimSystem
{
    private readonly SimRandom _rng;
    private readonly CreatureSystem _creatures;
    private readonly IReadOnlyList<CreatureSpecies> _species;

    public MigrationSystem(SimRandom rng, CreatureSystem creatures, IReadOnlyList<CreatureSpecies> species)
    {
        _rng = rng;
        _creatures = creatures;
        _species = species;
    }

    /// <summary>Unter diesem Anteil des Startbestands gilt eine Art als fast verschwunden.</summary>
    public float RareShare { get; set; } = 0.1f;
    /// <summary>Chance je Jahreszeit, dass Zuwanderer ankommen.</summary>
    public float Chance { get; set; } = 0.5f;
    /// <summary>Größe der Gruppe als Anteil des Startbestands (mindestens ein Paar).</summary>
    public float GroupShare { get; set; } = 0.15f;

    public int Arrivals { get; private set; }

    public void Tick(World world)
    {
        var date = world.Date;
        if (!date.IsNewDay || date.DayOfSeason != 0 || date.Day == 0) return;
        var t = world.Terrain;
        float area = LandCount(t) / 2000f;

        foreach (var s in _species)
        {
            float start = s.Start * area;
            if (start <= 0 || world.Creatures.Count(s.Id) >= Math.Max(2f, start * RareShare)) continue;
            if (_rng.NextDouble() >= Chance) continue;

            // Ankunft an einem passenden Landfeld am Kartenrand; die Gruppe verteilt sich um diesen Punkt
            var entry = Enumerable.Range(0, t.FieldCount)
                .Where(i => t.Layers[i] > TerrainGrid.WaterLayer && s.LivesAt(t.Elevation(i)) && IsAtEdge(t, i) && !world.Building.IsBlocked(t, i)).ToList();
            if (entry.Count == 0) // Lebensraum reicht nicht bis an den Rand: kommt irgendwo an, wo die Art leben kann
                entry = Enumerable.Range(0, t.FieldCount).Where(i => t.Layers[i] > TerrainGrid.WaterLayer && s.LivesAt(t.Elevation(i)) && !world.Building.IsBlocked(t, i)).ToList();
            if (entry.Count == 0) continue;
            int landing = entry[_rng.Range(0, entry.Count)];
            if (world.Log.On(LogTopic.Arten))
                world.Log.Write(world, LogTopic.Arten, $"Zuwanderung: {Math.Max(2, (int)MathF.Round(start * GroupShare))} × {s.Name} kommen über den Rand auf Feld {landing} (Bestand vorher {world.Creatures.Count(s.Id)})");
            int n = Math.Max(2, (int)MathF.Round(start * GroupShare));
            for (int k = 0; k < n; k++)
            {
                var c = _creatures.Spawn(world, s, landing, s.Maturity + (float)_rng.NextDouble() * s.MaxAge * 0.2f);
                world.Creatures.All.Add(c);
            }
            Arrivals++;
            world.Creatures.ArrivalCounts[s.Id] = world.Creatures.ArrivalCounts.GetValueOrDefault(s.Id) + n;
        }
    }

    private static bool IsAtEdge(TerrainGrid t, int i)
    {
        for (int d = 0; d < 6; d++)
            if (t.NeighborIndices[i * 6 + d] < 0) return true;
        return false;
    }

    private static int LandCount(TerrainGrid t)
    {
        int n = 0;
        for (int i = 0; i < t.FieldCount; i++) if (t.Layers[i] > TerrainGrid.WaterLayer) n++;
        return n;
    }
}
