using System;
using System.Collections.Generic;
using System.Numerics;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Förmlinge sind aus Knete (Adrian, 23.12.2026: „dass sie sich dann so durchglitschen“): Unter niedrigen Ästen ducken sie
/// sich breit, zwischen engen Ästen werden sie schmal und dafür länger, das Volumen bleibt. Reine Rechnung in Metern
/// relativ zum Startfeld des Baus, nur Darstellung: Frei Gebautes versperrt in der Simulation keinen Weg.
/// </summary>
public static class Knete
{
    /// <summary>Flacher oder schmaler als dieser Anteil wird niemand.</summary>
    public const float Min = 0.4f;
    /// <summary>So viel Luft (m) lässt er zu Ästen und Dach.</summary>
    public const float Slack = 0.03f;

    /// <param name="Tall">Höhe als Anteil (1 = normal), Folge der Kopffreiheit.</param>
    /// <param name="Narrow">Breite entlang <paramref name="Side"/> als Anteil.</param>
    /// <param name="Side">Richtung, aus der es drückt (waagrecht, Länge 1).</param>
    public readonly record struct Squeeze(float Tall, float Narrow, Vector3 Side)
    {
        public static readonly Squeeze None = new(1f, 1f, Vector3.UnitX);
    }

    /// <summary>Wie ein Förmling mit dieser Höhe und diesem Halbmesser zwischen die Teile um <paramref name="at"/> passt.</summary>
    public static Squeeze Fit(IEnumerable<CraftPart> parts, Vector3 at, float height, float radius)
    {
        float head = height, gap = radius;
        var side = Vector3.UnitX;
        foreach (var p in parts)
        {
            if (p.Kind != CraftKind.Stick)
            {
                // Dach aus Blättern (oder ein Stein obendrauf); was am Boden liegt, stört nicht
                foreach (var (dx, dz) in Around)
                    if (p.HeightAt(at.X + dx * radius, at.Z + dz * radius) is { } y && y - p.HalfHeight - at.Y is var room && room > height * 0.25f)
                        head = MathF.Min(head, room - Slack);
                continue;
            }
            foreach (var s in p.Segments)
            {
                // Das Stück in Schritten abgehen: was über ihm ist, drückt von oben, was neben ihm ist, von der Seite
                var d = s.To - s.From;
                int steps = Math.Clamp((int)(d.Length() / 0.08f), 1, 40);
                for (int k = 0; k <= steps; k++)
                {
                    var q = s.From + d * ((float)k / steps) - at;
                    float flat = MathF.Sqrt(q.X * q.X + q.Z * q.Z) - s.Radius;
                    if (flat >= radius || q.Y < 0.1f || q.Y - s.Radius > height) continue;
                    // steile Stücke sind Pfosten, flache über der Körpermitte sind Stangen zum Drunterdurchkriechen
                    bool above = MathF.Abs(d.Y) < d.Length() * 0.7f && q.Y > height * 0.45f;
                    if (above) head = MathF.Min(head, q.Y - s.Radius - Slack);
                    else if (flat - Slack < gap)
                    {
                        gap = flat - Slack;
                        var n = new Vector3(q.X, 0, q.Z);
                        if (n.LengthSquared() > 1e-6f) side = Vector3.Normalize(n);
                    }
                }
            }
        }
        return new Squeeze(Math.Clamp(head / height, Min, 1f), Math.Clamp(gap / radius, Min, 1f), side);
    }

    private static readonly (float X, float Z)[] Around = { (0, 0), (0.6f, 0), (-0.6f, 0), (0, 0.6f), (0, -0.6f) };

    /// <summary>Volumentreue Streckung: (hoch, entlang der Druckrichtung, quer dazu).</summary>
    public static (float Up, float Across, float Along) Shape(float tall, float narrow)
    {
        // Ducken macht rundum breiter, Quetschen macht in den beiden anderen Richtungen länger
        float wide = 1f / MathF.Sqrt(tall), stretch = 1f / MathF.Sqrt(narrow);
        float up = tall < 0.98f ? tall : tall * stretch; // unter einem Dach kann er nicht nach oben ausweichen
        float across = narrow * (narrow < 0.98f ? 1f : wide);
        return (up, across, MathF.Min(2f, 1f / (up * across)));
    }
}
