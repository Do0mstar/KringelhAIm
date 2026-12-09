using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

/// <summary>
/// Fließendes Oberflächenwasser: Regen, Quellen und Schneeschmelze geben Wasser auf die Felder,
/// es fließt zum Nachbarn mit niedrigerer Wasseroberfläche (Boden + Feinhöhe + Wasser), staut sich in Senken,
/// überflutet und verdunstet. Das Meer nimmt alles auf. Über einen Landrand der Karte fließt Wasser ab,
/// als ginge das Land dahinter auf gleicher Höhe weiter (Bäche verlassen die Karte, Gebirgsränder laufen nicht leer).
/// Alles in Schichthöhen gemessen (eine Schicht ist etwa 1 m), damit Terraforming später einfach die Schichten ändert.
/// Regenmenge und Zeitmaßstab: ADR 0013. Versickerung ins Grundwasser: <see cref="MoistureSystem"/>.
/// Die Feinhöhe (<see cref="DrainageMap.Tilt"/>, ADR 0014) gibt auch Ebenen ein Gefälle zum nächsten Ausgang,
/// damit Wasser dort abfließt, statt bis zum Verdunsten stehen zu bleiben.
/// </summary>
public sealed class HydrologySystem : ISimSystem
{
    public float FlowPerTick { get; set; } = 0.12f;   // Anteil des Höhenunterschieds je Tick und Nachbar
    /// <summary>
    /// Uferkante der Bachbetten (Schichthöhen): Aus einem Bachfeld fließt Wasser seitlich erst, wenn es so hoch über dem
    /// Bett steht; sonst bleibt es im Bach. Wichtig im Tiefland, wo das Bett nicht tiefer als das Land liegen kann.
    /// </summary>
    public float BankHeight { get; set; } = 0.3f;
    /// <summary>
    /// Schichthöhen (m) pro Kalendertag bei vollem Regen. Ein Kalendertag steht für das Wetter von etwa sechs echten Tagen;
    /// 0,05 ergibt im Mittel rund 750 mm im Jahr wie an der Nordseeküste (ADR 0013).
    /// </summary>
    public float RainDepth { get; set; } = 0.05f;
    public float SpringRate { get; set; } = 0.8f;     // Schichthöhen pro Tag je Quelle
    public float Evaporation { get; set; } = 0.02f;   // Schichthöhen pro Tag bei Temperatur 1 (ADR 0013)
    public float SnowFall { get; set; } = 0.25f;      // Schneedecke pro Tag bei vollem Schneefall
    public float MeltRate { get; set; } = 3f;         // pro Tag, voll über dem Gefrierpunkt

    /// <summary>Abfluss je Feld und Richtung im laufenden Tick (Index <c>i * 6 + d</c>).</summary>
    private float[] _flow = Array.Empty<float>();
    /// <summary>Gibt das Feld in diesem Tick Wasser ab? Sonst stehen seine Einträge in <see cref="_flow"/> auf 0.</summary>
    private bool[] _flows = Array.Empty<bool>();
    /// <summary>Wasseroberfläche je Feld (Boden + Wasser, Meer auf Meereshöhe), einmal je Tick vorab berechnet.</summary>
    private float[] _surface = Array.Empty<float>();
    /// <summary>Feinhöhe je Feld aus der Abflusskarte (ADR 0014).</summary>
    private float[] _tilt = Array.Empty<float>();

