using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Bodenfeuchte: Oberflächenwasser versickert in den Boden, Wärme und Pflanzen entziehen Feuchte,
/// und sie gleicht sich langsam mit den Nachbarn aus. Meer und überflutete Felder sind nass.
/// Was über der Feldkapazität liegt, sickert ins Grundwasser und fließt unterirdisch ab (ADR 0013); so läuft
/// ein gesättigter Boden wieder leer und kann beim nächsten Regen erneut aufnehmen.
/// </summary>
public sealed class MoistureSystem : ISimSystem
{
    public float Infiltration { get; set; } = 3f;     // pro Tag
    public float Evaporation { get; set; } = 0.1f;    // Anteil pro Tag bei Temperatur 1 (ADR 0013)
    /// <summary>
    /// Umrechnung des Wasserverbrauchs der Pflanzen (<c>waterUse</c> in den Artdaten) in Feuchte je Tag. Seit der Regen
    /// nach der echten Jahressumme fällt (ADR 0013), verdunsten Boden und Pflanzen entsprechend weniger.
    /// </summary>
    public float PlantUse { get; set; } = 0.35f;
    public float Diffusion { get; set; } = 0.5f;      // pro Tag

    /// <summary>Wasser in m, das ein ganz nasser Boden (Feuchte 1) hält; Feuchte 0..1 ist der Anteil davon.</summary>
    public const float SoilWater = 0.25f;
    /// <summary>Feuchte, bis zu der der Boden Wasser gegen die Schwerkraft hält; darüber sickert es nach unten.</summary>
    public float FieldCapacity { get; set; } = 0.6f;
    /// <summary>Anteil des Wassers über der Feldkapazität, der je Tag ins Grundwasser sickert.</summary>
    public float Percolation { get; set; } = 1f;
    /// <summary>
    /// Grundwasser in m, das unter einem Feld höchstens Platz hat. Nahe der Küste weniger: der Speicher reicht nur bis
    /// auf Meereshöhe hinab, im Tiefland steht das Grundwasser also hoch und der Boden bleibt feucht.
    /// </summary>
    public float GroundwaterCapacity { get; set; } = 1f;
    /// <summary>Anteil des Feuchtemangels unter der Feldkapazität, den volles Grundwasser je Tag von unten nachliefert.</summary>
    public float CapillaryRise { get; set; } = 0.5f;
    /// <summary>Anteil des Grundwassers, der je Tag unterirdisch abfließt (zum Meer, aus der Welt).</summary>
    public float Baseflow { get; set; } = 0.03f;

    private float[] _delta = Array.Empty<float>();

    /// <summary>Läuft nur jeden n-ten Tick (mit n-fachem Zeitschritt): Boden und Pflanzen ändern sich langsam.</summary>
    public int Interval { get; set; } = 5;
    /// <summary>Versatz innerhalb des Intervalls, damit sich teure Systeme auf verschiedene Ticks verteilen.</summary>
    public int Phase { get; set; }

    public void Tick(World world)
    {
        if (world.Tick % Interval != Phase) return;
        var t = world.Terrain;
        var eco = world.Ecology;
        var m = eco.Moisture;
        float dt = world.Calendar.DayFraction * Interval;
        int n = t.FieldCount;
        if (_delta.Length != n) _delta = new float[n];

        // Jeder Schritt ist je Feld unabhängig und läuft parallel, in eigenen Methoden (lokale Variablen für den JIT)
        FieldParallel.For(n, (start, end) => SoakAndDry(t, eco, dt, start, end));
        // Ausgleich mit Nachbarn: von jedem Paar gibt das feuchtere Feld ab. Jedes Feld sammelt seine Beiträge
        // in der Reihenfolge von GatherOrder, damit das Ergebnis bitgleich zur Schleife über alle Paare bleibt.
        float k = Diffusion * dt / 6f;
        FieldParallel.For(n, (start, end) => Exchange(t, m, k, start, end));
        Apply(t, m, 0, n);
    }

    private void SoakAndDry(TerrainGrid t, EcologyState eco, float dt, int start, int end)
    {
        var layers = t.Layers;
        var m = eco.Moisture;
        var water = eco.WaterDepth;
        var temperature = eco.Temperature;
        var plants = eco.Plants;
        var ground = eco.Groundwater;
        float infiltration = Infiltration, evaporation = Evaporation, plantUse = PlantUse;
        float fieldCapacity = FieldCapacity, percolation = Percolation, maxCapacity = GroundwaterCapacity, baseflow = Baseflow, rise = CapillaryRise;
        for (int i = start; i < end; i++)
        {
            if (layers[i] <= TerrainGrid.WaterLayer) { m[i] = 1f; continue; }

            // Versickern
            float soak = Math.Min(water[i], infiltration * (1f - m[i]) * dt);
            water[i] -= soak;
            m[i] += soak / SoilWater; // wenig Oberflächenwasser macht den Boden schon spürbar feucht

            // Sickern ins Grundwasser, solange darunter Platz ist; hohes Grundwasser hält den Boden von unten feucht.
            // Das Grundwasser fließt langsam ab.
            float g = ground[i];
            float capacity = Math.Min(maxCapacity, layers[i] - EcologyState.SeaLevel);
            if (m[i] > fieldCapacity && g < capacity)
            {
                float drain = Math.Min(m[i] - fieldCapacity, percolation * (m[i] - fieldCapacity) * (1f - g / capacity) * dt);
                m[i] -= drain;
                g += drain * SoilWater;
            }
            else if (m[i] < fieldCapacity && g > 0f)
            {
                float up = Math.Min(g / SoilWater, rise * (g / capacity) * (fieldCapacity - m[i]) * dt);
                m[i] += up;
                g -= up * SoilWater;
            }
            ground[i] = g - g * baseflow * dt;

            // Verdunstung und Wasserverbrauch der Pflanzen
            float temp = temperature[i];
            float use = 0;
            for (int p = 0; p < plants.Count; p++) use += plants[p].Density[i] * plants[p].Species.WaterUse;
            m[i] -= (m[i] * evaporation * temp + use * plantUse) * dt;
            m[i] = Math.Clamp(m[i], 0f, 1f);
            if (water[i] > EcologyState.FloodDepth) m[i] = 1f;
        }
    }

    private void Exchange(TerrainGrid t, float[] m, float k, int start, int end)
    {
        var nb = t.NeighborIndices;
        var order = t.GatherOrder;
        var delta = _delta;
        for (int i = start; i < end; i++)
        {
            float sum = 0f, mi = m[i];
            for (int e = 0; e < 7; e++)
            {
                int code = order[i * 7 + e];
                if (code == -1) break;
                if (code == -2)
                {
                    for (int d = 0; d < 6; d++)
                    {
                        int j = nb[i * 6 + d];
                        if (j < 0 || mi <= m[j]) continue;
                        sum -= k * (mi - m[j]);
                    }
                }
                else
                {
                    float mj = m[code / 6];
                    if (mj > mi) sum += k * (mj - mi);
                }
            }
            delta[i] = sum;
        }
    }

    private void Apply(TerrainGrid t, float[] m, int start, int end)
    {
        var layers = t.Layers;
        var delta = _delta;
        for (int i = start; i < end; i++)
            m[i] = layers[i] <= TerrainGrid.WaterLayer ? 1f : Math.Clamp(m[i] + delta[i], 0f, 1f);
    }
}
