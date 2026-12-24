using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Game.Views;

/// <summary>
/// Bilder der Bildblasen (Plan Beziehungen, 1.6): ein Gesicht in Form und Farbe des Gemeinten, daneben ein Zeichen. Träume
/// stehen in einer Wolke, alles andere in einer Sprechblase. Gerechnet statt gemalt, je Bild nur einmal und im Hintergrund:
/// Ein neues Bild braucht rund 10 ms, das wäre ein Ruckler.
/// </summary>
public static class PictureBubble
{
    /// <summary>Höhe des Bilds in Pixeln; breiter, wenn Gesicht und Zeichen nebeneinander stehen.</summary>
    public const int Pixels = 96;

    private static readonly Dictionary<(FormShape?, Color, Sign, bool), ImageTexture> Cache = new();
    private static readonly Dictionary<(FormShape?, Color, Sign, bool), Task<(int Width, byte[] Rgba)>> Open = new();
    private static readonly Color Ink = new("#2b2622"), Paper = new("#fffaf0");

    /// <summary>Das Bild, oder null, solange es noch entsteht (ein paar Bilder später noch einmal fragen).</summary>
    public static ImageTexture? Get(Foermling? about, Sign sign, bool dream)
    {
        var key = (about?.Shape, about != null ? VillagerView.ColorOf(about) : default, sign, dream);
        if (Cache.TryGetValue(key, out var texture)) return texture;
        if (!Open.TryGetValue(key, out var work)) Open[key] = work = Task.Run(() => Draw(key.Item1, key.Item2, sign, dream));
        if (!work.IsCompleted) return null;
        Open.Remove(key);
        var (width, rgba) = work.Result;
        var img = Image.CreateFromData(width, Pixels, false, Image.Format.Rgba8, rgba);
        img.GenerateMipmaps();
        return Cache[key] = ImageTexture.CreateFromImage(img);
    }

    private static (int, byte[]) Draw(FormShape? face, Color color, Sign sign, bool dream)
    {
        float width = face != null && sign != Sign.None ? 1.6f : 1.05f; // Höhe = 1
        int w = (int)(width * Pixels);
        var rgba = new byte[w * Pixels * 4];
        const int n = 3; // Kantenglättung: n × n Proben je Pixel
        for (int py = 0; py < Pixels; py++)
            for (int px = 0; px < w; px++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int s = 0; s < n * n; s++)
                {
                    var c = At(new Vector2((px + (s % n + 0.5f) / n) / Pixels, (py + (s / n + 0.5f) / n) / Pixels), width, face, color, sign, dream);
                    (r, g, b, a) = (r + c.R * c.A, g + c.G * c.A, b + c.B * c.A, a + c.A);
                }
                if (a <= 0f) continue;
                int at = (py * w + px) * 4;
                (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (Byte(r / a), Byte(g / a), Byte(b / a), Byte(a / (n * n)));
            }
        return (w, rgba);
    }

    private static byte Byte(float x) => (byte)Mathf.Clamp(x * 255f + 0.5f, 0f, 255f);

    /// <summary>Farbe an einer Stelle; y zeigt nach unten.</summary>
    private static Color At(Vector2 p, float width, FormShape? face, Color color, Sign sign, bool dream)
    {
        var middle = new Vector2(width / 2f, 0.4f);
        float edge = dream ? Cloud(p, middle, width) : Speech(p, middle, width);
        if (edge > 0f) return default;
        if (edge > -0.035f) return Ink;
        if (face != null)
        {
            var q = (p - new Vector2(sign != Sign.None ? 0.47f : width / 2f, 0.4f)) / 0.23f;
            if (Face(q, face.Value, color) is { } c) return c;
        }
        if (sign != Sign.None)
        {
            var q = (p - new Vector2(face != null ? width - 0.45f : width / 2f, 0.4f)) / 0.22f;
            if (SignAt(q, sign) is { } c) return c;
        }
        return Paper;
    }

    // Umrisse: Abstand zum Rand, innen negativ