    public void Tick(World world)
    {
        var t = world.Terrain;
        var eco = world.Ecology;
        float dt = world.Calendar.DayFraction;
        int n = t.FieldCount;
        if (_flows.Length != n) { _flow = new float[n * 6]; _flows = new bool[n]; _surface = new float[n]; }
        _tilt = t.Drainage.Tilt; // nach Geländeänderungen hier (nicht parallel) neu gerechnet

        // Die Schritte sind je Feld unabhängig; die teuren laufen parallel. Die Schleifen stehen in eigenen
        // Methoden, damit der JIT die Felder als lokale Variablen optimieren kann.
        // 1. Zufluss und Verdunstung (billig, verteilen lohnt nicht)
        Inflow(t, eco, dt, 0, n);
        var w = eco.WaterDepth;
        foreach (int s in eco.Springs) w[s] += SpringRate * dt;
        foreach (int s in eco.Springs) _surface[s] = SurfaceOf(t.Layers, _tilt, w, s);

        // 2. Fließen: jedes Feld gibt an tiefere Wasseroberflächen ab, höchstens sein eigenes Wasser.
        // Erst bestimmt jedes Feld seinen Abfluss je Richtung, dann sammelt jedes Feld, was ihm zufließt.
        // Die Summen laufen in derselben Reihenfolge wie früher die Schleife über alle Felder (GatherOrder), bitgleich.
        FieldParallel.For(n, (start, end) => Outflows(t, eco, start, end));
        float dischargeRate = Math.Min(1f, dt / DischargeDays);
        FieldParallel.For(n, (start, end) => Collect(t, eco, dt, dischargeRate, start, end));

        if (world.Date.IsNewDay) TrackFloods(t, eco, world.Calendar.DaysPerYear);
    }

    /// <summary>Tage, über die <see cref="EcologyState.Discharge"/> gleitend mittelt.</summary>
    public float DischargeDays { get; set; } = 5f;



    /// <summary>Einmal am Tag: gleitender Anteil der Tage, an denen ein Feld überflutet ist (etwa über ein Jahr).</summary>
    private static void TrackFloods(TerrainGrid t, EcologyState eco, int daysPerYear)
    {
        var layers = t.Layers;
        var w = eco.WaterDepth;
        var freq = eco.FloodFrequency;
        float k = 1f / daysPerYear;
        for (int i = 0; i < freq.Length; i++)
        {
            if (layers[i] <= TerrainGrid.WaterLayer) { freq[i] = 1f; continue; }
            freq[i] += ((w[i] > EcologyState.FloodDepth ? 1f : 0f) - freq[i]) * k;
        }
    }

    private void Inflow(TerrainGrid t, EcologyState eco, float dt, int start, int end)
    {
        var layers = t.Layers;
        var w = eco.WaterDepth;
        var snow = eco.Snow;
        var temperature = eco.Temperature;
        float precipitation = eco.Weather.Precipitation;
        var surface = _surface;
        var tilt = _tilt;
        float snowFall = SnowFall, rainDepth = RainDepth, meltRate = MeltRate, evaporation = Evaporation;
        for (int i = start; i < end; i++)
        {
            if (layers[i] <= TerrainGrid.WaterLayer) { surface[i] = EcologyState.SeaLevel; continue; }
            float temp = temperature[i];

            if (precipitation > 0)
            {
                if (temp < Calendar.FreezingPoint) snow[i] = Math.Min(1f, snow[i] + precipitation * snowFall * dt);
                else w[i] += precipitation * rainDepth * dt;
            }

            if (snow[i] > 0 && temp > Calendar.FreezingPoint)
            {
                float melt = Math.Min(snow[i], meltRate * (temp - Calendar.FreezingPoint) * dt);
                snow[i] -= melt;
                w[i] += melt * 0.3f;
            }

            w[i] = Math.Max(0f, w[i] - evaporation * temp * dt);
            surface[i] = layers[i] + tilt[i] + w[i];
        }
    }

    private static float SurfaceOf(int[] layers, float[] tilt, float[] w, int i) =>
        layers[i] <= TerrainGrid.WaterLayer ? EcologyState.SeaLevel : layers[i] + tilt[i] + w[i];

