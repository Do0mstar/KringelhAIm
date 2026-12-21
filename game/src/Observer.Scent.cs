using System;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game;

/// <summary>
/// Geruchsfeld (Phase 4, ADR 0021), Taste R: Geruch in der Luft je Feld rund um die Kamera, je stärker, desto kräftiger
/// orange. Gezeigt wird die Art des gewählten Tiers; Umschalt+R schaltet weiter durch alle Arten, Mensch und Aas
/// (danach wieder „Art des gewählten Tiers“). Felder über der Riechschwelle des gewählten Tiers sind hell umrandet: Dort
/// würde es diese Art riechen. Für Bildprüfungen wählt "-- --geruch=fuchs" das nächste Tier der Art, folgt ihm und zeigt
/// seinen Geruch. Nach den Gerüchen folgen die Reviermarken der markierenden Arten (ADR 0022, violett);
/// "-- --revier=fuchs" wählt einen Fuchs und zeigt die Reviermarken der Füchse.
/// </summary>
public partial class Observer
{
    private MeshInstance3D _scentView = null!;
    private ImmediateMesh _scentMesh = null!;
    private bool _showScent;
    private int _scentChannel = -1; // -1: Art des gewählten Tiers
    private string? _autoScent = Switches.Text("--geruch") ?? Switches.Text("--revier");
    private readonly bool _autoMarks = Switches.Text("--revier") != null;
    private long _scentTick = -1;
    private double _scentWait;
    private int _scentShown = -2;

    /// <summary>So weit um die Kamera (Felder) wird gezeichnet.</summary>
    private const int ScentRadius = 30;