    private static float Speech(Vector2 p, Vector2 middle, float width)
    {
        const float round = 0.2f;
        var d = (p - middle).Abs() - new Vector2(width / 2f - 0.03f - round, 0.37f - round);
        float box = new Vector2(Mathf.Max(d.X, 0), Mathf.Max(d.Y, 0)).Length() + Mathf.Min(Mathf.Max(d.X, d.Y), 0) - round;
        // Zipfel nach unten
        float down = p.Y - 0.7f, half = 0.11f * (1f - down / 0.27f);
        float tail = down < 0f ? 1f : Mathf.Max(Mathf.Abs(p.X - middle.X) - half, down - 0.27f);
        return Mathf.Min(box, tail);
    }

    private static float Cloud(Vector2 p, Vector2 middle, float width)
    {
        float best = 1f;
        int bumps = width > 1.2f ? 12 : 9;
        for (int i = 0; i < bumps; i++)
        {
            float a = Mathf.Tau * i / bumps;
            var c = middle + new Vector2(Mathf.Cos(a) * (width / 2f - 0.2f), Mathf.Sin(a) * 0.21f);
            best = Mathf.Min(best, p.DistanceTo(c) - 0.165f);
        }
        var e = (p - middle) / new Vector2(width / 2f - 0.15f, 0.27f);
        best = Mathf.Min(best, (e.Length() - 1f) * 0.27f);
        // zwei Blasen darunter: gedacht, nicht gesagt
        best = Mathf.Min(best, p.DistanceTo(middle + new Vector2(-0.06f, 0.45f)) - 0.065f);
        return Mathf.Min(best, p.DistanceTo(middle + new Vector2(0.02f, 0.555f)) - 0.043f);
    }

    /// <summary>Gesicht in −1..1: Form und Farbe wie die Figur, zwei Augen.</summary>
    private static Color? Face(Vector2 q, FormShape shape, Color color)
    {
        float d = shape switch
        {
            FormShape.Circle => q.Length() - 1f,
            FormShape.Triangle => Mathf.Max(q.Y - 0.9f, (Mathf.Abs(q.X) * 1.8f - (q.Y + 1f)) / 2.06f),
            _ => Mathf.Max(Mathf.Abs(q.X), Mathf.Abs(q.Y)) - 0.88f,
        };
        if (d > 0f) return null;
        var eye = new Vector2(Mathf.Abs(q.X) - 0.3f, q.Y - (shape == FormShape.Triangle ? 0.35f : -0.1f));
        if (eye.Length() < 0.13f) return Ink;
        if (eye.Length() < 0.25f) return Colors.White;
        return d > -0.13f ? color.Darkened(0.45f) : color;
    }