    private void Outflows(TerrainGrid t, EcologyState eco, int start, int end)
    {
        var layers = t.Layers;
        var w = eco.WaterDepth;
        var nb = t.NeighborIndices;
        var flow = _flow;
        var flows = _flows;
        var surface = _surface;
        var outflow = eco.Outflow;
        var target = eco.FlowTarget;
        var tilt = _tilt;
        var bed = t.RiverBed;
        float flowPerTick = FlowPerTick, bankHeight = BankHeight;
        Span<float> outs = stackalloc float[6];
        for (int i = start; i < end; i++)
        {
            outflow[i] = 0f;
            int o = i * 6;
            if (flows[i]) { flow[o] = flow[o + 1] = flow[o + 2] = flow[o + 3] = flow[o + 4] = flow[o + 5] = 0f; flows[i] = false; }
            if (w[i] <= 1e-5f || layers[i] <= TerrainGrid.WaterLayer) continue;
            float si = surface[i];
            float total = 0;
            bool inBed = bed[i];
            float bank = layers[i] + tilt[i] + bankHeight;
            for (int d = 0; d < 6; d++)
            {
                int j = nb[o + d];
                // Landrand: Land gleicher Höhe ohne Wasser
                float sj = j < 0 ? layers[i] + tilt[i] : surface[j];
                // Bach: seitlich aufs Ufer erst über der Uferkante (ins Meer und über den Kartenrand frei)
                if (inBed && j >= 0 && !bed[j] && layers[j] > TerrainGrid.WaterLayer) sj = Math.Max(sj, bank);
                float f = si > sj ? (si - sj) * flowPerTick : 0f;
                outs[d] = f;
                total += f;
            }
            if (total <= 0) continue;
            flows[i] = true;
            float scale = Math.Min(1f, w[i] / total);
            float best = 0, sum = 0; int bestTarget = -1;
            for (int d = 0; d < 6; d++)
            {
                if (outs[d] <= 0) { flow[o + d] = 0f; continue; }
                float f = outs[d] * scale;
                sum += f;
                if (f > best) { best = f; bestTarget = nb[o + d]; }
                flow[o + d] = f;
            }
            outflow[i] = sum;
            target[i] = bestTarget;
        }
    }

    private void Collect(TerrainGrid t, EcologyState eco, float dt, float dischargeRate, int start, int end)
    {
        var discharge = eco.Discharge;
        var outflow = eco.Outflow;
        var layers = t.Layers;
        var w = eco.WaterDepth;
        var order = t.GatherOrder;
        var flow = _flow;
        var flows = _flows;
        for (int i = start; i < end; i++)
        {
            // Gleitender Abfluss in m je Tag: Felder mit viel Durchfluss sind Bach oder Fluss
            discharge[i] += (outflow[i] / dt - discharge[i]) * dischargeRate;
            if (layers[i] <= TerrainGrid.WaterLayer) { w[i] = EcologyState.SeaLevel; continue; } // Meer: Wasser verschwindet darin
            float sum = 0f;
            for (int k = 0; k < 7; k++)
            {
                int code = order[i * 7 + k];
                if (code == -1) break;
                if (code >= 0) { float f = flow[code]; if (f > 0) sum += f; }
                else if (flows[i])
                {
                    int o = i * 6;
                    for (int d = 0; d < 6; d++) { float f = flow[o + d]; if (f > 0) sum -= f; }
                }
            }
            w[i] = Math.Max(0f, w[i] + sum);
        }
    }

