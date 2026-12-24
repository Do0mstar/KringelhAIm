using System;
using Godot;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Game.Ui;

/// <summary>
/// Der Beziehungsstern (docs/beziehungsstern.md, 2): sechs Achsen mit eingeritzten Zeichen und Namen. Eigene Gefühle sind
/// eine gefüllte Fläche, Vermutungen eine gestrichelte Linie; Unbekanntes trägt ein Fragezeichen und unterbricht sie.
/// </summary>
public partial class StarView : Control
{
    private static readonly Color Ink = new("#4a2e1a"), Faint = new("#4a2e1a", 0.28f), Fill = new("#d98a4e", 0.55f);
    private readonly float?[] _values = new float?[Bond.Feelings];
    private bool _guess;

    public override void _Ready() => CustomMinimumSize = new Vector2(370, 290);

    public void Show(Bond? bond, bool guess, long tick, Calendar cal)
    {
        bool changed = guess != _guess;
        _guess = guess;
        for (int i = 0; i < _values.Length; i++)
        {
            var f = (Feeling)i;
            float? v = bond == null ? guess ? null : EncounterCatalog.Default.Start.Of(f)
                : bond.Knows(f) ? MathF.Round(bond.Of(f, tick, cal)) : null;
            changed |= v != _values[i];
            _values[i] = v;
        }
        if (changed) QueueRedraw();
    }

    private static Vector2 Axis(int i) => Vector2.FromAngle(-Mathf.Pi / 2f + i * Mathf.Tau / Bond.Feelings);

    public override void _Draw()
    {
        const float radius = 84f;
        var middle = new Vector2(Size.X / 2f, 146f);
        foreach (float ring in new[] { 0.5f, 1f })
            for (int i = 0; i < Bond.Feelings; i++) DrawLine(middle + Axis(i) * radius * ring, middle + Axis((i + 1) % 6) * radius * ring, Faint, ring == 1f ? 2.5f : 1.5f, true);
        for (int i = 0; i < Bond.Feelings; i++) DrawLine(middle, middle + Axis(i) * radius, Faint, 1.5f, true);

        Vector2 At(int i) => middle + Axis(i) * radius * Mathf.Max(0.05f, (_values[i] ?? 0f) / 100f);
        if (!_guess)
        {
            var points = new Vector2[Bond.Feelings];
            for (int i = 0; i < points.Length; i++) points[i] = At(i);
            // Dreiecke einzeln: Der Stern ist oft eingebuchtet
            for (int i = 0; i < points.Length; i++) DrawColoredPolygon(new[] { middle, points[i], points[(i + 1) % 6] }, Fill);
        }
        for (int i = 0; i < Bond.Feelings; i++)
        {
            int next = (i + 1) % 6;
            if (_values[i] == null || _values[next] == null) continue;
            if (_guess) DrawDashedLine(At(i), At(next), Ink, 3f, 7f, true, true);
            else DrawLine(At(i), At(next), Ink, 3f, true);
        }

        var font = GetThemeFont("font", "PaperLabel");
        for (int i = 0; i < Bond.Feelings; i++)
        {
            if (_values[i] != null) DrawCircle(At(i), 4.5f, Ink);
            else DrawString(font, middle + Axis(i) * radius * 0.62f + new Vector2(-6, 8), "?", HorizontalAlignment.Left, -1, 24, Ink);
            var f = (Feeling)i;
            var corner = middle + Axis(i) * (radius + 24f);
            DrawSign(f, corner);
            string name = BondWords.NameOf(f);
            float width = font.GetStringSize(name, HorizontalAlignment.Left, -1, 16).X;
            var at = i switch
            {
                0 => corner + new Vector2(20, 6),
                3 => corner + new Vector2(20, 6),
                1 or 2 => corner + new Vector2(-width / 2f + 32f, 32),
                _ => corner + new Vector2(-width / 2f - 32f, 32),
            };
            DrawString(font, at, name, HorizontalAlignment.Left, -1, 16, Ink);
        }
    }

    /// <summary>Einfache Zeichen, wie in Holz geritzt; sie müssen ohne Farbe funktionieren.</summary>
    private void DrawSign(Feeling f, Vector2 c)
    {
        const float s = 13f, w = 2.6f;
        void Path(bool closed, params Vector2[] p)
        {
            for (int i = 0; i + (closed ? 0 : 1) < p.Length; i++) DrawLine(c + p[i] * s, c + p[(i + 1) % p.Length] * s, Ink, w, true);
        }
        switch (f)
        {
            case Feeling.Romance: // Herz
                var heart = new Vector2[24];
                for (int i = 0; i < heart.Length; i++)
                {
                    float t = Mathf.Tau * i / heart.Length, sin = Mathf.Sin(t);
                    heart[i] = new Vector2(16 * sin * sin * sin, -(13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t))) / 16f;
                }
                Path(true, heart);
                break;
            case Feeling.Affection: // lachendes Gesicht
                DrawArc(c, s, 0, Mathf.Tau, 28, Ink, w, true);
                DrawCircle(c + new Vector2(-0.35f, -0.25f) * s, 2f, Ink);
                DrawCircle(c + new Vector2(0.35f, -0.25f) * s, 2f, Ink);
                DrawArc(c + new Vector2(0, 0.05f) * s, s * 0.55f, 0.35f, Mathf.Pi - 0.35f, 12, Ink, w, true);
                break;
            case Feeling.Trust: // ein Wort, das gilt: Sprechblase mit Haken
                Path(true, new(-1, -0.85f), new(1, -0.85f), new(1, 0.5f), new(-0.1f, 0.5f), new(-0.55f, 1.05f), new(-0.55f, 0.5f), new(-1, 0.5f));
                Path(false, new(-0.45f, -0.2f), new(-0.1f, 0.15f), new(0.5f, -0.5f));
                break;
            case Feeling.Attachment: // zwei Ringe ineinander
                DrawArc(c + new Vector2(-0.42f, 0) * s, s * 0.72f, 0, Mathf.Tau, 24, Ink, w, true);
                DrawArc(c + new Vector2(0.42f, 0) * s, s * 0.72f, 0, Mathf.Tau, 24, Ink, w, true);
                break;
            case Feeling.Care: // Schild
                Path(true, new(-0.85f, -0.8f), new(0, -1f), new(0.85f, -0.8f), new(0.8f, 0.15f), new(0.45f, 0.7f), new(0, 1.05f), new(-0.45f, 0.7f), new(-0.8f, 0.15f));
                break;
            default: // Stern
                var star = new Vector2[10];
                for (int i = 0; i < star.Length; i++) star[i] = Vector2.FromAngle(-Mathf.Pi / 2f + i * Mathf.Pi / 5f) * (i % 2 == 0 ? 1.1f : 0.48f);
                Path(true, star);
                break;
        }
    }
}