    private static Color? SignAt(Vector2 q, Sign sign)
    {
        switch (sign)
        {
            case Sign.Heart:
            {
                float x = q.X * 1.25f, y = -q.Y * 1.2f + 0.1f, k = x * x + y * y - 1f;
                return k * k * k - x * x * y * y * y <= 0f ? new Color("#d8453e") : null;
            }
            case Sign.Flash:
                return Inside(q, Bolt) ? new Color("#e0a11b") : null;
            case Sign.Question:
            {
                var c = q - new Vector2(0, -0.45f);
                bool bow = Mathf.Abs(c.Length() - 0.42f) < 0.15f && !(c.X < 0f && c.Y > 0f);
                bool stem = Mathf.Abs(q.X) < 0.15f && q.Y > -0.18f && q.Y < 0.42f;
                return bow || stem || q.DistanceTo(new Vector2(0, 0.78f)) < 0.19f ? new Color("#3d6fa8") : null;
            }
            case Sign.Tear:
            {
                var c = q - new Vector2(0, 0.35f);
                bool tip = q.Y is > -0.95f and < 0.35f && Mathf.Abs(q.X) < 0.56f * (q.Y + 0.95f) / 1.3f;
                return tip || c.Length() < 0.58f ? new Color("#4c9bd6") : null;
            }
            case Sign.Note:
            {
                var head = (q - new Vector2(-0.3f, 0.62f)).Rotated(0.35f) / new Vector2(0.42f, 0.3f);
                bool stem = q.X is > -0.02f and < 0.14f && q.Y is > -0.9f and < 0.6f;
                float t = q.X - 0.06f;
                bool flag = t is > 0f and < 0.6f && q.Y > -0.9f + t * 0.9f && q.Y < -0.5f + t * 0.75f;
                return head.Length() < 1f || stem || flag ? Ink : null;
            }
            case Sign.Bed:
            {
                bool frame = Mathf.Abs(q.X) < 0.95f && q.Y is > 0.25f and < 0.5f || Mathf.Abs(Mathf.Abs(q.X) - 0.85f) < 0.1f && q.Y is > -0.1f and < 0.75f;
                if (frame) return new Color("#8a5a33");
                if (q.X is > -0.72f and < -0.25f && q.Y is > -0.12f and < 0.25f) return new Color("#d9c9a8");
                return q.X is >= -0.25f and < 0.75f && q.Y is > -0.02f and < 0.25f ? new Color("#6b9a5b") : null;
            }
            case Sign.Food:
            {
                // drei Beeren mit Blatt
                foreach (var c in new[] { new Vector2(-0.4f, 0.4f), new Vector2(0.4f, 0.4f), new Vector2(0f, -0.15f) })
                    if (q.DistanceTo(c) < 0.4f) return q.DistanceTo(c + new Vector2(-0.12f, -0.12f)) < 0.09f ? Colors.White : new Color("#b23a5a");
                var leaf = (q - new Vector2(0.3f, -0.72f)).Rotated(0.5f) / new Vector2(0.4f, 0.17f);
                return leaf.Length() < 1f ? new Color("#5c8f4a") : null;
            }
            case Sign.Fire:
            {
                // zwei gekreuzte Äste, darüber eine Flamme mit hellem Kern
                foreach (float turn in new[] { 0.35f, -0.35f })
                {
                    var c = (q - new Vector2(0, 0.72f)).Rotated(turn);
                    if (Mathf.Abs(c.X) < 0.85f && Mathf.Abs(c.Y) < 0.12f) return new Color("#8a5a33");
                }
                if (Flame(q, 1f)) return Flame((q - new Vector2(0, 0.22f)) / 0.52f, 1f) ? new Color("#f6cf4b") : new Color("#e0662b");
                return null;
            }
            case Sign.Fish:
            {
                var body = q - new Vector2(-0.18f, 0f);
                if ((body - new Vector2(-0.4f, -0.1f)).Length() < 0.1f) return Ink;
                bool tail = q.X is > 0.35f and < 0.95f && Mathf.Abs(q.Y) < (q.X - 0.3f) * 0.85f;
                return (body / new Vector2(0.75f, 0.45f)).Length() < 1f || tail ? new Color("#5b8fae") : null;
            }
            case Sign.Paw:
            {
                foreach (var c in new[] { new Vector2(-0.68f, -0.12f), new Vector2(-0.25f, -0.6f), new Vector2(0.25f, -0.6f), new Vector2(0.68f, -0.12f) })
                    if (((q - c) / new Vector2(0.2f, 0.27f)).Length() < 1f) return new Color("#6b4a35");
                return ((q - new Vector2(0, 0.38f)) / new Vector2(0.55f, 0.45f)).Length() < 1f ? new Color("#6b4a35") : null;
            }
            case Sign.Log:
            {
                // drei gestapelte Stämme, von vorn
                foreach (var c in new[] { new Vector2(-0.46f, 0.4f), new Vector2(0.46f, 0.4f), new Vector2(0f, -0.38f) })
                {
                    float d = q.DistanceTo(c);
                    if (d < 0.45f) return d > 0.35f ? new Color("#6f4526") : d is > 0.14f and < 0.21f ? new Color("#a9743f") : new Color("#d3a266");
                }
                return null;
            }
            default: return null;
        }
    }

    /// <summary>Flamme: unten rund, oben spitz.</summary>
    private static bool Flame(Vector2 q, float size)
    {
        var c = q - new Vector2(0, 0.15f);
        return c.Length() < 0.5f * size || q.Y is > -1f and < 0.15f && Mathf.Abs(q.X + 0.1f * Mathf.Sin(q.Y * 5f)) < 0.5f * (q.Y + 1f) / 1.15f;
    }

    private static readonly Vector2[] Bolt = { new(0.25f, -1f), new(-0.55f, 0.15f), new(-0.05f, 0.15f), new(-0.25f, 1f), new(0.6f, -0.25f), new(0.08f, -0.25f) };

    private static bool Inside(Vector2 p, Vector2[] shape)
    {
        bool inside = false;
        for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
            if (shape[i].Y > p.Y != shape[j].Y > p.Y && p.X < (shape[j].X - shape[i].X) * (p.Y - shape[i].Y) / (shape[j].Y - shape[i].Y) + shape[i].X)
                inside = !inside;
        return inside;
    }
}
