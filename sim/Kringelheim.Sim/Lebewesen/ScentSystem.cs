using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Geruchstransport (Phase 4, ADR 0021). Alle <see cref="Interval"/> Ticks:
/// <list type="number">
/// <item>Quellen: jedes Lebewesen gibt Körpergeruch nach seiner Masse in die Luft, Kadaver riechen nach ihrer Menge.
/// Die Duftspur am Boden legen die Schritte (<see cref="CreatureSystem"/>); sie gibt langsam an die Luft ab.</item>
/// <item>Ausbreiten zu den Nachbarn (Diffusion); der Kartenrand schluckt. Über Wasser zieht Luftgeruch weiter,
/// die Duftspur am Boden endet dort (ein Bach unterbricht die Fährte).</item>
/// <item>Treiben mit dem Wind je Feld (ADR 0011), rückwärts verfolgt und zwischen drei Feldmitten gemischt
/// (semi-lagrangesch, stabil auch bei mehreren Feldern je Schritt).</item>
/// <item>Zerfall mit einer Halbwertszeit; Regen wäscht aus.</item>
/// </list>
/// Keine Zufallszahlen, alles je Feld unabhängig und parallel: bitgleich wiederholbar.
/// Der Wind ist auf das Zeitmaß der Tiere umgerechnet (<see cref="Drift"/>): Ein Tier geht etwa drei Felder je
/// Spielstunde, eine Geruchsfahne soll bei mäßigem Wind einige Felder weit tragen, nicht über die ganze Karte.
/// </summary>
public sealed class ScentSystem : ISimSystem
{
    /// <summary>Läuft nur jeden n-ten Tick, mit n-fachem Zeitschritt.</summary>
    public int Interval { get; set; } = 20;
    /// <summary>Höchstens so viele Ausgleichsdurchgänge je Schritt; darüber bleibt die Fahne bei Sturm schmaler (wie vorher bei 10 Ticks ab etwa 10 m/s).</summary>
    public int MaxPasses { get; set; } = 2;
    /// <summary>Versatz im Intervall, damit teure Systeme auf verschiedene Ticks fallen (Feuchte: 2 von 5).</summary>
    public int Phase { get; set; } = 4;

    /// <summary>Felder je Tick und m/s Wind am Boden: 4 m/s ≈ ein Feld alle 4 Ticks, gut doppelt so schnell wie ein gehender Fuchs.</summary>
    public float Drift { get; set; } = 0.06f;
    /// <summary>Halbwertszeit des Geruchs in der Luft (Spielstunden).</summary>
    public float AirHalfLife { get; set; } = 1.5f;
    /// <summary>Halbwertszeit der Duftspur am Boden (Spielstunden).</summary>
    public float GroundHalfLife { get; set; } = 8f;
    /// <summary>Halbwertszeit der Reviermarken in Spielstunden (ADR 0022: 3 Tage). Regen wäscht wie bei der Duftspur.</summary>
    public float MarkHalfLife { get; set; } = 72f;
    /// <summary>Anteil des Verlusts am Boden, der in die Luft steigt (der Rest zerfällt).</summary>
    public float GroundRelease { get; set; } = 0.5f;
    /// <summary>Anteil, der sich je Spielstunde zu den Nachbarn ausgleicht (bei Windstille).</summary>
    public float Diffusion { get; set; } = 0.4f;
    /// <summary>Zusätzlicher Ausgleich je Spielstunde und m/s Wind: Böen und Wirbel weiten die Fahne quer zum Wind.</summary>
    public float Turbulence { get; set; } = 0.15f;
    /// <summary>Halbwertszeit in Luft unter vollem Regen (Niederschlag 1); bei schwächerem länger.</summary>
    public float RainHalfLife { get; set; } = 0.5f;
    /// <summary>Halbwertszeit am Boden unter vollem Regen.</summary>
    public float RainGroundHalfLife { get; set; } = 2f;
    /// <summary>Körpergeruch je Spielstunde und Masse (<see cref="CreatureSpecies.PreyNutrition"/>).</summary>
    public float BodyRate { get; set; } = 1f;
    /// <summary>Aasgeruch je Spielstunde und Hunger-Einheit Kadaver.</summary>
    public float CarrionRate { get; set; } = 3f;
    /// <summary>Darunter gilt ein Wert als null (spart langsame Rechnung mit winzigen Zahlen).</summary>
    public const float Floor = 1e-5f;

    /// <summary>Wie oft gerechnet wurde (Tests).</summary>
    public int Updates { get; private set; }

