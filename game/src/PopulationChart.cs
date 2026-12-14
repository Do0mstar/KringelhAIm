using System.Linq;
using Godot;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>Populationskurven aus <see cref="Statistics"/>: Tiere oder Bewuchs, jede Gruppe mit eigener Skala.</summary>
public partial class PopulationChart : Control
{
    public Simulation Sim { get; set; } = null!;
    private int _mode; // 0 Tiere, 1 Bewuchs, 2 Fische, 3 Dorf, 4 aus
    private static readonly string[] Groups = { "Tiere", "Bewuchs", "Fische", "Dorf" };
    private double _redraw;

    public void Cycle()
    {
        _mode = (_mode + 1) % (Groups.Length + 1);
        Visible = _mode < Groups.Length;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _redraw += delta;
        if (_redraw > 0.25) { _redraw = 0; QueueRedraw(); }
    }

    public override void _Draw()
    {
        var stats = Sim.Statistics;
        if (stats == null || _mode >= Groups.Length || Groups[_mode] == "Dorf") return;
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, new Color(0.12f, 0.13f, 0.12f, 0.78f));
        var font = GetThemeDefaultFont();
        string group = Groups[_mode];
        DrawString(font, new Vector2(10, 18), $"{group} (C: umschalten)", HorizontalAlignment.Left, -1, 16, new Color(0.9f, 0.9f, 0.85f));

        var idx = Enumerable.Range(0, stats.Series.Count).Where(i => stats.Series[i].Group == group).ToArray();
        var samples = stats.Samples;
        if (samples.Count < 2 || idx.Length == 0) return;

        float max = 1f;
        foreach (var s in samples) foreach (int i in idx) max = Mathf.Max(max, s.Values[i]);
        var plot = new Rect2(40, 28, Size.X - 185, Size.Y - 48);
        DrawLine(plot.Position + new Vector2(0, plot.Size.Y), plot.End, new Color(1, 1, 1, 0.25f));
        DrawString(font, new Vector2(6, plot.Position.Y + 10), $"{max:0}", HorizontalAlignment.Left, -1, 14, new Color(1, 1, 1, 0.6f));
        float d0 = samples[0].Day, d1 = Mathf.Max(d0 + 1, samples[^1].Day);
        int years = Mathf.FloorToInt(d1 / Sim.World.Calendar.DaysPerYear);
        for (int y = 1; y <= years; y++)
        {
            float x = plot.Position.X + (y * Sim.World.Calendar.DaysPerYear - d0) / (d1 - d0) * plot.Size.X;
            if (x < plot.Position.X) continue;
            DrawLine(new Vector2(x, plot.Position.Y), new Vector2(x, plot.End.Y), new Color(1, 1, 1, 0.08f));
            DrawString(font, new Vector2(x + 2, plot.End.Y + 14), $"Jahr {y + 1}", HorizontalAlignment.Left, -1, 13, new Color(1, 1, 1, 0.5f));
        }

        int legend = 0;
        foreach (int i in idx)
        {
            var color = ColorFor(stats.Series[i].Name, legend);
            var pts = new Vector2[samples.Count];
            for (int k = 0; k < samples.Count; k++)
            {
                float x = plot.Position.X + (samples[k].Day - d0) / (d1 - d0) * plot.Size.X;
                float y = plot.End.Y - samples[k].Values[i] / max * plot.Size.Y;
                pts[k] = new Vector2(x, y);
            }
            DrawPolyline(pts, color, 2f, true);
            float last = samples[^1].Values[i];
            DrawString(font, new Vector2(plot.End.X + 10, 40 + legend * 20), $"{stats.Series[i].Name} {last:0}", HorizontalAlignment.Left, -1, 14, color);
            legend++;
        }
    }

    private static readonly Color[] Distinct =
    {
        new("e0c27a"), new("c9844f"), new("8fb3c9"), new("d26a5c"), new("a7c47a"), new("b59bd1"), new("6fb7a6"),
    };

    private static Color ColorFor(string name, int index) => Distinct[index % Distinct.Length];
}
