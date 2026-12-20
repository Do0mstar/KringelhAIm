using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Reviermarken (ADR 0022): Markierende Arten setzen alle paar Stunden eine Marke am Boden, am Rand ihres Streifgebiets
/// doppelt. Artgenossen riechen fremde Marken an der Nase und drehen beim Umherziehen ab. Ob eine Marke fremd ist,
/// schätzt das Tier aus seinem Revierzentrum (Mitte der gemerkten Orte); die Schätzung darf falsch sein (ADR 0020).
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>Spielstunden zwischen zwei Marken.</summary>
    public float MarkIntervalHours { get; set; } = 2f;
    /// <summary>Marken innerhalb dieser Entfernung (Felder) vom eigenen Revierzentrum gelten als eigene.</summary>
    public int MarkHomeRadius { get; set; } = 6;
    /// <summary>Ab dieser Entfernung vom Revierzentrum markiert ein Tier doppelt (Rand des Streifgebiets).</summary>
    public int MarkEdgeFrom { get; set; } = 4;
    /// <summary>Ab dieser Stärke riecht ein Tier eine Marke.</summary>
    public float MarkNotice { get; set; } = 0.3f;

    private void Mark(World world, Creature c, float dt)
    {
        if (!c.IsAdult || c.Action == ActionKind.Sleep) return;
        c.MarkCooldown -= dt;
        if (c.MarkCooldown > 0f) return;
        c.MarkCooldown = MarkIntervalHours / 24f;
        var t = world.Terrain;
        bool edge = t.CoordOf(c.Field).DistanceTo(HomeOf(t, c)) >= MarkEdgeFrom;
        world.Scent.EmitMark(c.Field, world.Scent.MarkChannelOf(c.Species), edge ? 2f : 1f);
    }

    /// <summary>Revierzentrum: Mitte der gemerkten Orte, ohne Orte das eigene Feld.</summary>
    internal static HexCoord HomeOf(TerrainGrid t, Creature c)
    {
        var places = c.Places;
        if (places.Count == 0) return t.CoordOf(c.Field);
        float x = 0, y = 0;
        foreach (var pl in places) { var (px, py) = t.CoordOf(pl.Field).Center(); x += px; y += py; }
        return HexCoord.FromPoint(x / places.Count, y / places.Count);
    }

    /// <summary>Stärkste fremde Marke der eigenen Art an der Nase (eigenes Feld und Nachbarn), sonst -1.</summary>
    private (int Field, float Strength) ForeignMark(World world, Creature c)
    {
        var scent = world.Scent;
        int k = scent.MarkChannelOf(c.Species);
        if (k < 0) return (-1, 0f);
        var t = world.Terrain;
        var home = HomeOf(t, c);
        int best = -1;
        float strength = MarkNotice;
        for (int d = -1; d < 6; d++)
        {
            int j = d < 0 ? c.Field : t.NeighborIndices[c.Field * 6 + d];
            if (j < 0) continue;
            float v = scent.MarkAt(j, k);
            if (v < strength || t.CoordOf(j).DistanceTo(home) <= MarkHomeRadius) continue;
            best = j; strength = v;
        }
        return best < 0 ? (-1, 0f) : (best, strength);
    }
}
