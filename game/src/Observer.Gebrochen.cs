using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Bricht in der Welt etwas unter einem Förmling (<see cref="CraftSite.LastBreak"/>), fallen genau diese Teile herunter, und
/// der Grund steht einige Sekunden an der Stelle. Die Teile verlassen auch den Bau selbst: Beim Weiterbauen und im
/// Spielstand sind sie weg. Eine Dachfläche besteht in der Simulation aus vielen Teilen und kann auch nur zum Teil fallen.
/// </summary>
public partial class Observer
{
    private static class Bruch
    {
        /// <summary>So lange (s) steht der Grund da.</summary>
        public static float WhyFor = 6f;
        /// <summary>So lange (s) liegt Gefallenes noch herum, dann verschwindet es.</summary>
        public static float LieFor = 4f;
        public static float Gravity = 9.8f;
        /// <summary>Laub im Sturm: Es sinkt höchstens so schnell (m/s) und treibt mit diesem Anteil des Winds davon.</summary>
        public static float LeafSink = 1f, LeafDrift = 0.25f;
        public static readonly StringName Leaf = "laub";
    }

    private sealed class Falling
    {
        public Node3D Root = null!;
        public Label3D Why = null!;
        public float Age;
        public readonly List<(Node3D View, float Floor, Vector3 Spin)> Parts = new();
        public float Speed;
        public Vector3 Drift;
    }

    private readonly List<Falling> _falling = new();
    private sealed class Seen { public FrameBreak? Break; public HashSet<int> Parts = new(); }

    /// <summary>Je Bau der letzte Bruch, der schon zu sehen war, und die Teile, die es danach noch gab.</summary>
    private readonly ConditionalWeakTable<CraftSite, Seen> _seenBreaks = new();

    /// <summary>Was bis jetzt gebrochen ist, fehlt schon: beim Laden, beim Hinstellen und nach „Fertig“.</summary>
    private void SawBreak(CraftSite site) => _seenBreaks.AddOrUpdate(site, new Seen { Break = site.LastBreak, Parts = site.Parts.Select(p => p.Id).ToHashSet() });

    /// <summary>Jedes Bild, vor dem Öffnen des Baumodus und vor dem Speichern: neue Brüche übernehmen.</summary>
    private void ApplyBreaks()
    {
        foreach (var s in _stands.ToList())
        {
            if (NewBreak(s.Site) is not { } br) continue;
            Drop(br, s.Site, LoseParts(s, br.Parts.ToHashSet()));
            if (s.Pieces.Count > 0) continue;
            _stands.Remove(s);
            s.View.QueueFree();
            s.Bodies.QueueFree();
        }
        foreach (var (site, view) in _plain)
            if (NewBreak(site) is { } br) Drop(br, site, view.Take(br.Parts));
        // Im offenen Baumodus löst sich dasselbe Holz; fallen lässt es dort die Physik
        if (_bp != null && _host.Sim.World.Building.CraftAt(_bpField) is { } open && NewBreak(open) is { } here)
        {
            foreach (var p in _pieces.Where(p => here.Parts.Contains(p.Id)).ToList())
            {
                UnbindPiece(p);
                Unstick(p, true);
                Note(p, "Gebrochen: " + here.Why);
                _noteUntil = Now + Tragwerk.WhyFor;
            }
        }
    }

    private FrameBreak? NewBreak(CraftSite site)
    {
        if (!_seenBreaks.TryGetValue(site, out var seen)) { SawBreak(site); return null; }
        if (site.LastBreak is not { } br || ReferenceEquals(seen.Break, br)) return null;
        // bei schnellem Zeitlauf bricht zwischen zwei Bildern mehrmals etwas: Weg ist alles, was seit dem letzten Mal fehlt
        // (ist nichts mehr übrig, gibt es den Bau nicht mehr, und er behält seine letzte Teileliste)
        var gone = (_host.Sim.World.Building.Crafts.Contains(site) ? seen.Parts.Except(site.Parts.Select(p => p.Id)) : seen.Parts).ToList();
        SawBreak(site);
        return br with { Parts = gone };
    }

    /// <summary>Nimmt Teile (Nummern der Simulation) aus einem stehenden Bau.</summary>
    /// <returns>Ihre Bilder, noch an ihrem Ort im Bau.</returns>
    private List<Node3D> LoseParts(Stand s, HashSet<int> gone)
    {
        var views = new List<Node3D>();
        foreach (var p in s.Pieces.ToList())
        {
            if (p.Thatch is { } t)
            {
                int IdOf(Shingle x) => t.Strewn ? x.Id : x.P.Id;
                var lost = t.Shingles.Where(x => gone.Contains(IdOf(x))).ToList();
                if (lost.Count == 0) continue;
                if (lost.Count < t.Shingles.Count)
                {
                    foreach (var x in lost)
                    {
                        t.Shingles.Remove(x);
                        if (t.Strewn) continue; // gestreutes Laub fällt zusammen
                        x.P.View.Transform = new Transform3D(p.Curr.Basis, p.Curr.Origin - s.Phys) * x.Local;
                        x.P.View.Visible = true;
                        x.P.View.SetMeta(Bruch.Leaf, true);
                        views.Add(x.P.View);
                        x.P.Body.QueueFree();
                    }
                    if (t.Strewn)
                    {
                        var heaps = LooseHeaps(p, lost);
                        heaps.SetMeta(Bruch.Leaf, true);
                        heaps.Transform = new Transform3D(p.Curr.Basis, p.Curr.Origin - s.Phys) * heaps.Transform;
                        s.View.AddChild(heaps); // Drop hängt es um
                        views.Add(heaps);
                    }
                    RebuildThatchShapes(p);
                    if (t.Strewn) { t.MeshDirty = true; FinishLeaves(p); }
                    else RebuildThatch(p);
                    continue;
                }
                foreach (var x in lost.Where(x => x.P != null)) { x.P.Body.QueueFree(); x.P.View.QueueFree(); }
            }
            else if (!gone.Contains(p.Id)) continue;

            s.Pieces.Remove(p);
            foreach (var l in s.Lashings.Where(l => l.A == p || l.B == p).ToList()) { s.Lashings.Remove(l); l.View.QueueFree(); }
            s.Passing.RemoveAll(x => x.A == p || x.B == p);
            foreach (var o in s.Pieces) o.Clay?.Anchors.RemoveAll(a => a.P == p);
            p.HoleMark?.QueueFree();
            if (p.Chain != null) foreach (var j in p.Chain.Pins) j.QueueFree();
            foreach (var b in BodiesOf(p)) b.QueueFree();
            p.View.Visible = true;
            if (p.IsLeaves) p.View.SetMeta(Bruch.Leaf, true);
            views.Add(p.View);
        }
        return views;
    }

