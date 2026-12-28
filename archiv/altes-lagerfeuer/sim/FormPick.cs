namespace Kringelheim.Sim.Bauen;

/// <summary>Welche Fläche der Mausstrahl im Bauraum trifft.</summary>
public enum FormFace { Ground, Top, Side }

/// <summary>
/// Treffer des Mausstrahls im Bauraum. <see cref="Cell"/> ist die getroffene Zelle (bei <see cref="FormFace.Ground"/> die
/// Bodenzelle mit K = -1), <see cref="Block"/> der getroffene Block (oder null). <see cref="Target"/> ist die Grundrisszelle,
/// auf die eine neue Form käme: auf der Oberseite dieselbe Spalte, an einer Seitenfläche die Zelle daneben.
/// <see cref="Height"/> ist die Höhe des Treffpunkts in Zellen (für das Ziehen in dieser Ebene).
/// </summary>
public readonly record struct FormHit(FormCell Cell, FormBlock? Block, FormFace Face, (int I, int J) Target, float Height);

/// <summary>
/// Zielen im Bauraum (ADR 0025, Baumodus): Ein Strahl läuft durch das Formraster, der vorderste gefüllte Block oder der
/// Boden zählt. Koordinaten in Zellen relativ zur Mitte der Feldoberfläche: x → I, y (oben) → K, z → J.
/// </summary>
public static class FormPick
{
    /// <summary>Höchste Zelle, über der der Strahl beginnt (über MaxHeight ist nie etwas).</summary>
    private const float Ceiling = FormGrid.MaxHeight + 1;

    /// <summary>
    /// Verfolgt den Strahl (Ursprung o, Richtung d, beide in Zellen) durch das Raster. Null, wenn er nach oben zeigt.
    /// </summary>
    public static FormHit? Cast(FormPlot plot, (float X, float Y, float Z) o, (float X, float Y, float Z) d)
    {
        if (d.Y >= -1e-6f) return null;
        // Ursprung bis knapp unter die Decke vorziehen
        if (o.Y > Ceiling)
        {
            float t = (Ceiling - o.Y) / d.Y;
            o = (o.X + d.X * t, Ceiling, o.Z + d.Z * t);
        }
        int i = (int)MathF.Floor(o.X), k = (int)MathF.Floor(o.Y), j = (int)MathF.Floor(o.Z);
        int si = Math.Sign(d.X), sk = -1, sj = Math.Sign(d.Z);
        float Next(float p, float dir, int cell) => dir > 0 ? (cell + 1 - p) / dir : dir < 0 ? (cell - p) / dir : float.PositiveInfinity;
        float tI = Next(o.X, d.X, i), tK = Next(o.Y, d.Y, k), tJ = Next(o.Z, d.Z, j);
        float dI = d.X != 0 ? MathF.Abs(1f / d.X) : float.PositiveInfinity;
        float dK = MathF.Abs(1f / d.Y);
        float dJ = d.Z != 0 ? MathF.Abs(1f / d.Z) : float.PositiveInfinity;
        FormFace face = FormFace.Top;
        int pi = i, pj = j;
        float tNow = 0f;
        for (int step = 0; step < 512; step++)
        {
            if (k < 0)
            {
                // Boden: Punkt auf y = 0
                float tg = -o.Y / d.Y;
                float gx = o.X + d.X * tg, gz = o.Z + d.Z * tg;
                var cell = ((int)MathF.Floor(gx), (int)MathF.Floor(gz));
                return new FormHit(new FormCell(cell.Item1, cell.Item2, -1), null, FormFace.Ground, cell, 0f);
            }
            if (k < FormGrid.MaxHeight && plot.ShapeAt(new FormCell(i, j, k)) is { } block)
            {
                var target = face == FormFace.Side ? (pi, pj) : (i, j);
                float h = face == FormFace.Top ? k + 1 : o.Y + d.Y * tNow;
                return new FormHit(new FormCell(i, j, k), block, face, target, h);
            }
            pi = i; pj = j;
            if (tK <= tI && tK <= tJ) { tNow = tK; k += sk; tK += dK; face = FormFace.Top; }
            else if (tI <= tJ) { tNow = tI; i += si; tI += dI; face = FormFace.Side; }
            else { tNow = tJ; j += sj; tJ += dJ; face = FormFace.Side; }
        }
        return null;
    }

    /// <summary>Zelle, in der der Strahl die waagrechte Ebene in Höhe <paramref name="height"/> (Zellen) schneidet.</summary>
    public static (int I, int J) OnPlane((float X, float Y, float Z) o, (float X, float Y, float Z) d, float height)
    {
        if (MathF.Abs(d.Y) < 1e-6f) return ((int)MathF.Floor(o.X), (int)MathF.Floor(o.Z));
        float t = (height - o.Y) / d.Y;
        return ((int)MathF.Floor(o.X + d.X * t), (int)MathF.Floor(o.Z + d.Z * t));
    }
}