    private float[] _tmp = Array.Empty<float>(), _next = Array.Empty<float>();
    private int[] _q = Array.Empty<int>(), _r = Array.Empty<int>();
    private bool[] _sink = Array.Empty<bool>();

    public void Tick(World world)
    {
        if (world.Tick % Interval != Phase) return;
        Update(world, Interval);
    }

    /// <summary>Ein Schritt über <paramref name="ticks"/> Ticks (Tests rufen ihn auch direkt).</summary>
    public void Update(World world, int ticks)
    {
        var scent = world.Scent;
        int C = scent.Channels;
        if (C == 0) return;
        var t = world.Terrain;
        int n = t.FieldCount;
        if (_q.Length != n) Prepare(t);
        if (_tmp.Length != n * C) { _tmp = new float[n * C]; _next = new float[n * C]; }
        Updates++;

        float hours = ticks * 24f / world.Calendar.TicksPerDay;
        // Wasser und Überflutung löschen die Duftspur am Boden; Luftgeruch zieht darüber
        var eco = world.Ecology;
        for (int i = 0; i < n; i++) _sink[i] = t.Layers[i] <= TerrainGrid.WaterLayer || eco.WaterDepth[i] > EcologyState.FloodDepth;

        float rain = eco.Weather.Precipitation;
        float ln2 = MathF.Log(2f);
        float groundKeep = MathF.Exp(-ln2 * hours * (1f / GroundHalfLife + rain / RainGroundHalfLife));
        float release = (1f - MathF.Exp(-ln2 * hours / GroundHalfLife)) * GroundRelease;
        float airKeep = MathF.Exp(-ln2 * hours * (1f / AirHalfLife + rain / RainHalfLife));
        float kCalm = Diffusion * hours, kWind = Turbulence * hours;
        // Ausgleich je Durchgang höchstens 0,9 (sonst würde ein Feld mehr abgeben, als es hat): bei starkem Wind in
        // mehreren Durchgängen, damit die Ausbreitung je Spielzeit nicht vom Intervall abhängt
        float maxWind = 0f;
        for (int i = 0; i < n; i++) maxWind = Math.Max(maxWind, eco.Wind[i]);
        int passes = Math.Clamp((int)MathF.Ceiling((kCalm + kWind * maxWind) / 0.9f), 1, MaxPasses);
        kCalm /= passes; kWind /= passes;

        var air = scent.Air;
        var ground = scent.Ground;
        var tmp = _tmp;
        var sink = _sink;
        var nb = t.NeighborIndices;
        var windField = eco.Wind;
        FieldParallel.For(n, (s, e) => Spread(air, ground, tmp, sink, nb, windField, C, kCalm, kWind, release, groundKeep, true, s, e));
        var spare = _next;
        for (int p = 1; p < passes; p++)
        {
            var from = tmp; var to = spare;
            FieldParallel.For(n, (s, e) => Spread(from, ground, to, sink, nb, windField, C, kCalm, kWind, 0f, 1f, false, s, e));
            (tmp, spare) = (to, from);
        }

        float dir = eco.Weather.WindDirection;
        float ux = MathF.Cos(dir), uy = MathF.Sin(dir);
        float reach = Drift * ticks;
        var wind = eco.Wind;
        var next = spare;
        var carried = tmp;
        var q = _q; var r = _r;
        int width = t.Width, height = t.Height;
        FieldParallel.For(n, (s, e) => Carry(carried, next, sink, wind, q, r, width, height, C, reach, ux, uy, airKeep, s, e));
        _next = scent.SwapAir(next);
        _tmp = tmp;
        // Quellen zuletzt: was im Intervall abgegeben wurde, liegt jetzt als Strich von der Quelle bis Wind × Zeit ins Lee
        Emit(world, scent, hours, reach, ux, uy);
        // Reviermarken: kein Wind, keine Luft, nur Zerfall; Wasser löscht sie
        int M = scent.MarkChannels;
        if (M > 0)
        {
            float markKeep = MathF.Exp(-ln2 * hours * (1f / MarkHalfLife + rain / RainGroundHalfLife));
            var marks = scent.Marks;
            FieldParallel.For(n, (s, e) =>
            {
                for (int i = s; i < e; i++)
                {
                    float keep = sink[i] ? 0f : markKeep;
                    for (int k = i * M, end = k + M; k < end; k++) marks[k] *= keep;
                }
            });
        }
    }

    private void Prepare(TerrainGrid t)
    {
        int n = t.FieldCount;
        _q = new int[n]; _r = new int[n]; _sink = new bool[n];
        for (int i = 0; i < n; i++) { var c = t.CoordOf(i); _q[i] = c.Q; _r[i] = c.R; }
    }

