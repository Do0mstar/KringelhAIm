using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Bauen im flachen Wasser (Adrian, 23.12.2026: „zum Fischefangen sollte man am besten so eine Art Steg- oder
/// Anglerplattform ins Wasser bauen können“): Wasserfelder bis <see cref="Wasser.MaxDepth"/> gehören zur Baufläche, ihr
/// Grund liegt auf seiner echten Höhe. Die Oberfläche ist die der Welt (Meer auf <see cref="EcologyState.SeaLevel"/>,
/// Teiche und Bäche auf Grund + Wassertiefe), beim Bauen durchscheinender. Teile im Wasser bekommen Auftrieb und
/// Widerstand: Äste, Stöcke und Blätter schwimmen, Steine gehen unter. Eingegrabene halten im Grund wie an Land und werden
/// nur gebremst. Keine Strömung. Nur Darstellung und Spielgefühl: In der Simulation ändert sich nichts.
/// </summary>
public partial class Observer
{
    /// <summary>Alle Stellgrößen des Wassers an einer Stelle.</summary>
    private static class Wasser
    {
        /// <summary>Tiefer (m) ist zum Bauen zu tief (Äste sind 2–2,6 m lang und stecken 20–40 cm).</summary>
        public static float MaxDepth = 1.2f;
        /// <summary>Ab dieser Tiefe (m) zählt ein Landfeld als Wasser.</summary>
        public static float MinDepth = 0.05f;
        /// <summary>Dichte des Wassers (kg/m³).</summary>
        public static float Density = 1000f;
        /// <summary>Wirksame Dichte (kg/m³) für Teile ohne eigene Stücke: Steine gehen unter, Laub schwimmt.</summary>
        public static float StoneDensity = 2600f, LeavesDensity = 300f;
        /// <summary>Bremsen im Wasser (1/s), voll eingetaucht: geradeaus und beim Drehen.</summary>
        public static float LinDrag = 2.5f, AngDrag = 3f;
        /// <summary>Zusätzliches Bremsen auf und ab (1/s): Schwimmendes wippt kurz und kommt zur Ruhe.</summary>
        public static float BobDrag = 6f;
        /// <summary>Übergangsband (Anteil des Halbmessers) an der Oberfläche: Auftrieb steigt weich, statt zu springen.</summary>
        public static float Band = 2f;
        /// <summary>Deckkraft der Wasseroberfläche, solange gebaut wird (sonst die der Welt).</summary>
        public static float BuildAlpha = 0.38f;
    }

    private readonly Dictionary<int, float> _surfaceAt = new();   // Feld der Fläche → Wasseroberfläche (Physikraum relativ, m)
    private readonly Dictionary<RigidBody3D, (Vector3 At, float Vol, float R)[]> _floatSamples = new();
    private MeshInstance3D? _waterMark;
    private bool _waterAlphaSet;

    private float StartLayer => _host.Sim.World.Terrain.Layers[_bpField];

    /// <summary>Wassertiefe (m) eines Felds, oder null, wenn es trocken ist.</summary>
    private float? WaterDepthOf(int f)
    {
        var w = _host.Sim.World;
        int layer = w.Terrain.Layers[f];
        if (layer <= TerrainGrid.WaterLayer) return EcologyState.SeaLevel - layer;
        float d = w.Ecology.WaterDepth[f];
        return d > Wasser.MinDepth ? d : null;
    }

    /// <summary>Darf man auf diesem Feld bauen? Land wie bisher, dazu flaches Wasser (nur im Spiel, die Simulation weiß davon nichts).</summary>
    private bool CanBuildOn(int f)
    {
        var w = _host.Sim.World;
        if (f < 0 || f >= w.Terrain.FieldCount) return false;
        if (w.Building.CanPlanForms(w, f)) return true;
        return BuildWaterProblem(f) == null;
    }

    /// <summary>Warum auf diesem Wasserfeld nicht gebaut werden kann, oder null (auch für Land: „kein Wasser“).</summary>
    private string? BuildWaterProblem(int f)
    {
        var w = _host.Sim.World;
        if (WaterDepthOf(f) is not { } d) return "Hier kann man nicht bauen";
        if (d > Wasser.MaxDepth) return "Zu tief zum Bauen";
        if (!w.Village.IsKnown(f) || w.Village.BoatAt(f) != null || w.Building.IsBlocked(w.Terrain, f)) return "Hier kann man nicht bauen";
        return null;
    }

    /// <summary>Tiefster Grund der Fläche (m, relativ zum Startfeld).</summary>
    private float MinFieldY => _fieldAt.Count == 0 ? 0f : _fieldAt.Values.Min(c => c.Y);

    /// <summary>Tiefste Handhöhe: knapp über dem tiefsten Grund der Fläche.</summary>
    private float HandMin => Griff.MinHand + MinFieldY;

    /// <summary>Wasseroberflächen der Felder neu bestimmen (nach Feld dazu/weg).</summary>
    private void RefreshWater()
    {
        _surfaceAt.Clear();
        foreach (var (f, c) in _fieldAt)
            if (WaterDepthOf(f) is { } d) _surfaceAt[f] = c.Y + d;
        // durchscheinend, solange Wasser zur Fläche gehört: Grund und Pfähle darunter sichtbar
        bool any = _surfaceAt.Count > 0;
        if (any != _waterAlphaSet && _terrain is TerrainView tv)
        {
            tv.SetWaterAlpha(any ? Wasser.BuildAlpha : null);
            _waterAlphaSet = any;
        }
    }

    private void StopWater()
    {
        if (_waterAlphaSet && _terrain is TerrainView tv) tv.SetWaterAlpha(null);
        _waterAlphaSet = false;
        _surfaceAt.Clear();
        _floatSamples.Clear();
        _waterMark = null;
    }

    /// <summary>Wasseroberfläche über einem Punkt (Physikraum relativ zu PhysOrigin), oder null.</summary>
    private float? SurfaceAt(Vector3 local)
    {
        if (_surfaceAt.Count == 0) return null;
        foreach (var (f, s) in _surfaceAt)
            if (InHex(local - _fieldAt[f], 0.02f)) return s;
        return null;
    }

    /// <summary>Stichproben eines Körpers fürs Eintauchen: Punkt (lokal im Körper), Rauminhalt, Halbmesser fürs Übergangsband.</summary>
    private (Vector3 At, float Vol, float R)[] SamplesOf(Piece p, RigidBody3D b)
    {
        if (_floatSamples.TryGetValue(b, out var s)) return s;
        var list = new List<(Vector3, float, float)>();
        if (p.Segs.Count > 0)
        {
            int part = p.Chain is { } ch ? System.Array.IndexOf(ch.Bodies, b) : -1;
            for (int i = 0; i < p.Segs.Count; i++)
            {
                if (p.Chain is { } c && c.SegPart[i] != part) continue;
                var (a, e, r) = p.Segs[i];
                float vol = Mathf.Pi * r * r * (e - a).Length() / 3f;
                foreach (float t in new[] { 1f / 6f, 0.5f, 5f / 6f }) list.Add((a.Lerp(e, t), vol, r));
            }
        }
        else
        {
            // Steine und Laub: Rauminhalt aus Masse und wirksamer Dichte, verteilt auf die Hüllpunkte und die Mitte
            float vol = b.Mass / (p.IsLeaves ? Wasser.LeavesDensity : Wasser.StoneDensity);
            var mid = p.Points.Aggregate(Vector3.Zero, (x, y) => x + y) / Mathf.Max(1, p.Points.Length);
            float r = p.Points.Max(pt => pt.Y) - p.Points.Min(pt => pt.Y);
            var pts = p.Points.Append(mid).ToArray();
            foreach (var pt in pts) list.Add((pt, vol / pts.Length, r * 0.5f));
        }
        s = list.ToArray();
        _floatSamples[b] = s;
        return s;
    }

    /// <summary>Eingetauchter Anteil (0–1) eines Körpers, weich an der Oberfläche.</summary>
    private float SubmergedShare(Piece p, RigidBody3D b)
    {
        if (_surfaceAt.Count == 0) return 0f;
        var t = b.GlobalTransform;
        float sub = 0f, all = 0f;
        foreach (var (at, vol, r) in SamplesOf(p, b))
        {
            var w = t * at - PhysOrigin;
            all += vol;
            if (SurfaceAt(w) is { } s) sub += vol * Immersion(s - w.Y, r);
        }
        return all > 0 ? sub / all : 0f;
    }

    /// <summary>Eintauchen einer Stichprobe: 0 darüber, 1 darunter, dazwischen weich (Band um die Oberfläche).</summary>
    private static float Immersion(float depth, float r) => Mathf.Clamp(depth / Mathf.Max(0.01f, Wasser.Band * r) + 0.5f, 0f, 1f);

    /// <summary>Je Physikschritt: Auftrieb an den eingetauchten Stichproben, Widerstand als Abklingen des Tempos (stabil).</summary>
    private void ProcessWater(float dt)
    {
        if (_surfaceAt.Count == 0) return;
        foreach (var p in _pieces)
        {
            if (p == _held) continue;
            foreach (var b in BodiesOf(p))
            {
                if (b.Sleeping || b.Freeze) continue;
                var t = b.GlobalTransform;
                float sub = 0f, all = 0f;
                foreach (var (at, vol, r) in SamplesOf(p, b))
                {
                    var w = t * at;
                    all += vol;
                    if (SurfaceAt(w - PhysOrigin) is not { } s) continue;
                    float k = Immersion(s - (w.Y - PhysOrigin.Y), r);
                    if (k <= 0f) continue;
                    sub += vol * k;
                    // eingegraben hält der Grund: kein Auftrieb, nur Widerstand
                    if (!p.Stuck) b.ApplyForce(Vector3.Up * (Wasser.Density * 9.8f * vol * k), w - b.GlobalPosition);
                }
                if (sub <= 0f || all <= 0f) continue;
                float share = sub / all;
                b.LinearVelocity *= Mathf.Exp(-Wasser.LinDrag * share * dt);
                b.LinearVelocity = b.LinearVelocity with { Y = b.LinearVelocity.Y * Mathf.Exp(-Wasser.BobDrag * share * dt) };
                b.AngularVelocity *= Mathf.Exp(-Wasser.AngDrag * share * dt);
            }
        }
    }

    /// <summary>Lot im Wasser: kleine Marke, wo es die Oberfläche kreuzt.</summary>
    private void UpdateWaterMark(Vector3 top, Vector3 ground, bool show)
    {
        float? s = show ? SurfaceAt(top) : null;
        bool on = s is { } y && y < top.Y && y > ground.Y;
        if (on && _waterMark == null && _bpView != null)
        {
            _waterMark = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.05f, OuterRadius = 0.075f, Rings = 16, RingSegments = 4 },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.85f, 0.95f, 1f, 0.85f),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha, NoDepthTest = true,
                },
                Scale = new Vector3(1f, 0.15f, 1f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _bpView.AddChild(_waterMark);
        }
        if (_waterMark == null) return;
        _waterMark.Visible = on;
        if (on) _waterMark.Position = top with { Y = s!.Value };
    }
}
