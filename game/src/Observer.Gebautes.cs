using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game;

/// <summary>
/// Frei Gebautes in der Welt (ADR 0026): Nach dem Baumodus bleiben die Teile genau so stehen, wie die Physik sie abgelegt
/// hat. Ihre Körper ruhen fest im Physikraum weiter, damit man später an derselben Stelle weiterbauen kann, ohne dass etwas
/// verrutscht. Dazu zeigt die Welt, was die Förmlinge damit tun: verkohltes Holz im Feuer, Fisch am Trockengestell.
/// </summary>
public partial class Observer
{
    private sealed class Stand
    {
        public int Field;
        public Vector3 Phys;
        public Node3D Bodies = null!;
        public Node3D View = null!;
        public List<Piece> Pieces = new();
        public List<Lashing> Lashings = new();
        /// <summary>Hölzer, die noch ineinander stecken und deshalb nicht aneinander stoßen.</summary>
        public List<(Piece A, Piece B)> Passing = new();
        public List<int> Fields = new();
        public CraftSite Site = null!;
        /// <summary>Was die Simulation dazustellt: hängender Fisch, Tröge.</summary>
        public readonly List<Node3D> Fish = new();
        public string Shown = "";
    }

    private readonly List<Stand> _stands = new();
    private int _physSlot;

    /// <summary>Was der Teststand gebaut hat, je Bau eine schlichte Darstellung.</summary>
    private readonly List<(CraftSite Site, PlainCraftView View)> _plain = new();

    /// <summary>Beim Start steht, was der Teststand gebaut hat; Bauten aus dem Spielstand haben schon ihre Körper (Observer.Spielstand.cs).</summary>
    private void CreatePlainCrafts()
    {
        var w = _host.Sim.World;
        foreach (var site in w.Building.Crafts.Where(c => StandAt(c.Origin) == null))
        {
            var view = new PlainCraftView(site, HexMetrics.Center(w.Terrain, site.Origin, w.Terrain.Layers[site.Origin]) + _terrain.Position);
            GetNode<Node3D>("../Presentation").AddChild(view);
            _plain.Add((site, view));
            SawBreak(site);
        }
    }

    /// <summary>Plätze im Physikraum, weit genug auseinander, dass sich zwei Bauten nie berühren.</summary>
    private static Vector3 PhysRaum(int slot) => new(slot % 10 * 100f, -600f, slot / 10 * 100f);

    private Stand? StandAt(int field) => _stands.Find(s => s.Fields.Contains(field));

    /// <summary>Endlage an die Simulation geben und in der Welt stehen lassen; ohne Teile verschwindet der Bau.</summary>
    private void Keep()
    {
        var w = _host.Sim.World;
        foreach (var p in _pieces) { p.Curr = p.Body.GlobalTransform; CaptureChain(p); }
        var site = w.Building.CommitCraft(w, _bpField, _bpFields.ToList(), CraftParts(), CraftTies());
        if (site == null) { _bp!.QueueFree(); return; }
        if (w.Village.Player is { Alive: true } player) CreatureSystem.Remember(w, player, site);

        var stand = new Stand { Field = _bpField, Phys = PhysOrigin, Bodies = _bp!, Site = site };
        stand.View = new Node3D { Name = $"Gebautes{site.Id}", Position = _bpWorld, Scale = Vector3.One / Meters };
        _bpView!.GetParent().AddChild(stand.View);
        stand.Pieces.AddRange(_pieces);
        stand.Lashings.AddRange(_lashings);
        stand.Passing.AddRange(_passing);
        stand.Fields.AddRange(_bpFields);
        _seeThrough.Clear();
        foreach (var p in _pieces)
        {
            foreach (var b in BodiesOf(p)) b.Freeze = true;
            ApplySeeThrough(p);
            FinishLeaves(p);
            p.View.Transform = new Transform3D(p.Curr.Basis, p.Curr.Origin - PhysOrigin);
            p.Line.AlbedoColor = new Color(0.1f, 0.08f, 0.06f);
        }
        foreach (var n in ViewsOf(stand)) n.Reparent(stand.View, false);
        _floor?.QueueFree();
        _stands.Add(stand);
        SawBreak(site);
    }

