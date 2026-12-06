using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Welt;

/// <summary>Himmelsrichtung einer Weltseite. Norden = Zeile 0 (im Bild hinten), Süden = letzte Zeile.</summary>
public enum Side { North, South, West, East }

/// <summary>
/// Wo ein Feld in der Landschaft liegt, für <see cref="ILandform"/>: <see cref="Across"/> läuft entlang der Küste (0..1),
/// <see cref="Depth"/> vom Gebirgsrand (0) zum Meeresrand (1); X, Y ist die Feldmitte in Welteinheiten (zum Abtasten von Rauschen).
/// </summary>
public readonly record struct LandscapePoint(float Across, float Depth, float X, float Y);

/// <summary>
/// Ein Baustein der Landschaft (Küste, Gebirge, Hügelland …). Jede Landform trägt eine Rohhöhe bei,
/// alle Beiträge werden addiert. Neue Biome kommen als weitere Landformen dazu, ohne den Generator zu ändern.
/// </summary>
public interface ILandform
{
    /// <summary>Wird einmal je Welt aufgerufen; eigener Zufallsstrom, damit Landformen einander nicht verschieben.</summary>
    void Prepare(SimRandom rng, float worldWidth, float worldDepth);

    /// <summary>Beitrag zur Rohhöhe (Meer liegt unter <see cref="TerrainGenerator.SeaHeight"/>).</summary>
    float Height(in LandscapePoint p);
}

/// <summary>
/// Aufbau einer Welt: die Landformen und die Seite, auf der das Meer liegt (das Gebirge liegt gegenüber).
/// Die Seiten quer dazu sind offen: dort geht das Land über den Kartenrand weiter.
/// </summary>
public sealed class LandscapeProfile
{
    public Side SeaSide { get; init; } = Side.South;
    public required IReadOnlyList<ILandform> Landforms { get; init; }

    /// <summary>Gebirge im Norden, Hügelland in der Mitte, Küste im Süden.</summary>
    public static LandscapeProfile CoastAndMountains() => new()
    {
        Landforms = new ILandform[] { new Hills(), new Mountains(), new Coast() },
    };

    /// <summary>Rechnet eine Feldmitte (Welteinheiten) in Lage entlang der Küste und Tiefe Gebirge→Meer um.</summary>
    public LandscapePoint Locate(float x, float y, float worldWidth, float worldDepth)
    {
        float u = x / worldWidth, v = y / worldDepth;
        return SeaSide switch
        {
            Side.South => new(u, v, x, y),
            Side.North => new(1 - u, 1 - v, x, y),
            Side.East => new(v, u, x, y),
            _ => new(1 - v, 1 - u, x, y),
        };
    }
}

/// <summary>Mehrstufiges, wiederholbares Value-Noise in [0, 1], abgetastet in Welteinheiten.</summary>
public sealed class ValueNoise
{
    private const int Lattice = 33;
    private readonly float[][] _octaves;
    private readonly float _baseFreq;

    /// <param name="wavelength">Größte Strukturbreite in Welteinheiten (Feldbreiten).</param>
    public ValueNoise(SimRandom rng, float wavelength, int octaves = 4)
    {
        _baseFreq = 1f / wavelength;
        _octaves = new float[octaves][];
        for (int o = 0; o < octaves; o++)
        {
            _octaves[o] = new float[Lattice * Lattice];
            for (int i = 0; i < _octaves[o].Length; i++) _octaves[o][i] = (float)rng.NextDouble();
        }
    }

    public float At(float x, float y, float persistence = 0.4f)
    {
        float sum = 0, amp = 1, norm = 0, freq = _baseFreq;
        for (int o = 0; o < _octaves.Length; o++)
        {
            sum += amp * Sample(_octaves[o], x * freq, y * freq);
            norm += amp;
            amp *= persistence;
            freq *= 2f;
        }
        return sum / norm;
    }

    /// <summary>Grate: 1 auf den Kämmen, 0 in den Tälern dazwischen.</summary>
    public float Ridged(float x, float y, float persistence = 0.5f) => 1 - MathF.Abs(2 * At(x, y, persistence) - 1);

    private static float Sample(float[] lat, float fx, float fy)
    {
        int x0 = (int)MathF.Floor(fx), y0 = (int)MathF.Floor(fy);
        float tx = Fade(fx - x0), ty = Fade(fy - y0);
        float V(int x, int y) => lat[((y % Lattice + Lattice) % Lattice) * Lattice + ((x % Lattice + Lattice) % Lattice)];
        float a = Lerp(V(x0, y0), V(x0 + 1, y0), tx);
        float b = Lerp(V(x0, y0 + 1), V(x0 + 1, y0 + 1), tx);
        return Lerp(a, b, ty);
    }

    private static float Fade(float t) => t * t * (3 - 2 * t);
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public static float SmoothStep(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0f, 1f); return t * t * (3 - 2 * t); }
}
