namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Sinneswerte eines einzelnen Lebewesens (Phase 2, ADR 0018): Artwert × eigene Streuung. Die Werte sind die Anlage, die
/// in Phase 7 vererbt wird (Mittel der Eltern plus kleine Abweichung). <see cref="Practice"/> ist Übung: wirkt
/// multiplikativ auf alle Reichweiten, Start 1; später für Förmlinge durch Training steigerbar.
/// </summary>
public readonly record struct Senses(float Sight, float SightAngle, float Hearing, float Smell, float Practice = 1f)
{
    /// <summary>Genau die Artwerte, ohne Streuung.</summary>
    public static Senses Of(CreatureSpecies s) => new(s.Sight, Math.Clamp(s.SightAngle, 10f, 360f), s.Hearing, s.Smell);

    /// <summary>Artwerte, jeder Wert unabhängig um bis zu ±<paramref name="spread"/> gestreut.</summary>
    public static Senses Draw(CreatureSpecies s, Core.SimRandom rng, float spread)
    {
        float V() => 1f + spread * (2f * (float)rng.NextDouble() - 1f);
        return new(s.Sight * V(), Math.Clamp(s.SightAngle * V(), 10f, 360f), s.Hearing * V(), s.Smell * V());
    }

    /// <summary>
    /// Sichtweite in Feldern bei Tag ohne Deckung. Sichtbudget: Die Kegelfläche ist je Art fest, ein breiterer Kegel reicht
    /// weniger weit (Reichweite ∝ √(1/Winkel); doppelter Winkel ≈ 70 %). Bezug ist der Winkel der Art.
    /// </summary>
    public float SightRange(CreatureSpecies s) => Sight * MathF.Sqrt(Math.Clamp(s.SightAngle, 10f, 360f) / SightAngle) * Practice;

    /// <summary>So weit hört das Lebewesen ein rennendes Tier; ein gehendes halb so weit.</summary>
    public float HearingRange => Hearing * Practice;

    /// <summary>Halbe Kegelbreite im Bogenmaß.</summary>
    public float HalfAngle => SightAngle * (MathF.PI / 360f);
}
