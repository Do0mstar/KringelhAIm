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
        var water = eco.WaterDepth;
        float dt = world.Calendar.DayFraction * Interval;
        int n = t.FieldCount;
        if (_delta.Length != n) _delta = new float[n];

        for (int i = 0; i < n; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer) { m[i] = 1f; continue; }

            // Versickern
            float soak = Math.Min(water[i], Infiltration * (1f - m[i]) * dt);
            water[i] -= soak;
            m[i] += soak * 4f; // wenig Oberflächenwasser macht den Boden schon spürbar feucht

            // Verdunstung und Wasserverbrauch der Pflanzen
            float temp = eco.Temperature[i];
            float use = 0;
            foreach (var p in eco.Plants) use += p.Density[i] * p.Species.WaterUse;
            m[i] -= (m[i] * Evaporation * temp + use) * dt;
            m[i] = Math.Clamp(m[i], 0f, 1f);
            if (water[i] > EcologyState.FloodDepth) m[i] = 1f;
        }

        // Ausgleich mit Nachbarn, jedes Paar einmal
        Array.Clear(_delta);
        var nb = t.NeighborIndices;
        float k = Diffusion * dt / 6f;
        for (int i = 0; i < n; i++)
        for (int d = 0; d < 6; d++)
        {
            int j = nb[i * 6 + d];
            if (j < 0 || m[i] <= m[j]) continue;
            float f = k * (m[i] - m[j]);
            _delta[i] -= f;
            _delta[j] += f;
        }
        for (int i = 0; i < n; i++)
            m[i] = t.Layers[i] <= TerrainGrid.WaterLayer ? 1f : Math.Clamp(m[i] + _delta[i], 0f, 1f);
    }
}
