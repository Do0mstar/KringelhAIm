namespace Kringelheim.Sim.Welt;

/// <summary>
/// Abflussrichtung je Feld (ADR 0014): Jedes Landfeld zeigt auf einen Nachbarn, über den sein Wasser zum Meer oder zum
/// Kartenrand gelangt. Gerechnet per Priority-Flood von den Ausgängen (Meer, Landrand) aus: Das Wasser nimmt den
/// tiefsten Weg; auf Ebenen läuft es zum nächsten Ausgang der Ebene, Senken laufen über ihren tiefsten Rand über.
/// Gleichstände entscheidet ein fester Zufall je Feld, damit Rinnen auf Ebenen nicht schnurgerade laufen
/// und dieselbe Welt immer dieselben Rinnen bekommt.
///
/// <see cref="Tilt"/> ist die Feinhöhe innerhalb der Schicht (0..1): die Lage des Felds im rohen Höhenverlauf
/// (<see cref="TerrainGrid.Relief"/>), wo nötig um wenige Millimeter je Feld angehoben, damit jede Ebene zu ihrem Ausgang
/// hin fällt. Das Wasser sieht sie als Teil der Oberfläche und fließt dadurch auch dort ab, wo alle Felder auf derselben
/// Schicht liegen. In Senken unter dem Überlauf bleibt sie 0, dort entstehen weiter Teiche.
/// </summary>
public sealed class DrainageMap
{
    /// <summary>Kleinstes Gefälle je Schritt über eine Ebene, in Schichthöhen (etwa m); ein fester Zufall legt bis zu
    /// noch einmal so viel drauf.</summary>
    public const float MinStep = 0.003f;
    /// <summary>Höchste Feinhöhe: bleibt unter einer Schicht, damit die Reihenfolge der Schichten gilt.</summary>
    public const float MaxTilt = 0.9f;

    private DrainageMap(int n)
    {
        Downstream = new int[n];
        Tilt = new float[n];
        Spill = new int[n];
        Order = new int[n];
    }

    /// <summary>Nachbarfeld, in das das Wasser abfließt; -1 = Ausgang (Meer oder Kartenrand) oder selbst Meer.</summary>
    public int[] Downstream { get; }
    /// <summary>Feinhöhe innerhalb der Schicht (Schichthöhen, 0..<see cref="MaxTilt"/>), 0 im Meer und in Senken.</summary>
    public float[] Tilt { get; }
    /// <summary>Schicht, bis zu der sich Wasser auf dem Feld stauen kann, bevor es abfließt (≥ Schicht des Felds).</summary>
    public int[] Spill { get; }
    /// <summary>Alle Felder in der Reihenfolge der Flutung: jedes Feld steht hinter dem Feld, in das es abfließt.</summary>
    public int[] Order { get; }
    /// <summary>Stand des Geländes (<see cref="TerrainGrid.Version"/>), für den die Karte gerechnet wurde.</summary>
    public int Version { get; private set; }

    /// <summary>Liegt das Feld in einer Senke, in der sich Wasser staut?</summary>
    public bool IsPit(TerrainGrid t, int i) => Spill[i] > t.Layers[i];

    /// <summary>Rechnet die Abflussrichtungen für das Gelände; <paramref name="salt"/> bestimmt die Gleichstände.</summary>
    public static DrainageMap Compute(TerrainGrid t, ulong salt)
    {
        var map = new DrainageMap(t.FieldCount);
        map.Recompute(t, salt);
        return map;
    }

    /// <summary>Rechnet neu, falls sich das Gelände seit der letzten Rechnung geändert hat.</summary>
    public void Update(TerrainGrid t, ulong salt)
    {
        if (Version != t.Version) Recompute(t, salt);
    }

    private void Recompute(TerrainGrid t, ulong salt)
    {
        int n = t.FieldCount, width = t.Width, height = t.Height;
        var layers = t.Layers;
        var relief = t.Relief;
        var nb = t.NeighborIndices;
        var done = new bool[n];
        var fine = new float[n]; // Höhe innerhalb der Stauschicht, auf Ebenen zum Ausgang hin fallend
        // Vorrang: erst die tiefste Stauschicht, dann die tiefste Feinhöhe darin
        var queue = new PriorityQueue<int, (int Level, float Fine)>(n);
        int count = 0;

        for (int i = 0; i < n; i++)
        {
            int col = i % width, row = i / width;
            bool edge = col == 0 || row == 0 || col == width - 1 || row == height - 1;
            if (layers[i] > TerrainGrid.WaterLayer && !edge) continue;
            done[i] = true;
            Downstream[i] = -1;
            Spill[i] = layers[i];
            fine[i] = layers[i] <= TerrainGrid.WaterLayer ? 0f : relief[i];
            queue.Enqueue(i, (Spill[i], fine[i]));
        }

        while (queue.TryDequeue(out int c, out _))
        {
            Order[count++] = c;
            int level = Spill[c];
            for (int d = 0; d < 6; d++)
            {
                int j = nb[c * 6 + d];
                if (j < 0 || done[j]) continue;
                done[j] = true;
                Downstream[j] = c;
                int lj = layers[j];
                if (lj > level) { Spill[j] = lj; fine[j] = relief[j]; } // höhere Schicht: eigene Feinhöhe
                else
                {
                    // Gleiche Schicht oder Senke: mindestens ein Stück über dem Feld, in das es abfließt
                    Spill[j] = level;
                    fine[j] = Math.Max(lj == level ? relief[j] : 0f, fine[c] + MinStep * (1f + Jitter(salt, j)));
                }
                queue.Enqueue(j, (Spill[j], fine[j]));
            }
        }

        for (int i = 0; i < n; i++)
            Tilt[i] = layers[i] <= TerrainGrid.WaterLayer || Spill[i] > layers[i] ? 0f : Math.Min(MaxTilt, fine[i]);
        Version = t.Version;
    }

    /// <summary>
    /// Summiert <paramref name="perField"/> entlang der Abflussrichtung auf: Ergebnis je Feld ist sein eigener Wert plus
    /// alles, was oberhalb zu ihm abfließt (mit 1 je Feld: Größe des Einzugsgebiets in Feldern).
    /// </summary>
    public float[] Accumulate(Func<int, float> perField)
    {
        int n = Order.Length;
        var acc = new float[n];
        for (int i = 0; i < n; i++) acc[i] = perField(i);
        for (int k = n - 1; k >= 0; k--)
        {
            int i = Order[k];
            int j = Downstream[i];
            if (j >= 0) acc[j] += acc[i];
        }
        return acc;
    }

    /// <summary>Fester Zufall 0..1 je Feld, nur aus Salz und Index.</summary>
    private static float Jitter(ulong salt, int i)
    {
        ulong z = salt + (ulong)i * 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 40) * (1f / (1UL << 24));
    }
}
