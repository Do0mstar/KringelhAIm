using System;
using System.Linq;
using Godot;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Sichtkegel des gewählten Tiers (Phase 2, ADR 0018), Taste V: so weit, wie es gerade sieht (Licht, Deckung entlang jedes
/// Strahls), dazu ein Ring für die Hörweite (rennende Tiere). Für Bildprüfungen wählt "-- --sichtkegel=fuchs" das nächste
/// Tier der Art aus, folgt ihm und zeigt den Kegel.
/// </summary>
public partial class Observer
{
    private MeshInstance3D _cone = null!;
    private ImmediateMesh _coneMesh = null!;
    private bool _showCone;
    private string? _autoCone = Switches.Text("--sichtkegel");

    private void CreateCone()
    {
        _coneMesh = new ImmediateMesh();
        _cone = new MeshInstance3D
        {
            Mesh = _coneMesh,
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
        GetNode<Node3D>("../Presentation").AddChild(_cone);
        _showCone = _autoCone != null;
    }

    /// <summary>Für "--sichtkegel=art": das Tier dieser Art nächst der Kamera auswählen und ihm folgen.</summary>
    private void PickConeAnimal()
    {
        if (_autoCone == null || _selected != null) return;
        var w = _host.Sim.World;
        var target = _rig.Position - _creatures.Position;
        var c = w.Creatures.All.Where(x => x.Alive && x.Species.Id == _autoCone)
            .OrderBy(x => _creatures.LocalPositionOf(x).DistanceSquaredTo(target)).FirstOrDefault();
        if (c == null) return;
        _selected = c;
        _follow = true;
        _autoCone = null;
    }

    private void UpdateCone()
    {
        PickConeAnimal();
        var c = _selected;
        _cone.Visible = _showCone && c is { Alive: true } && c is not Sim.Dorf.Foermling;
        if (!_cone.Visible) return;
        var w = _host.Sim.World;
        var cs = _host.Sim.Creatures!;
        var t = w.Terrain;
        var sn = c!.Senses;
        float reach = sn.SightRange(c.Species) * cs.LightFactor(c.Species.Activity, CreatureSystem.Daylight(w.TimeOfDay));
        float half = Math.Min(sn.HalfAngle, MathF.PI);
        var cover = cs.CoverMap(w);
        var origin = _creatures.LocalPositionOf(c) + _creatures.Position + new Vector3(0, 0.05f, 0);
        var (cx, cy) = t.CoordOf(c.Field).Center();
        var fill = new Color(1f, 0.85f, 0.3f, 0.28f);
        var ring = new Color(0.55f, 0.8f, 1f, 0.7f);

        _coneMesh.ClearSurfaces();
        _coneMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        const int rays = 48;
        Vector3? last = null;
        for (int i = 0; i <= rays; i++)
        {
            float a = c.Facing - half + 2f * half * i / rays;
            var p = origin + Ray(t, cover, cx, cy, a, reach, cs.CoverCost);
            if (last is { } q)
            {
                _coneMesh.SurfaceSetColor(fill); _coneMesh.SurfaceAddVertex(origin);
                _coneMesh.SurfaceSetColor(fill); _coneMesh.SurfaceAddVertex(q);
                _coneMesh.SurfaceSetColor(fill); _coneMesh.SurfaceAddVertex(p);
            }
            last = p;
        }
        _coneMesh.SurfaceEnd();
        float hear = sn.HearingRange;
        if (hear > 0f)
        {
            _coneMesh.SurfaceBegin(Mesh.PrimitiveType.LineStrip);
            for (int i = 0; i <= 64; i++)
            {
                float a = MathF.Tau * i / 64;
                _coneMesh.SurfaceSetColor(ring);
                _coneMesh.SurfaceAddVertex(origin + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * hear);
            }
            _coneMesh.SurfaceEnd();
        }
    }

    /// <summary>Wie weit der Blick in Richtung <paramref name="a"/> reicht: jedes Feld Gehölz auf dem Weg kostet Sichtweite.</summary>
    private static Vector3 Ray(TerrainGrid t, float[] cover, float cx, float cy, float a, float reach, float cost)
    {
        float dx = MathF.Cos(a), dy = MathF.Sin(a), d = 0f, hidden = 0f;
        int lastField = -1;
        const float step = 0.25f;
        while (d + step + hidden <= reach)
        {
            d += step;
            var h = HexCoord.FromPoint(cx + dx * d, cy + dy * d);
            if (h.R < 0 || h.R >= t.Height) break;
            var (col, row) = h.ToOffset();
            if (col < 0 || col >= t.Width) break;
            int f = row * t.Width + col;
            // Deckung zählt für Felder zwischen Tier und Ziel: beim Verlassen eines Feldes
            if (f != lastField) { if (lastField >= 0 && d > 1f) hidden += cover[lastField] * cost; lastField = f; }
        }
        return new Vector3(dx * d, 0, dy * d);
    }
}
