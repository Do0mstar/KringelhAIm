using System.Numerics;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Auswertung;

/// <summary>
/// Teststand Töpfern: baut beim Lager, was ein Spieler basteln würde. Ein Lehmplatz am nächsten Lehmufer (drei steckende
/// Stöcke am Wasser, drei flache als Trittfläche) und auf einem freien Nachbarfeld des Lagers Töpfertisch (Steinplatte auf
/// zwei Steinen, Lehmklumpen darauf) und Feuerstelle (fünf Steine, drei Stöcke darin). Alle Förmlinge kennen die Orte,
/// als hätten sie beim Bauen zugesehen.
/// </summary>
public static class Toepferei
{
    /// <summary>So weit (Felder) vom Lager wird ein Lehmufer gesucht.</summary>
    public const int ClaySearch = 25;

    /// <param name="pit">Ohne Lehmplatz: Tisch und Feuer stehen, aber Lehm gibt es nicht.</param>
    /// <param name="forceClay">Liegt kein Lehmufer in Reichweite, wird das nächste Ufer zum Lehmufer (kleine Teststände).</param>
    /// <returns>Feld des Lehmplatzes (-1 ohne) und der Werkstatt (-1, wenn kein freies Feld da war).</returns>
    public static (int Pit, int Workshop) Build(World w, bool pit = true, bool forceClay = false)
    {
        var t = w.Terrain;
        var v = w.Village;
        int home = v.StorageFields.Count > 0 ? v.StorageFields[0] : -1;
        if (home < 0) return (-1, -1);
        var center = t.CoordOf(home);
        var sites = new List<CraftSite>();

        int workshop = -1;
        for (int d = 0; d < 6 && workshop < 0; d++)
        {
            int j = t.NeighborIndices[home * 6 + d];
            if (j >= 0 && w.Building.CanCraftOn(w, j) && w.Ecology.WaterDepth[j] <= 0.01f && t.Layers[j] == t.Layers[home] && !w.Building.IsClay(w, j)) workshop = j;
        }
        if (workshop >= 0 && w.Building.CommitCraft(w, workshop, new[] { workshop }, Workshop()) is { } ws) sites.Add(ws);
        else workshop = -1;

        int pitField = -1;
        if (pit)
        {
            var near = Enumerable.Range(0, t.FieldCount).Where(i => t.CoordOf(i).DistanceTo(center) <= ClaySearch && i != workshop && w.Building.CanCraftOn(w, i))
                .OrderBy(i => t.CoordOf(i).DistanceTo(center)).ThenBy(i => i).ToList();
            if (forceClay && !near.Any(i => w.Building.IsClay(w, i)) && near.FirstOrDefault(i => w.Ecology.WaterDepth[i] <= 0.01f && WaterNeighbor(w, i) >= 0, -1) is >= 0 and var bank)
                w.Building.SetClay(w, bank, true);
            // das erste Lehmufer, an dem die Reihe als Lehmplatz gilt
            foreach (int i in near.Where(i => w.Building.IsClay(w, i) && WaterNeighbor(w, i) >= 0))
            {
                if (w.Building.CommitCraft(w, i, new[] { i }, Pit(w, i)) is not { } ps) continue;
                if (ps.Spots.Any(s => s.Kind == SpotKind.ClayPit)) { sites.Add(ps); pitField = i; break; }
                w.Building.CommitCraft(w, i, new[] { i }, Array.Empty<CraftPart>());
            }
        }
        foreach (var m in v.Members)
            foreach (var s in sites) CreatureSystem.Remember(w, m, s);
        return (pitField, workshop);
    }

    private static int WaterNeighbor(World w, int field)
    {
        var t = w.Terrain;
        for (int d = 0; d < 6; d++)
        {
            int j = t.NeighborIndices[field * 6 + d];
            if (j >= 0 && (t.Layers[j] <= Welt.TerrainGrid.WaterLayer || w.Ecology.WaterDepth[j] > 0.05f || t.RiverBed[j])) return j;
        }
        return -1;
    }

    /// <summary>Lehmplatz auf einem Uferfeld: Reihe am Rand zum Wasser, Trittfläche auf der Landseite.</summary>
    public static List<CraftPart> Pit(World w, int field, bool footing = true, int sticks = 3)
    {
        var to = BuildingState.OffsetOf(w.Terrain, field, WaterNeighbor(w, field));
        var dir = Vector3.Normalize(to with { Y = 0 });
        var across = new Vector3(-dir.Z, 0, dir.X);
        var mid = dir * 1.0f;
        var parts = new List<CraftPart>();
        for (int k = 0; k < sticks; k++)
        {
            var foot = mid + across * (0.6f * k - 0.3f * (sticks - 1));
            parts.Add(CraftPart.Stick(k + 1, foot - Vector3.UnitY * 0.3f, foot + Vector3.UnitY * 0.9f, buried: true));
        }
        if (footing)
            for (int k = 0; k < 3; k++)
            {
                var c = mid - dir * (0.8f + 0.3f * k) + Vector3.UnitY * 0.04f;
                parts.Add(CraftPart.Stick(10 + k, c - across * 0.5f, c + across * 0.5f));
            }
        return parts;
    }

    /// <summary>Töpfertisch und Feuerstelle auf einem Feld.</summary>
    public static List<CraftPart> Workshop()
    {
        var parts = new List<CraftPart>
        {
            CraftPart.Stone(1, new Vector3(0.7f, 0.2f, -0.25f), 0.3f, 0.3f, 0.4f),
            CraftPart.Stone(2, new Vector3(0.7f, 0.2f, 0.25f), 0.3f, 0.3f, 0.4f),
            CraftPart.Stone(3, new Vector3(0.7f, 0.45f, 0f), 0.5f, 0.8f, 0.1f),
            CraftPart.Clay(4, new Vector3(0.7f, 0.62f, 0f)),
        };
        for (int k = 0; k < 5; k++)
        {
            float a = k * 2f * MathF.PI / 5f;
            parts.Add(CraftPart.Stone(10 + k, new Vector3(-0.6f + 0.5f * MathF.Cos(a), 0.09f, 0.5f * MathF.Sin(a))));
        }
        for (int k = 0; k < 3; k++)
            parts.Add(CraftPart.Stick(20 + k, new Vector3(-0.75f, 0.04f, -0.15f + 0.15f * k), new Vector3(-0.45f, 0.04f, -0.1f + 0.1f * k)));
        return parts;
    }
}