    /// <summary>Alle Knoten, die mit dem Bau zwischen Baumodus und Welt wandern.</summary>
    private static IEnumerable<Node3D> ViewsOf(Stand s) =>
        s.Pieces.Select(p => p.View).Concat(s.Pieces.SelectMany(p => p.Thatch?.Shingles ?? new()).Where(x => x.P != null).Select(x => x.P.View)).Concat(s.Pieces.Select(p => p.HoleMark).OfType<Node3D>()).Concat(s.Lashings.Select(l => l.View));

    /// <summary>Weiterbauen: alles wieder beweglich, Verbranntes ist weg.</summary>
    private void Resume(Stand stand)
    {
        _stands.Remove(stand);
        _pieces.AddRange(stand.Pieces);
        _lashings.AddRange(stand.Lashings);
        _passing.AddRange(stand.Passing);
        foreach (var n in ViewsOf(stand)) n.Reparent(_bpView!, false);
        stand.View.QueueFree();
        foreach (var p in stand.Pieces)
        {
            p.View.Visible = true;
            p.StillSince = -1;
            foreach (var b in BodiesOf(p)) b.Freeze = false;
            if (stand.Site.Burnt.Contains(p.Id)) RemovePiece(p);
        }
        _allStillSince = 0; // es stand schon: gleich wieder einschlafen, beim Weiterbauen verrutscht nichts
    }

    // ---------------- Was die Förmlinge damit tun ----------------

    private void ProcessStands()
    {
        ApplyBreaks();
        var w = _host.Sim.World;
        foreach (var (site, view) in _plain)
            view.Refresh(w.Building.Crafts.Contains(site) && StandAt(site.Origin) == null && !(BauPhysikAktiv && _bpFields.Contains(site.Origin)));
        foreach (var s in _stands)
        {
            bool warm = s.Site.Spots.Any(x => x.Kind == SpotKind.Fireplace && w.Building.Fires.Any(f => f.SpotId == x.Id && f.Warm));
            var pens = s.Site.Spots.Where(x => x.Kind == SpotKind.Pen).ToList();
            var fish = s.Site.Spots.Where(x => x.Kind == SpotKind.DryingRack).ToList();
            var beds = s.Site.Spots.Where(x => x.Kind == SpotKind.Bed && x.Decor.Count > 0).ToList();
            string now = $"{s.Site.Version} {warm} {string.Join(",", beds.Select(x => $"{x.Id}:{x.Owner}:{x.Decor.Count}"))} {string.Join(",", pens.Select(x => $"{x.Id}:{Mathf.CeilToInt(x.Trough * 2f)}:{x.Herd.Count > 0}"))} {string.Join(" ", fish.Select(x => string.Join(",", x.Hanging.Select(h => $"{h.Amount:0}/{h.Progress * 4:0}"))))}";
            if (now == s.Shown) continue;
            s.Shown = now;
            foreach (var p in s.Pieces.Where(p => s.Site.Burnt.Contains(p.Id)))
            {
                p.View.Visible = warm; // solange es brennt und glüht, liegt verkohltes Holz im Ring
                p.Mat.AlbedoColor = new Color(0.09f, 0.07f, 0.06f);
            }
            foreach (var f in s.Fish) f.QueueFree();
            s.Fish.Clear();
            foreach (var x in fish) HangFish(s, x);
            foreach (var x in beds) if (x.OwnerIn(w) is { } owner) AddDecor(s, x, VillagerView.ColorOf(owner));
            foreach (var x in pens.Where(x => x.Herd.Count > 0)) AddTrough(s, x);
        }
    }

