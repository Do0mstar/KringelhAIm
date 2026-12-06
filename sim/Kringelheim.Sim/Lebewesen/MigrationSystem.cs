using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Zuwanderung vom Festland: Ist eine Art auf der Insel fast oder ganz verschwunden, kommt zu Beginn
/// einer Jahreszeit mit etwas Glück eine kleine Gruppe über die Küste (Vögel fliegen, andere schwimmen
/// oder treiben an). So bleibt die Artenvielfalt erhalten, und Zusammenbrüche werden zu Zyklen.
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

            // Ankunft an einem passenden Küstenfeld; die Gruppe verteilt sich um diesen Punkt
            var coast = Enumerable.Range(0, t.FieldCount)
                .Where(i => t.Layers[i] > TerrainGrid.WaterLayer && s.LivesAt(t.Elevation(i)) && IsCoast(t, i) && !world.Building.IsBlocked(t, i)).ToList();
            if (coast.Count == 0) // Art des Hügellands: landet irgendwo, wo sie leben kann
                coast = Enumerable.Range(0, t.FieldCount).Where(i => t.Layers[i] > TerrainGrid.WaterLayer && s.LivesAt(t.Elevation(i)) && !world.Building.IsBlocked(t, i)).ToList();
            if (coast.Count == 0) continue;
            int landing = coast[_rng.Range(0, coast.Count)];
            if (world.Log.On(LogTopic.Arten))
                world.Log.Write(world, LogTopic.Arten, $"Zuwanderung: {Math.Max(2, (int)MathF.Round(start * GroupShare))} × {s.Name} landen auf Feld {landing} (Bestand vorher {world.Creatures.Count(s.Id)})");
            int n = Math.Max(2, (int)MathF.Round(start * GroupShare));
            for (int k = 0; k < n; k++)
            {
                var c = _creatures.Spawn(world, s, landing, s.Maturity + (float)_rng.NextDouble() * s.MaxAge * 0.2f);
                world.Creatures.All.Add(c);
            }
            Arrivals++;
        }
    }

    private static bool IsCoast(TerrainGrid t, int i)
    {
        for (int d = 0; d < 6; d++)
        {
            int j = t.NeighborIndices[i * 6 + d];
            if (j < 0 || t.Layers[j] <= TerrainGrid.WaterLayer) return true;
        }
        return false;
    }

    private static int LandCount(TerrainGrid t)
    {
        int n = 0;
        for (int i = 0; i < t.FieldCount; i++) if (t.Layers[i] > TerrainGrid.WaterLayer) n++;
        return n;
    }
}
