using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Natürliche Erosion: abfließendes Wasser trägt Erde ab, umso mehr, je steiler es bergab geht,
/// und nimmt sie als Sediment mit. In langsamem oder stehendem Wasser setzt sich das Sediment ab.
/// Erreicht der Abtrag oder die Anlandung eines Felds eine ganze Schicht, ändert sich seine Schicht.
/// Bewuchs hält den Boden fest.
/// </summary>
public sealed class ErosionSystem : ISimSystem
{
    public float Erodibility { get; set; } = 0.012f;  // Abtrag je Schichthöhe Abfluss und Schicht Gefälle
    public float SettleRate { get; set; } = 0.2f;     // Anteil, der sich je Tick in ruhigem Wasser absetzt
    public float CalmOutflow { get; set; } = 0.002f;  // darunter gilt Wasser als ruhig
    public float RootHold { get; set; } = 0.7f;       // so viel weniger Abtrag bei vollem Bewuchs

    public void Tick(World world)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        int n = t.FieldCount;

        for (int i = 0; i < n; i++)
        {
            if (t.Layers[i] <= TerrainGrid.WaterLayer) { eco.Sediment[i] = 0; continue; }
            float outflow = eco.Outflow[i];
            int j = eco.FlowTarget[i];

            if (outflow > CalmOutflow)
            {
                // Abtrag nach Gefälle zum Hauptabfluss
                int below = j >= 0 ? t.Layers[j] : 0;
                float slope = Math.Clamp(t.Layers[i] - below, 0, 3);
                float cover = 0;
                foreach (var p in eco.Plants) cover += p.Density[i];
                float hold = 1f - RootHold * Math.Min(1f, cover);
                float e = Erodibility * outflow * slope * hold;
                eco.SoilChange[i] -= e;
                eco.Sediment[i] += e;

                // Sediment wandert mit dem Wasser weiter (ins Meer: verschwindet)
                if (j >= 0 && t.Layers[j] > TerrainGrid.WaterLayer) eco.Sediment[j] += eco.Sediment[i];
                eco.Sediment[i] = 0;
            }
            else if (eco.Sediment[i] > 0)
            {
                float s = eco.Sediment[i] * SettleRate;
                eco.Sediment[i] -= s;
                eco.SoilChange[i] += s;
            }

            if (eco.SoilChange[i] <= -1f) { if (t.ChangeLayer(i, -1)) eco.SoilChange[i] += 1f; else eco.SoilChange[i] = -1f; }
            else if (eco.SoilChange[i] >= 1f) { if (t.ChangeLayer(i, +1)) eco.SoilChange[i] -= 1f; else eco.SoilChange[i] = 1f; }
        }
    }
}
