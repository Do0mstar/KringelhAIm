using System;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game;

/// <summary>
/// Gemerkte Orte des gewählten Lebewesens (Phase 3, ADR 0019), Taste O: je Ort ein Ring auf dem Feld und eine Linie vom
/// Tier dorthin, Farbe nach Art des Ortes (Wasser blau, Futter grün, Jagd rot, Gefahr violett), Deckkraft nach Wert (alt
/// oder leer vorgefunden: blasser). M gehört im Bau-Modus schon dem Material. Für Bildprüfungen wählt
/// "-- --orte=reh" das nächste Tier der Art aus, folgt ihm und zeigt die Orte.
/// </summary>
public partial class Observer
{
    private MeshInstance3D _places = null!;
    private ImmediateMesh _placesMesh = null!;
    private bool _showPlaces;
    private string? _autoPlaces = Switches.Text("--orte");

    private static readonly Color[] PlaceColors =
    {
        new(0.35f, 0.65f, 1f), new(0.45f, 0.95f, 0.35f), new(1f, 0.35f, 0.3f), new(0.8f, 0.4f, 1f),
    };

    private void CreatePlaces()
    {
        _placesMesh = new ImmediateMesh();
        _places = new MeshInstance3D
        {
            Mesh = _placesMesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                VertexColorUseAsAlbedo = true,
                NoDepthTest = true,
            },
            Visible = false,
        };
        GetNode<Node3D>("../Presentation").AddChild(_places);
        _showPlaces = _autoPlaces != null;
    }

    private void UpdatePlaces()
    {
        if (_autoPlaces != null && _selected == null)
        {
            var target = _rig.Position - _creatures.Position;
            // ein Tier der Art mit möglichst vielen gemerkten Orten in der Nähe der Kamera
            var pick = _host.Sim.World.Creatures.All.Where(x => x.Alive && x.Species.Id == _autoPlaces)
                .OrderBy(x => _creatures.LocalPositionOf(x).DistanceTo(target) - 3f * x.Memory.Count).FirstOrDefault();
            if (pick != null) { _selected = pick; _follow = true; _autoPlaces = null; }
        }
        var c = _selected;
        _places.Visible = _showPlaces && c is { Alive: true } && c.Memory.Count > 0;
        if (!_places.Visible) return;
        var w = _host.Sim.World;
        var cs = _host.Sim.Creatures!;
        var t = w.Terrain;
        var from = _creatures.LocalPositionOf(c!) + _creatures.Position + new Vector3(0, 0.06f, 0);
        _placesMesh.ClearSurfaces();
        _placesMesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        foreach (var p in c!.Memory)
        {
            float peak = Math.Max(p.Peak, 0.01f);
            float strength = Math.Clamp(cs.PlaceValue(w, p) / peak, 0.15f, 1f);
            var color = PlaceColors[(int)p.Kind] with { A = 0.25f + 0.75f * strength };
            var at = HexMetrics.Center(t, p.Field, t.Layers[p.Field]) + _terrain.Position + new Vector3(0, 0.06f, 0);
            Line(from, at, color with { A = color.A * 0.5f });
            float r = 0.28f + 0.08f * (int)p.Kind; // Ringe verschiedener Arten auf demselben Feld nebeneinander
            for (int i = 0; i < 24; i++)
            {
                float a0 = MathF.Tau * i / 24, a1 = MathF.Tau * (i + 1) / 24;
                Line(at + new Vector3(MathF.Cos(a0), 0, MathF.Sin(a0)) * r, at + new Vector3(MathF.Cos(a1), 0, MathF.Sin(a1)) * r, color);
            }
        }
        _placesMesh.SurfaceEnd();
    }

    private void Line(Vector3 a, Vector3 b, Color color)
    {
        _placesMesh.SurfaceSetColor(color); _placesMesh.SurfaceAddVertex(a);
        _placesMesh.SurfaceSetColor(color); _placesMesh.SurfaceAddVertex(b);
    }
}
