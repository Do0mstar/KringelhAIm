using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Dorf;

/// <summary>
/// Die Ankunft: Spielfigur und eine Handvoll Förmlinge erreichen mit wenigen Stapeln die schon
/// eingependelte Welt. Ihr Ankunftsfeld wird das erste Lager; ringsum ist das Gebiet bekannt.
/// </summary>
public static class Arrival
{
    public static void Arrive(World world, CreatureSystem creatures, SimRandom rng)
    {
        var data = creatures.Villagers ?? throw new InvalidOperationException("Keine Förmling-Daten geladen.");
        var v = world.Village;
        if (v.HasArrived) return;
        var t = world.Terrain;
        int field = ChooseField(world, creatures, rng);

        var names = data.Names.OrderBy(_ => rng.NextDouble()).ToList();
        var player = creatures.SpawnFoermling(world, field, names[0], player: true);
        var others = new List<string>();
        var around = HexCoord.SpiralOffsets(2).Select(o => t.CoordOf(field) + o.Offset)
            .Where(h => t.InBounds(h.ToOffset().Col, h.ToOffset().Row))
            .Select(h => h.ToOffset().Row * t.Width + h.ToOffset().Col)
            .Where(j => j != field && Walkable(world, j)).ToList();
        for (int k = 0; k < data.Arrival.Foermlinge; k++)
        {
            int at = around.Count > 0 ? around[rng.Range(0, around.Count)] : field;
            others.Add(creatures.SpawnFoermling(world, at, names[(k + 1) % names.Count]).Name);
        }

        v.HasArrived = true;
        v.Reveal(t, field, v.SightRadius + 2);
        v.SetStorage(t, field, true);
        foreach (var (good, amount) in data.Arrival.Stacks) world.Stacks.Put(field, GoodsCatalog.Get(good), amount);
        v.StorageFood = world.Stacks.Total(v.StorageFields, g => g.IsFood);
        v.Record(world.Tick, $"Ankunft: {player.Name} kommt mit {string.Join(", ", others.SkipLast(1))} und {others[^1]} an.");
    }

    private static bool Walkable(World world, int j) =>
        world.Terrain.Layers[j] > TerrainGrid.WaterLayer && world.Ecology.WaterDepth[j] < 0.05f && !world.Building.IsBlocked(world.Terrain, j);

    /// <summary>
    /// Ein guter Ankunftsort: flach, mit Süßwasser und Beerensträuchern in der Nähe, nicht zu hoch, und nicht dort, wo
    /// Hochwasser hinkommt: Eine Flussebene kann zwei Jahre trocken bleiben (<see cref="Oekosystem.EcologyState.FloodFrequency"/>
    /// ist dann 0) und im dritten Frühling knietief unter Wasser stehen. Darum eine Stufe über Bächen und Teichen ringsum.
    /// Das Wasser soll auch im Sommer da sein: Bäche und flache Tümpel trocknen aus, tiefe Teiche nicht.
    /// </summary>
    /// <summary>Felder, die öfter als an diesem Anteil der Tage überflutet sind, kommen für die Ankunft nicht in Frage.</summary>
    public const float OftenFlooded = 0.05f;
    /// <summary>So weit reicht der Blick nach Bächen und Teichen, über denen der Platz liegen soll.</summary>
    public const int ValleyRadius = 8;
    /// <summary>Wasser ab dieser Tiefe (m) bleibt fast immer das ganze Jahr (gemessen über 60 Tage nach der Ankunft: 88 bis 100 %).</summary>
    public const float LastingDepth = 0.5f;

    /// <summary>Liegt das Feld wenigstens eine Schicht über allen Bachbetten und Teichen im Umkreis?</summary>
    public static bool AboveValley(World world, int field)
    {
        var t = world.Terrain;
        var origin = t.CoordOf(field);
        foreach (var (offset, _) in HexCoord.SpiralOffsets(ValleyRadius))
        {
            var (col, row) = (origin + offset).ToOffset();
            if (!t.InBounds(col, row)) continue;
            int j = row * t.Width + col;
            if (t.Layers[j] <= TerrainGrid.WaterLayer || t.Layers[j] < t.Layers[field]) continue; // Meer und tiefer Gelegenes stören nicht
            if (t.RiverBed[j] || world.Ecology.WaterDepth[j] >= 0.05f) return false;
        }
        return true;
    }

    public static int ChooseField(World world, CreatureSystem creatures, SimRandom rng)
    {
        var t = world.Terrain;
        var bushes = world.Ecology.Plant("beerenstrauch")?.Density;
        var floods = world.Ecology.FloodFrequency;
        var candidates = Enumerable.Range(0, t.FieldCount)
            .Where(i => Walkable(world, i) && t.Elevation(i) <= 0.45f && floods[i] < OftenFlooded).ToList();
        if (candidates.Count == 0) // Notfall: lieber ein nasser Ort als keiner
            candidates = Enumerable.Range(0, t.FieldCount).Where(i => Walkable(world, i) && t.Elevation(i) <= 0.45f).ToList();
        if (candidates.Count == 0) throw new InvalidOperationException("Kein Platz für die Ankunft.");
        int best = candidates[0];
        float bestScore = float.MinValue;
        for (int n = 0; n < Math.Min(400, candidates.Count); n++)
        {
            int i = candidates[rng.Range(0, candidates.Count)];
            var origin = t.CoordOf(i);
            float score = 0;
            bool water = false, lasting = false;
            foreach (var (offset, dist) in HexCoord.SpiralOffsets(6))
            {
                var (col, row) = (origin + offset).ToOffset();
                if (!t.InBounds(col, row)) continue;
                int j = row * t.Width + col;
                if (dist <= 2 && t.Layers[j] == t.Layers[i] && Walkable(world, j)) score += 1f; // flach
                if (dist <= 2 && t.Layers[j] > TerrainGrid.WaterLayer) score -= floods[j] * 20f; // oft überflutet
                if (bushes != null && dist <= 5) score += bushes[j] * 2f;
                if (!water && creatures.CanDrinkAt(world, j)) water = true;
                if (t.Layers[j] > TerrainGrid.WaterLayer && world.Ecology.WaterDepth[j] >= LastingDepth) lasting = true;
            }
            if (water) score += 12f;
            if (lasting) score += 12f;
            if (AboveValley(world, i)) score += 25f;
            score += (float)rng.NextDouble() * 2f;
            if (score > bestScore) { bestScore = score; best = i; }
        }
        return best;
    }
}