    private int[] _channelOf = Array.Empty<int>();

    /// <summary>
    /// Körpergeruch der Lebewesen und Aas in die Luft. Was über das Intervall gleichmäßig abgegeben wurde, ist inzwischen
    /// mit dem Wind gezogen: verteilt auf Punkte von der Quelle bis Wind × Zeit ins Lee, je Punkt auf die drei nächsten
    /// Feldmitten. Sonst stünde die Quelle nach jedem Schritt leer und die Fahne zerfiele in Wölkchen.
    /// </summary>
    private void Emit(World world, ScentField scent, float hours, float reach, float ux, float uy)
    {
        var wind = world.Ecology.Wind;
        var all = world.Creatures.All;
        var carcasses = world.Creatures.Carcasses;
        if (_channelOf.Length < all.Count) _channelOf = new int[all.Count * 2];
        for (int k = 0; k < all.Count; k++) _channelOf[k] = all[k].Alive ? scent.ChannelOf(all[k].Species) : -1;
        var channelOf = _channelOf;
        // je Kanal parallel: Kanäle schreiben in getrennte Werte, je Kanal in fester Reihenfolge (bitgleich)
        FieldParallel.ForEach(scent.Channels, ch =>
        {
            if (ch == scent.Carrion)
            {
                foreach (int f in carcasses.Fields)
                    if (carcasses.Food[f] > 0f) Splat(world, scent, f, ch, carcasses.Food[f] * CarrionRate * hours, reach * wind[f], hours, ux, uy);
                return;
            }
            for (int k = 0; k < all.Count; k++)
                if (channelOf[k] == ch && all[k] is var c)
                    Splat(world, scent, c.Field, ch, Mass(c.Species) * BodyRate * hours, reach * wind[c.Field], hours, ux, uy);
        });
    }

    /// <summary>
    /// Was im Intervall abgegeben wurde, liegt als Strich von der Quelle bis <paramref name="d"/> Felder ins Lee. Je weiter
    /// vorn, desto älter und desto breiter quer zum Wind verteilt (Ausgleich wie in <see cref="Spread"/>): So nimmt der
    /// Geruch von der Quelle weg ab, auch wenn ein Intervall den Geruch mehrere Felder weit trägt.
    /// </summary>
    private void Splat(World world, ScentField scent, int field, int ch, float amount, float d, float hours, float ux, float uy)
    {
        if (amount <= 0f) return;
        int C = scent.Channels;
        var air = scent.Air;
        if (d < 0.5f) { air[field * C + ch] += amount; return; }
        var t = world.Terrain;
        int m = (int)MathF.Ceiling(d) + 1;
        float part = amount / m;
        // Streuung quer zum Wind (Varianz in Feldern²) am Ende des Strichs, je Seite höchstens ein Drittel
        float spread = (Diffusion + Turbulence * world.Ecology.Wind[field]) * hours;
        for (int s = 0; s < m; s++)
        {
            float age = (float)s / (m - 1);
            float f = d * age;
            float side = Math.Min(1f / 3f, 0.5f * spread * age);
            Deposit(air, t, C, ch, _q[field], _r[field], f * ux, f * uy, part * (1f - 2f * side));
            if (side <= 0f) continue;
            Deposit(air, t, C, ch, _q[field], _r[field], f * ux - uy, f * uy + ux, part * side);
            Deposit(air, t, C, ch, _q[field], _r[field], f * ux + uy, f * uy - ux, part * side);
        }
    }

    /// <summary>Menge an einer Stelle (Versatz x, y in Feldern vom Feld q, r) auf die drei nächsten Feldmitten verteilen.</summary>
    private void Deposit(float[] air, TerrainGrid t, int C, int ch, int q, int r, float x, float y, float v)
    {
        float dr = y / 0.8660254f;
        float fq = q + x - dr * 0.5f, fr = r + dr;
        int q0 = (int)MathF.Floor(fq), r0 = (int)MathF.Floor(fr);
        float a = fq - q0, c = fr - r0;
        if (a + c <= 1f)
        {
            Add(air, Index(q0, r0, t.Width, t.Height), C, ch, v * (1f - a - c));
            Add(air, Index(q0 + 1, r0, t.Width, t.Height), C, ch, v * a);
            Add(air, Index(q0, r0 + 1, t.Width, t.Height), C, ch, v * c);
        }
        else
        {
            Add(air, Index(q0 + 1, r0 + 1, t.Width, t.Height), C, ch, v * (a + c - 1f));
            Add(air, Index(q0 + 1, r0, t.Width, t.Height), C, ch, v * (1f - c));
            Add(air, Index(q0, r0 + 1, t.Width, t.Height), C, ch, v * (1f - a));
        }
    }