    /// <summary>
    /// Legt Teiche an: zuerst als kleine Seen im Bachlauf (ADR 0014), durch die der Bach hinein- und wieder hinausfließt,
    /// nur wenn es gar keinen passenden Bachlauf gibt als Mulden im Tief- und Hügelland. Teiche sind zu Beginn bis zum Rand gefüllt
    /// und überdauern Trockenzeiten länger als Rinnsale.
    /// </summary>
    public static List<int> DigPonds(World world, SimRandom rng, int count)
    {
        var t = world.Terrain;
        var ponds = new List<int>();
        var dr = t.Drainage;
        // Seen im Bachlauf: auf einem ebenen Stück des Betts (bachab nicht tiefer), damit der See stehen bleibt
        var river = Enumerable.Range(0, t.FieldCount)
            .Where(i => t.RiverBed[i] && t.Layers[i] >= 2 && dr.Downstream[i] >= 0 && t.Layers[dr.Downstream[i]] >= t.Layers[i]
                        && t.CoordOf(i).Spiral(2).All(h => IsLand(t, h))).ToList();
        while (ponds.Count < count && river.Count > 0)
        {
            int center = river[rng.Range(0, river.Count)];
            var c = t.CoordOf(center);
            river.RemoveAll(i => t.CoordOf(i).DistanceTo(c) < 12);
            int level = t.Layers[center];
            foreach (var h in c.Spiral(1))
            {
                int i = Index(t, h);
                if (t.Layers[i] > level - 1) t.ChangeLayer(i, level - 1 - t.Layers[i]);
                t.RiverBed[i] = true; // der See gehört zum Bach: kein Ufer zwischen Bach und See
                world.Ecology.WaterDepth[i] = Math.Max(0f, level - t.Layers[i]);
            }
            ponds.Add(center);
        }

        var candidates = Enumerable.Range(0, t.FieldCount)
            .Where(i => t.Elevation(i) is > 0.1f and < 0.6f && t.CoordOf(i).Spiral(3).All(h => IsLand(t, h))).ToList();
        // Mulden abseits der Bäche nur, wenn die Welt gar keinen passenden Bachlauf hat (kleine Testwelten):
        // Einzelne Teiche ohne Zu- und Abfluss wirken wie Pfützen.
        if (ponds.Count > 0) return ponds;
        while (ponds.Count < count && candidates.Count > 0)
        {
            int center = candidates[rng.Range(0, candidates.Count)];
            var c = t.CoordOf(center);
            int rim = c.Spiral(3).Where(h => c.DistanceTo(h) == 3).Min(h => t.Layers[Index(t, h)]);
            if (rim < 2) { candidates.Remove(center); continue; } // Rand zu niedrig: Mulde hielte kein Wasser
            candidates.RemoveAll(i => t.CoordOf(i).DistanceTo(c) < 12);

            foreach (var h in c.Spiral(2))
            {
                int i = Index(t, h);
                int target = Math.Max(1, rim - (c.DistanceTo(h) <= 1 ? 2 : 1));
                if (t.Layers[i] > target) t.ChangeLayer(i, target - t.Layers[i]);
                world.Ecology.WaterDepth[i] = Math.Max(0f, rim - t.Layers[i]);
            }
            ponds.Add(center);
        }
        return ponds;
    }

    private static bool IsLand(TerrainGrid t, HexCoord h)
    {
        var (col, row) = h.ToOffset();
        return t.InBounds(col, row) && t.Layers[row * t.Width + col] > TerrainGrid.WaterLayer;
    }

    private static int Index(TerrainGrid t, HexCoord h)
    {
        var (col, row) = h.ToOffset();
        return row * t.Width + col;
    }

    /// <summary>
    /// Wählt Quellen: zuerst an den Ursprüngen der eingeschnittenen Bäche (ADR 0014), damit sie auch zwischen den
    /// Regentagen Wasser führen, dann im Bergland auf hohen Feldern. Quellen liegen nicht direkt nebeneinander.
    /// </summary>
    public static void PlaceSprings(World world, SimRandom rng, int count)
    {
        var t = world.Terrain;
        // Hoch gelegene Ursprünge zuerst: Bäche sollen im Hügelland und Gebirge beginnen, nicht erst im Tiefland
        var heads = t.RiverSources.Where(i => t.Elevation(i) > 0.15f).ToList();
        var candidates = Enumerable.Range(0, t.FieldCount)
            .Where(i => t.Elevation(i) is > 0.45f and < 0.85f).ToList();
        for (int k = 0; k < count && (heads.Count > 0 || candidates.Count > 0); k++)
        {
            var from = heads.Count > 0 ? heads : candidates;
            int pick = from[rng.Range(0, from.Count)];
            world.Ecology.Springs.Add(pick);
            var c = t.CoordOf(pick);
            heads.RemoveAll(i => t.CoordOf(i).DistanceTo(c) < 8);
            candidates.RemoveAll(i => t.CoordOf(i).DistanceTo(c) < 8);
        }
    }
}