    private void CreateScent()
    {
        _scentMesh = new ImmediateMesh();
        _scentView = new MeshInstance3D
        {
            Mesh = _scentMesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                VertexColorUseAsAlbedo = true,
                NoDepthTest = true,
            },
            Visible = false,
        };
        GetNode<Node3D>("../Presentation").AddChild(_scentView);
        _showScent = _autoScent != null;
    }

    private void ToggleScent(bool next)
    {
        var scent = _host.Sim.World.Scent;
        if (!next) { _showScent = !_showScent; return; }
        _showScent = true;
        _scentChannel = _scentChannel + 1 >= scent.Channels + scent.MarkChannels ? -1 : _scentChannel + 1;
        _scentTick = -1;
    }

    /// <summary>
    /// Der gezeigte Kanal: fest gewählt oder die Art des gewählten Tiers, -1 = nichts. Ab <c>Channels</c> sind es
    /// Reviermarken (<c>Channels + Markenkanal</c>).
    /// </summary>
    private int ScentChannel()
    {
        var scent = _host.Sim.World.Scent;
        if (_scentChannel >= 0 && _scentChannel < scent.Channels + scent.MarkChannels) return _scentChannel;
        if (_autoMarks && _autoScent != null)
        {
            int k = scent.MarkIds.ToList().IndexOf(_autoScent);
            if (k >= 0) return scent.Channels + k;
        }
        if (_selected is { } c) return scent.ChannelOf(c.Species);
        return _autoScent != null ? scent.ChannelOf(_autoScent) : -1;
    }

    private string ScentName(int channel)
    {
        var scent = _host.Sim.World.Scent;
        if (channel >= scent.Channels) return "Reviermarken " + SpeciesName(scent.MarkIds[channel - scent.Channels]);
        if (channel == scent.Human) return "Mensch";
        if (channel == scent.Carrion) return "Aas";
        return SpeciesName(scent.Ids[channel]);
    }

    private string SpeciesName(string id) => _host.Sim.World.Creatures.All.FirstOrDefault(x => x.Species.Id == id)?.Species.Name ?? id;

    private void UpdateScent(double delta)
    {
        if (_autoScent != null && _selected == null)
        {
            var target = _rig.Position - _creatures.Position;
            var pick = _host.Sim.World.Creatures.All.Where(x => x.Alive && x.Species.Id == _autoScent)
                .OrderBy(x => _creatures.LocalPositionOf(x).DistanceSquaredTo(target)).FirstOrDefault();
            if (pick != null) { _selected = pick; _follow = true; }
        }
        int channel = ScentChannel();
        _scentView.Visible = _showScent && channel >= 0;
        if (!_scentView.Visible) return;
        var w = _host.Sim.World;
        // höchstens viermal je Sekunde neu und nur, wenn das Geruchsfeld weitergerechnet wurde
        _scentWait -= delta;
        if (_scentWait > 0 && channel == _scentShown) return;
        _scentWait = 0.25;
        _scentTick = w.Tick;
        _scentShown = channel;

        var t = w.Terrain;
        var scent = w.Scent;
        var cs = _host.Sim.Creatures!;
        float threshold = _selected is { Alive: true } s && s is not Sim.Dorf.Foermling ? cs.SmellThreshold(s) : float.MaxValue;
        int center = HexMetrics.FieldAt(t, _rig.Position - _terrain.Position);
        if (center < 0) return;
        var at = t.CoordOf(center);
        var lift = _terrain.Position + new Vector3(0, 0.04f, 0);

        _scentMesh.ClearSurfaces();
        _scentMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        int drawn = 0;
        foreach (var (o, _) in Sim.Welt.HexCoord.SpiralOffsets(ScentRadius))
        {
            var (col, row) = (at + o).ToOffset();
            if (!t.InBounds(col, row)) continue;
            int i = row * t.Width + col;
            bool mark = channel >= scent.Channels;
            float v = mark ? scent.MarkAt(i, channel - scent.Channels) : scent.At(i, channel);
            if (v < (mark ? 0.05f : 0.002f)) continue;
            // logarithmisch: 0,002 kaum sichtbar, ab 1 voll (Marken: 0,05 bis 4)
            float k = mark ? Math.Clamp((MathF.Log10(v) + 1.3f) / 1.9f, 0f, 1f) : Math.Clamp((MathF.Log10(v) + 2.7f) / 2.7f, 0f, 1f);
            bool smelled = mark ? v >= _host.Sim.Creatures!.MarkNotice : v >= threshold;
            var color = mark
                ? new Color(0.65f + 0.3f * k, 0.25f, 0.95f, (smelled ? 0.3f : 0.12f) + 0.5f * k)
                : smelled ? new Color(1f, 0.9f, 0.35f, 0.25f + 0.5f * k) : new Color(1f, 0.45f + 0.25f * k, 0.1f, 0.12f + 0.5f * k);
            var p = HexMetrics.Center(t, i, t.Layers[i]) + lift;
            float size = smelled ? 0.95f : 0.8f;
            for (int e = 0; e < 6; e++)
            {
                _scentMesh.SurfaceSetColor(color); _scentMesh.SurfaceAddVertex(p);
                _scentMesh.SurfaceSetColor(color); _scentMesh.SurfaceAddVertex(p + HexMetrics.Corners[e] * size);
                _scentMesh.SurfaceSetColor(color); _scentMesh.SurfaceAddVertex(p + HexMetrics.Corners[(e + 1) % 6] * size);
            }
            drawn++;
        }
        if (drawn == 0)
        {
            // ImmediateMesh braucht mindestens ein Dreieck
            var p = HexMetrics.Center(t, center, t.Layers[center]) + lift;
            var none = new Color(0, 0, 0, 0);
            for (int e = 0; e < 3; e++) { _scentMesh.SurfaceSetColor(none); _scentMesh.SurfaceAddVertex(p); }
        }
        _scentMesh.SurfaceEnd();
    }

    /// <summary>Zeile fürs Infofenster: gezeigter Geruch und Wind.</summary>
    private string ScentInfo()
    {
        var w = _host.Sim.World;
        int channel = ScentChannel();
        float dir = w.Ecology.Weather.WindDirection;
        string[] names = { "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten", "Norden", "Nordosten" };
        string to = names[((int)MathF.Round(dir / (MathF.PI / 4f)) % 8 + 8) % 8];
        string shown = _showScent && channel >= 0 ? $"Geruch: {ScentName(channel)} (R aus, Umschalt+R weiter)" : "R: Geruch zeigen";
        return $"{shown}; Wind {w.Ecology.Wind[_selected?.Field ?? 0]:0.0} m/s nach {to}";
    }
}
