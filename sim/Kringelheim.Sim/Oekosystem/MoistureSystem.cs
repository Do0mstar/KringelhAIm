using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Bodenfeuchte: Oberflächenwasser versickert in den Boden, Wärme und Pflanzen entziehen Feuchte,
/// und sie gleicht sich langsam mit den Nachbarn aus. Meer und überflutete Felder sind nass.
/// </summary>
public sealed class MoistureSystem : ISimSystem
{
    public float Infiltration { get; set; } = 3f;     // pro Tag
    public float Evaporation { get; set; } = 0.3f;    // Anteil pro Tag bei Temperatur 1
    public float Diffusion { get; set; } = 0.5f;      // pro Tag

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
        float infiltration = Infiltration, evaporation = Evaporation;
        for (int i = start; i < end; i++)
        {
            if (layers[i] <= TerrainGrid.WaterLayer) { m[i] = 1f; continue; }

            // Versickern
            float soak = Math.Min(water[i], infiltration * (1f - m[i]) * dt);
            water[i] -= soak;
            m[i] += soak * 4f; // wenig Oberflächenwasser macht den Boden schon spürbar feucht

            // Verdunstung und Wasserverbrauch der Pflanzen
            float temp = temperature[i];
            float use = 0;
            for (int p = 0; p < plants.Count; p++) use += plants[p].Density[i] * plants[p].Species.WaterUse;
            m[i] -= (m[i] * evaporation * temp + use) * dt;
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