    /// <summary>Trog im Gehege: ausgehöhlter Stamm, darin so viel Grünzeug, wie noch da ist.</summary>
    private static void AddTrough(Stand s, Spot pen)
    {
        // an den Rand, damit die Tiere Platz haben
        var at = pen.Shape.Floor.MaxBy(p => System.Numerics.Vector2.DistanceSquared(p, new System.Numerics.Vector2(pen.Shape.Center.X, pen.Shape.Center.Z)));
        var root = new Node3D { Position = new Vector3(at.X, 0, at.Y), Rotation = new Vector3(0, Mathf.Atan2(pen.Shape.Center.X - at.X, pen.Shape.Center.Z - at.Y), 0) };
        void Box(Vector3 size, Vector3 pos, Color color) => root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = pos, MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.9f } });
        var wood = new Color(0.4f, 0.27f, 0.15f);
        Box(new Vector3(0.6f, 0.05f, 0.26f), new Vector3(0, 0.05f, 0), wood);
        foreach (int k in new[] { -1, 1 })
        {
            Box(new Vector3(0.6f, 0.16f, 0.04f), new Vector3(0, 0.1f, k * 0.12f), wood);
            Box(new Vector3(0.04f, 0.16f, 0.26f), new Vector3(k * 0.3f, 0.1f, 0), wood);
        }
        float full = Mathf.Clamp(pen.Trough / 2f, 0f, 1f);
        if (full > 0f) Box(new Vector3(0.54f, 0.1f * full + 0.02f, 0.2f), new Vector3(0, 0.08f + 0.05f * full, 0), new Color(0.35f, 0.55f, 0.2f));
        s.View.AddChild(root);
        s.Fish.Add(root);
    }

    private static Mesh? _fishMesh;

    /// <summary>Fische unter der Stange, an der sie hängen: frisch silbern, trocken braun.</summary>
    private static void HangFish(Stand s, Spot rack)
    {
        _fishMesh ??= FishBody();
        var dir = new Vector3(Mathf.Cos(rack.Shape.Angle), 0, Mathf.Sin(rack.Shape.Angle));
        var mid = new Vector3(rack.Shape.Center.X, rack.Shape.Center.Y, rack.Shape.Center.Z);
        int places = Mathf.Max(1, Mathf.RoundToInt(rack.Capacity)), n = 0;
        foreach (var batch in rack.Hanging)
        {
            var mat = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.68f, 0.72f).Lerp(new Color(0.55f, 0.36f, 0.2f), batch.Progress), Roughness = 0.6f };
            for (int k = 0; k < Mathf.CeilToInt(batch.Amount - 0.01f) && n < places; k++, n++)
            {
                var at = mid + dir * (((n + 0.5f) / places - 0.5f) * rack.Shape.Size);
                var mi = new MeshInstance3D { Mesh = _fishMesh, MaterialOverride = mat, Position = at + new Vector3(0, -0.19f, 0), Rotation = new Vector3(0, -rack.Shape.Angle + Mathf.Pi / 2f, 0) };
                s.View.AddChild(mi);
                s.Fish.Add(mi);
            }
        }
    }

    /// <summary>Kopfüber hängender Fisch, etwa 28 cm, dazu ein Stück Bast.</summary>
    private static Mesh FishBody()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.AppendFrom(new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 6, Rings = 4 }, 0, new Transform3D(Basis.Identity.Scaled(new Vector3(0.085f, 0.2f, 0.035f)), new Vector3(0, -0.03f, 0)));
        st.AppendFrom(new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.005f, Height = 0.07f, RadialSegments = 4, Rings = 1 }, 0, new Transform3D(Basis.Identity.Scaled(new Vector3(1, 1, 0.25f)), new Vector3(0, 0.08f, 0)));
        st.AppendFrom(new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = 0.1f, RadialSegments = 4, Rings = 1 }, 0, new Transform3D(Basis.Identity, new Vector3(0, 0.14f, 0)));
        return st.Commit();
    }

    /// <summary>Lage eines Punkts im frei Gebauten (Meter ab Startfeld) in der Welt, ohne den Versatz des Geländes.</summary>
    public static Vector3 InWorld(Sim.Core.World w, CraftSite site, System.Numerics.Vector3 at) =>
        HexMetrics.Center(w.Terrain, site.Origin, w.Terrain.Layers[site.Origin]) + new Vector3(at.X, at.Y, at.Z) / BuildingState.FieldMeters;
}
