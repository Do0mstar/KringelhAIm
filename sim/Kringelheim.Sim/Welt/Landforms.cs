using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Welt;

// Rohhöhen grob: Meer < 0,38 (SeaHeight) < Hügelland ~0,4–0,6 < Gebirge bis ~1,1.
// Strukturbreiten in Feldbreiten (absolut), damit eine größere Karte mehr Landschaft zeigt statt gröberer.

/// <summary>Grundland: sanft gewelltes Hügelland über die ganze Karte.</summary>
public sealed class Hills : ILandform
{
    public float Base { get; init; } = 0.5f;
    public float Amplitude { get; init; } = 0.35f;
    public float Wavelength { get; init; } = 40f;
    /// <summary>Gefälle vom Gebirge zum Meer, damit Wasser zur Küste abläuft statt im Tiefland zu stehen.</summary>
    public float Tilt { get; init; } = 0.16f;

    private ValueNoise _noise = null!;

    public void Prepare(SimRandom rng, float worldWidth, float worldDepth) => _noise = new ValueNoise(rng, Wavelength);

    public float Height(in LandscapePoint p) =>
        Base + Tilt * (0.5f - p.Depth) + Amplitude * (_noise.At(p.X, p.Y) - 0.5f) * 2f;
}

/// <summary>
/// Gebirge auf der Seite gegenüber dem Meer: steigt vom Gebirgsfuß zum Kartenrand an, Grate und Täler
/// aus Grat-Rauschen. Die Täler geben Bächen aus den Quellen ihren Weg vor.
/// </summary>
public sealed class Mountains : ILandform
{
    /// <summary>Tiefe (0 = Gebirgsrand, 1 = Meeresrand), bei der das Gebirge beginnt.</summary>
    public float Foot { get; init; } = 0.34f;
    /// <summary>Wie weit der Gebirgsfuß entlang der Karte vor- und zurückspringt.</summary>
    public float FootWobble { get; init; } = 0.1f;
    public float Lift { get; init; } = 0.15f;
    public float RidgeHeight { get; init; } = 0.5f;
    public float Wavelength { get; init; } = 18f;

    private ValueNoise _ridges = null!, _foot = null!;

    public void Prepare(SimRandom rng, float worldWidth, float worldDepth)
    {
        _ridges = new ValueNoise(rng, Wavelength);
        _foot = new ValueNoise(rng, 60f, 2);
    }

    public float Height(in LandscapePoint p)
    {
        float foot = Foot + FootWobble * (_foot.At(p.Across * 200f, 0) - 0.5f) * 2f;
        if (p.Depth >= foot) return 0f;
        float m = ValueNoise.SmoothStep(0f, 1f, (foot - p.Depth) / foot);
        // Grate gespitzt (Quadrat): schmale Kämme mit steilen Flanken, breite Täler dazwischen
        float ridge = _ridges.Ridged(p.X, p.Y);
        return m * (Lift + RidgeHeight * ridge * ridge);
    }
}

/// <summary>
/// Küste auf der Meeresseite: Ab der Küstenlinie fällt das Land unter den Meeresspiegel. Die Linie springt
/// entlang der Küste vor und zurück (Buchten, Landzungen); der Kartenrand auf dieser Seite ist immer Meer.
/// </summary>
public sealed class Coast : ILandform
{
    /// <summary>Tiefe (0 = Gebirgsrand, 1 = Meeresrand) der mittleren Küstenlinie.</summary>
    public float Line { get; init; } = 0.86f;
    public float Wobble { get; init; } = 0.07f;
    public float Drop { get; init; } = 0.35f;
    /// <summary>Breite des Abfalls zum Meer als Anteil der Kartentiefe: klein = Steilküste, groß = flacher Strand.</summary>
    public float Shelf { get; init; } = 0.08f;

    private ValueNoise _line = null!;

    public void Prepare(SimRandom rng, float worldWidth, float worldDepth) => _line = new ValueNoise(rng, 36f, 3);

    public float Height(in LandscapePoint p)
    {
        // Linie aus 2D-Rauschen nahe der Küste: ergibt Buchten statt einer glatten Welle
        float line = Line + Wobble * (_line.At(p.X, p.Y * 0.5f) - 0.5f) * 2f;
        float drop = Drop * ValueNoise.SmoothStep(line - Shelf, line + Shelf * 0.5f, p.Depth);
        float edge = 0.5f * ValueNoise.SmoothStep(0.93f, 1f, p.Depth); // Rand sicher unter Wasser
        return -(drop + edge);
    }
}
