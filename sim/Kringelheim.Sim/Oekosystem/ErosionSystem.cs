using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Natürliche Erosion (ADR 0014): Abfließendes Wasser kann umso mehr Erde tragen, je mehr Wasser fließt und je steiler
/// es bergab geht (Feinhöhe: Schicht + <see cref="DrainageMap.Tilt"/> + bisheriger Abtrag). Trägt es weniger, als es
/// könnte, gräbt es sich ein; trägt es mehr, etwa wo ein Bach in die Ebene oder in einen Teich kommt, lagert es ab.
/// In ruhigem Wasser setzt sich alles Sediment ab. Erreicht der Abtrag oder die Anlandung eines Felds eine ganze Schicht,
/// ändert sich seine Schicht, und die Abflussrichtung wird neu gerechnet. Bewuchs hält den Boden fest.
/// Im Spiel bleibt das langsam: Das Flussnetz schneidet der Weltbau vorab ein (<see cref="RiverCarver"/>).
/// </summary>
public sealed class ErosionSystem : ISimSystem
{
    public float Erodibility { get; set; } = 0.012f;  // tragbare Erde je Schichthöhe Abfluss und Schicht Gefälle
    public float SettleRate { get; set; } = 0.2f;     // Anteil des Überschusses, der sich je Tick absetzt
    public float CalmOutflow { get; set; } = 0.002f;  // darunter gilt Wasser als ruhig
    public float RootHold { get; set; } = 0.7f;       // so viel weniger Abtrag bei vollem Bewuchs

    public void Tick(World world)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        int n = t.FieldCount;
        var layers = t.Layers;
        var tilt = t.Drainage.Tilt;
        var sediment = eco.Sediment;
        var soil = eco.SoilChange;

        for (int i = 0; i < n; i++)
        {
            if (layers[i] <= TerrainGrid.WaterLayer) { sediment[i] = 0; continue; }
            float outflow = eco.Outflow[i];
            int j = eco.FlowTarget[i];

            if (outflow > CalmOutflow)
            {
                // Tragkraft nach Abfluss und Gefälle zum Hauptabfluss (Meer: Meeresgrund)
                float here = layers[i] + tilt[i] + soil[i];
                float below = j < 0 || layers[j] <= TerrainGrid.WaterLayer ? 0f : layers[j] + tilt[j] + soil[j];
                float slope = Math.Clamp(here - below, 0f, 3f);
                float capacity = Erodibility * outflow * slope;
                if (sediment[i] < capacity)
                {
                    float cover = 0;
                    foreach (var p in eco.Plants) cover += p.Density[i];
                    float hold = 1f - RootHold * Math.Min(1f, cover);
                    float e = (capacity - sediment[i]) * hold;
                    soil[i] -= e;
                    sediment[i] += e;
                }
                else
                {
                    float s = (sediment[i] - capacity) * SettleRate;
                    sediment[i] -= s;
                    soil[i] += s;
                }

                // Sediment wandert mit dem Wasser weiter (ins Meer: verschwindet)
                if (j >= 0 && layers[j] > TerrainGrid.WaterLayer) sediment[j] += sediment[i];
                sediment[i] = 0;
            }
            else if (sediment[i] > 0)
            {
                float s = sediment[i] * SettleRate;
                sediment[i] -= s;
                soil[i] += s;
            }

            if (soil[i] <= -1f) { if (t.ChangeLayer(i, -1)) soil[i] += 1f; else soil[i] = -1f; }
            else if (soil[i] >= 1f) { if (t.ChangeLayer(i, +1)) soil[i] -= 1f; else soil[i] = 1f; }
        }
    }
}