    private void Add(float[] air, int i, int C, int ch, float v)
    {
        if (i >= 0 && v > 0f) air[i * C + ch] += v;
    }

    /// <summary>Körpermasse als Geruchsstärke: der Nährwert als Beute (Feldmaus 0,3, Reh und Wolf 1).</summary>
    public static float Mass(CreatureSpecies s) => s.PreyNutrition > 0f ? s.PreyNutrition : 0.5f;

    /// <summary>Boden gibt an die Luft ab, dann Ausgleich mit den Nachbarn (Wasser und Rand zählen als null).</summary>
    private static void Spread(float[] air, float[] ground, float[] tmp, bool[] sink, int[] nb, float[] wind, int C, float kCalm,
        float kWind, float release, float groundKeep, bool withGround, int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            int b = i * C;
            float k = Math.Min(0.9f, kCalm + kWind * wind[i]);
            float self = 1f - k, each = k / 6f;
            if (!withGround)
                for (int ch = 0; ch < C; ch++) tmp[b + ch] = air[b + ch] * self;
            else
            {
                if (sink[i]) for (int ch = 0; ch < C; ch++) ground[b + ch] = 0f;
                for (int ch = 0; ch < C; ch++)
                {
                    float g = ground[b + ch];
                    if (g < Floor) { ground[b + ch] = 0f; tmp[b + ch] = air[b + ch] * self; continue; }
                    tmp[b + ch] = (air[b + ch] + g * release) * self;
                    ground[b + ch] = g * groundKeep;
                }
            }
            for (int d = 0; d < 6; d++)
            {
                int j = nb[i * 6 + d];
                if (j < 0) continue; // Rand: dort geht Geruch verloren
                int bj = j * C;
                for (int ch = 0; ch < C; ch++)
                {
                    tmp[b + ch] += air[bj + ch] * each;
                }
            }
        }
    }

    /// <summary>
    /// Wind: Jedes Feld holt sich, was vom Luv her zu ihm treibt. Rückwärts um Wind × Zeit, Wert zwischen den drei
    /// nächsten Feldmitten (Dreieck im axialen Gitter) gemischt; Wasser, Rand und Felder ohne Wert zählen als null.
    /// </summary>
    private static void Carry(float[] src, float[] dst, bool[] sink, float[] wind, int[] q, int[] r, int width, int height,
        int C, float reach, float ux, float uy, float keep, int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            int b = i * C;
            float d = reach * wind[i];
            if (d < 0.01f)
            {
                for (int ch = 0; ch < C; ch++) { float v = src[b + ch] * keep; dst[b + ch] = v < Floor ? 0f : v; }
                continue;
            }
            // Versatz in der Ebene (X Ost, Y Süd) in axiale Koordinaten: r = y / (√3/2), q = x − r/2
            float dr = -d * uy / 0.8660254f;
            float dq = -d * ux - dr * 0.5f;
            float fq = q[i] + dq, fr = r[i] + dr;
            int q0 = (int)MathF.Floor(fq), r0 = (int)MathF.Floor(fr);
            float a = fq - q0, c = fr - r0;
            int i0, i1, i2; float w0, w1, w2;
            if (a + c <= 1f)
            {
                i0 = Index(q0, r0, width, height); i1 = Index(q0 + 1, r0, width, height); i2 = Index(q0, r0 + 1, width, height);
                w0 = 1f - a - c; w1 = a; w2 = c;
            }
            else
            {
                i0 = Index(q0 + 1, r0 + 1, width, height); i1 = Index(q0 + 1, r0, width, height); i2 = Index(q0, r0 + 1, width, height);
                w0 = a + c - 1f; w1 = 1f - c; w2 = 1f - a;
            }
            for (int ch = 0; ch < C; ch++)
            {
                float v = 0f;
                if (i0 >= 0) v += w0 * src[i0 * C + ch];
                if (i1 >= 0) v += w1 * src[i1 * C + ch];
                if (i2 >= 0) v += w2 * src[i2 * C + ch];
                v *= keep;
                dst[b + ch] = v < Floor ? 0f : v;
            }
        }
    }

    private static int Index(int q, int r, int width, int height)
    {
        if ((uint)r >= (uint)height) return -1;
        int col = q + (r - (r & 1)) / 2;
        return (uint)col < (uint)width ? r * width + col : -1;
    }
}
