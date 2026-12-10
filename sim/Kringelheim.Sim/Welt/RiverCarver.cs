namespace Kringelheim.Sim.Welt;

/// <summary>
/// Schneidet beim Bau der Welt ein Flussnetz ins Gelände (ADR 0014): Wo genug Land oberhalb zu einem Feld abfließt
/// (Einzugsgebiet), liegt ein Bachbett eine Schicht unter dem Gelände. Das Bett fällt vom Ursprung bis zur Mündung
/// nie wieder an. Vorher werden alle Mulden bis zu ihrem Überlauf aufgefüllt, als hätte Wasser sie zugeschwemmt.
/// Im Spiel verändert die Erosion das Netz danach langsam weiter.
/// </summary>
public static class RiverCarver
{
    /// <summary>Einzugsgebiet in Feldern, ab dem ein Bachbett entsteht.</summary>
    public const float DefaultSourceArea = 40f;

    /// <summary>Schneidet die Bachbetten ein und merkt sich die Ursprünge in <see cref="TerrainGrid.RiverSources"/>.</summary>
    public static void Carve(TerrainGrid g, float sourceArea = DefaultSourceArea)
    {
        var layers = g.Layers;
        int n = g.FieldCount;
        // Mulden auffüllen: Wasser soll zu den Bächen laufen, statt in kleinen Senken als Pfütze liegen zu bleiben.
        // Teiche legt der Weltbau danach gezielt in die Bäche (HydrologySystem.DigPonds).
        var filled = g.Drainage;
        for (int i = 0; i < n; i++)
            if (layers[i] > TerrainGrid.WaterLayer && filled.Spill[i] > layers[i]) g.SetLayer(i, filled.Spill[i]);
        var drainage = g.Drainage;
        var area = drainage.Accumulate(i => layers[i] > TerrainGrid.WaterLayer ? 1f : 0f);
        var channel = new bool[n];
        var bed = new int[n];

        // Von der Mündung flussauf: jedes Bett liegt mindestens so hoch wie das Bett darunter.
        foreach (int i in drainage.Order)
        {
            if (layers[i] <= TerrainGrid.WaterLayer || area[i] < sourceArea) continue;
            int j = drainage.Downstream[i];
            int floor = j < 0 || layers[j] <= TerrainGrid.WaterLayer ? 1 : channel[j] ? bed[j] : layers[j];
            bed[i] = Math.Max(floor, Math.Max(1, layers[i] - 1));
            channel[i] = true;
        }

        g.RiverSources.Clear();
        var nb = g.NeighborIndices;
        foreach (int i in drainage.Order)
        {
            if (!channel[i]) continue;
            bool head = true;
            for (int d = 0; d < 6 && head; d++)
            {
                int j = nb[i * 6 + d];
                if (j >= 0 && channel[j] && drainage.Downstream[j] == i) head = false;
            }
            if (head) g.RiverSources.Add(i);
        }

        for (int i = 0; i < n; i++)
        {
            g.RiverBed[i] = channel[i];
            if (channel[i] && bed[i] != layers[i]) g.ChangeLayer(i, bed[i] - layers[i]);
        }
    }
}