    /// <summary>Lässt die Bilder fallen und schreibt den Grund an die Stelle.</summary>
    private void Drop(FrameBreak br, CraftSite site, List<Node3D> views)
    {
        var w = _host.Sim.World;
        var root = new Node3D { Name = "Gebrochen", Position = InWorld(w, site, default) + _terrain.Position, Scale = Vector3.One / Meters };
        GetNode<Node3D>("../Presentation").AddChild(root);
        var at = new Vector3(br.At.X, br.At.Y, br.At.Z);
        float wind = site.Fields.Max(i => w.Ecology.Wind[i]) * BuildingState.GustFactor, angle = w.Ecology.Weather.WindDirection;
        var f = new Falling { Root = root };
        if (wind >= BuildingState.LeafWind) f.Drift = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (wind * Bruch.LeafDrift);
        f.Why = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FontSize = 64, OutlineSize = 22, PixelSize = 0.0045f, RenderPriority = 5, OutlineRenderPriority = 4,
            Modulate = new Color(1f, 0.82f, 0.6f), OutlineModulate = new Color(0.12f, 0.08f, 0.04f), Position = at + Vector3.Up * 1.1f, Text = br.Why.StartsWith("Laub") ? br.Why : "Gebrochen: " + br.Why,
        };
        root.AddChild(f.Why);
        // Holz bleibt auf dem Wasser oder am Boden liegen, so hoch, wie es unter der Bruchstelle ist
        float floor = SurfaceBelow(site, at);
        foreach (var v in views)
        {
            v.Reparent(root, false);
            f.Parts.Add((v, floor + 0.05f * (float)GD.Randf(), new Vector3((float)GD.RandRange(-0.6, 0.6), (float)GD.RandRange(-0.4, 0.4), (float)GD.RandRange(-0.6, 0.6))));
        }
        _falling.Add(f);
    }

    /// <summary>Wasseroberfläche oder Boden unter einer Stelle des Baus (m ab der Mitte des Startfelds).</summary>
    private float SurfaceBelow(CraftSite site, Vector3 at)
    {
        var w = _host.Sim.World;
        var t = w.Terrain;
        int field = site.Fields.MinBy(f => { var c = HexMetrics.Center(t, f, 0) - HexMetrics.Center(t, site.Origin, 0); return new Vector2(c.X * Meters - at.X, c.Z * Meters - at.Z).LengthSquared(); });
        return (HexMetrics.Center(t, field, _creatures.StandHeight(field, true)).Y - HexMetrics.Center(t, site.Origin, t.Layers[site.Origin]).Y) * Meters;
    }

    private void ProcessFalling(float dt)
    {
        if (_host.Sim.Paused) return; // in der Pause hält auch das Fallende an
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var f = _falling[i];
            float age = f.Age += dt;
            f.Speed += Bruch.Gravity * dt;
            foreach (var (view, floor, spin) in f.Parts)
            {
                var c = Middle(view);
                bool leaf = f.Drift != Vector3.Zero && view.HasMeta(Bruch.Leaf);
                if (c.Y > floor)
                {
                    // um die eigene Mitte gedreht: Ein Netz kann seinen Nullpunkt anderswo haben
                    var turn = new Basis(Quaternion.FromEuler(spin * dt));
                    var to = c with { Y = Mathf.Max(floor, c.Y - (leaf ? Mathf.Min(f.Speed, Bruch.LeafSink) : f.Speed) * dt) };
                    if (leaf) to += f.Drift * dt;
                    view.Transform = new Transform3D(turn * view.Basis, turn * (view.Position - c) + to);
                }
                if (age > Bruch.LieFor) view.Visible = false;
            }
            f.Why.Visible = age < Bruch.WhyFor;
            if (age < Bruch.WhyFor) continue;
            f.Root.QueueFree();
            _falling.RemoveAt(i);
        }
    }

    private static Vector3 Middle(Node3D view)
    {
        foreach (var m in view.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            if (m.Mesh is { } mesh && mesh.GetSurfaceCount() > 0)
            {
                var tf = m.Transform;
                for (var up = m.GetParent(); up != view && up is Node3D n; up = n.GetParent()) tf = n.Transform * tf;
                return view.Transform * (tf * mesh.GetAabb().GetCenter());
            }
        return view.Position;
    }
}
