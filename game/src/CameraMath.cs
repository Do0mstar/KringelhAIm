using System.Collections.Generic;
using Godot;

namespace Kringelheim.Game;

/// <summary>Rechnung hinter der Kamera, ohne Szene (Tests: CameraMathTests).</summary>
public static class CameraMath
{
    private static float HalfTan(float fovDegrees) => Mathf.Tan(Mathf.DegToRad(fovDegrees) / 2f);

    /// <summary>Abstand, aus dem ein Bild der Höhe <paramref name="size"/> am Blickpunkt das Sichtfeld genau füllt.</summary>
    public static float Distance(float size, float fovDegrees) => size / (2f * HalfTan(fovDegrees));

    /// <summary>Bildhöhe in der Tiefe <paramref name="depth"/> vor der Kamera (Umkehrung von <see cref="Distance"/>).</summary>
    public static float SizeAt(float depth, float fovDegrees) => depth * 2f * HalfTan(fovDegrees);

    /// <summary>
    /// Neuer Blickpunkt, wenn die Bildhöhe auf das <paramref name="factor"/>-Fache geht und <paramref name="anchor"/> an
    /// seinem Platz im Bild bleiben soll. Gilt für beide Projektionen: Die Kamera rückt auf dem Strahl zum Anker.
    /// </summary>
    public static Vector3 ZoomAbout(Vector3 focus, Vector3 anchor, float factor) => anchor + (focus - anchor) * factor;

    /// <summary>Verschiebt einen Punkt entlang der Blickrichtung auf die Höhe y (im Bild bleibt er dabei am selben Platz).</summary>
    public static Vector3 SlideTo(Vector3 p, Vector3 forward, float y) =>
        Mathf.Abs(forward.Y) < 1e-3f ? p : p + forward * ((y - p.Y) / forward.Y);

    /// <summary>Freier Teil des Bildes in −1..1 (x nach rechts, y nach oben), neben Tafel und Leisten.</summary>
    public readonly record struct Frame(float Left, float Right, float Bottom, float Top);

    /// <summary>
    /// Blickpunkt und Bildhöhe, bei denen alle Punkte im freien Teil liegen. Passt schon die Vorgabe, bleibt sie, sonst
    /// rückt die Sicht auf die Mitte der Punkte und so weit heraus wie nötig.
    /// </summary>
    public static (Vector3 Focus, float Size) Fit(IReadOnlyList<Vector3> points, Basis view, Vector3 focus, float size, float fovDegrees, float aspect, Frame free)
    {
        float tan = HalfTan(fovDegrees);
        for (int i = 0; i < 60; i++)
        {
            float dist = Distance(size, fovDegrees);
            var eye = focus + view.Z * dist;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            bool behind = false;
            foreach (var p in points)
            {
                var d = p - eye;
                float depth = -d.Dot(view.Z);
                if (depth < 0.1f * dist) { behind = true; break; }
                float x = d.Dot(view.X) / (depth * tan * aspect), y = d.Dot(view.Y) / (depth * tan);
                x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
            }
            if (behind) { size *= 1.3f; continue; }
            if (x0 >= free.Left && x1 <= free.Right && y0 >= free.Bottom && y1 <= free.Top) break;
            focus += view.X * (((x0 + x1) - (free.Left + free.Right)) / 2f * dist * tan * aspect)
                   + view.Y * (((y0 + y1) - (free.Bottom + free.Top)) / 2f * dist * tan);
            if (x1 - x0 > free.Right - free.Left || y1 - y0 > free.Top - free.Bottom) size *= 1.06f;
        }
        return (focus, size);
    }
}
