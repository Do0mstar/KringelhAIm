using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>
/// Was das Spiel zum Spielstand dazulegt (ADR 0031): die Körper des frei Gebauten und die Sicht. Die Simulation kennt von einem
/// Bau nur Teile und Plätze; damit er nach dem Laden genauso aussieht und man weiterbauen kann, steht hier jedes Teil mit seiner
/// eigenen Form (Netz, Kollision, Glieder), dazu Löcher, Bindungen, Lehm und Laub. Abgelegt wird die Form selbst und nicht, wie
/// sie entstand: Wer am Baukasten dreht, verändert keine alten Bauten. Neue Felder von Piece, Clay, Thatch und Lashing, die
/// einen Bau ausmachen, gehören auch hierher; fehlt eines in einem alten Spielstand, gilt sein Anfangswert.
/// </summary>
public partial class Observer
{
    // ---------------- Ablage ----------------

    private sealed class GameSave
    {
        public ViewSave? View;
        public List<BuildSave> Builds = new();
    }

    private sealed class ViewSave { public Vector3 At; public float Size, Yaw, Tilt; }

    /// <summary>Ein Bau; alle Orte in Metern ab der Mitte seines Startfelds.</summary>
    private sealed class BuildSave
    {
        public int Site, Field;
        public List<int> Fields = new();
        public List<PieceSave> Pieces = new();
        public List<LashingSave> Lashings = new();
        public List<int[]> Passing = new();
    }

    private sealed class PieceSave
    {
        public int Id;
        public string Kind = "";
        public bool IsStick, IsLeaves, IsFork, IsLump, Stuck, FloorPending;
        public float Length, Radius, Depth;
        public int BuriedSign;
        public Vector3 Crotch, Com, Hole, Axis0;
        public Vector3[] Points = Array.Empty<Vector3>();
        public List<SegSave> Segs = new();
        public LookSave Look = new();
        /// <summary>Netz und Umriss; fehlen bei Lehm- und Laubflächen, deren Netz aus Zellen und Bündeln entsteht. Ohne Umriss dient das Netz selbst.</summary>
        public byte[][]? Mesh, Outline;
        public List<BodySave> Bodies = new();
        public ChainSave? Chain;
        public ClaySave? Clay;
        public ThatchSave? Thatch;
    }

    private sealed class SegSave { public Vector3 From, To; public float R; }
    private sealed class LookSave { public Color Color; public bool VertexColor, TwoSided; public float Roughness = 1f; }

    private sealed class BodySave
    {
        public Transform3D At;
        public float Mass, LinearDamp, AngularDamp, Friction, Bounce;
        public bool Rough, OnFloor = true;
        public int Contacts;
        public List<ShapeSave> Shapes = new();
    }

    /// <summary>Kollisionsform: Kasten mit Größe oder konvexe Hülle aus Punkten.</summary>
    private sealed class ShapeSave { public Transform3D At; public Vector3? Box; public Vector3[]? Hull; }

    private sealed class ChainSave { public int[] SegPart = null!; public Vector3[] Joint = null!; public float[] JointK = null!; public float Mass; }

    /// <summary>Ein Körper im Bau: Nummer des Teils und Glied.</summary>
    private sealed class BodyRef { public int Piece, Link; }

    private sealed class ClaySave
    {
        public List<CellSave> Cells = new();
        public List<AnchorSave> Anchors = new();
        public List<BodyRef> Excepted = new();
        public int AnchorsAtStart, Seed;
        public bool Floor;
    }

    private sealed class CellSave { public Vector2I At; public BodyRef? On; public bool Ground; }
    private sealed class AnchorSave { public BodyRef On = null!; public Vector3 OnClay, OnCarrier; }

    private sealed class ThatchSave
    {
        public bool Strewn;
        public List<ShingleSave> Shingles = new();
        public List<BodyRef> Pierced = new();
    }

    /// <summary>Ein gelegtes Bündel mit seinem Teil und seiner Lage, oder ein gestreuter Haufen: Nummer, Platz, Laubmenge (kein Teil).</summary>
    private sealed class ShingleSave { public PieceSave? Leaf; public int Id; public Vector2I Slot; public Transform3D? Local; public float Fill = 1f; }

    private sealed class LashingSave
    {
        public int A, B, Twin = -1;
        public Vector3 La, Lb, Na, Nb, AxisA, AxisB, FirmB, Tension, Gap0;
        public float Ra, Rb;
        public Basis Rel;
        public Vector3? Firm;
        public bool Span;
    }

    /// <summary>Godots Zahlengruppen als flache Zahlenlisten.</summary>
    private sealed class Floats<T>(Func<T, float[]> to, Func<float[], T> from) : JsonConverter<T>
    {
        public override T Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => from(JsonSerializer.Deserialize<float[]>(ref r, o)!);
        public override void Write(Utf8JsonWriter w, T v, JsonSerializerOptions o) => JsonSerializer.Serialize(w, to(v), o);
    }

    private static float[] Nine(Basis b) => new[] { b.X.X, b.X.Y, b.X.Z, b.Y.X, b.Y.Y, b.Y.Z, b.Z.X, b.Z.Y, b.Z.Z };
    private static Basis Nine(float[] f) => new(new Vector3(f[0], f[1], f[2]), new Vector3(f[3], f[4], f[5]), new Vector3(f[6], f[7], f[8]));

    private static readonly JsonSerializerOptions SaveFormat = new()
    {
        IncludeFields = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters =
        {
            new Floats<Vector3>(v => new[] { v.X, v.Y, v.Z }, f => new Vector3(f[0], f[1], f[2])),
            new Floats<Vector2I>(v => new float[] { v.X, v.Y }, f => new Vector2I((int)f[0], (int)f[1])),
            new Floats<Color>(c => new[] { c.R, c.G, c.B, c.A }, f => new Color(f[0], f[1], f[2], f[3])),
            new Floats<Basis>(Nine, Nine),
            new Floats<Transform3D>(t => Nine(t.Basis).Concat(new[] { t.Origin.X, t.Origin.Y, t.Origin.Z }).ToArray(), f => new Transform3D(Nine(f), new Vector3(f[9], f[10], f[11]))),
        },
    };

    // ---------------- Speichern ----------------

    /// <summary>
    /// Ganzes Spiel speichern. Ein offener Baumodus wird dafür kurz fertig gemacht (losgelassen, übergeben) und danach mit
    /// derselben Sicht wieder geöffnet.
    /// </summary>
    public void SaveTo(Stream target, DateTime now)
    {
        int building = BauPhysikAktiv ? _bpField : -1;
        var view = ViewNow();
        StopBauPhysik();
        ApplyBreaks();
        try { SaveGame.Write(_host.Sim, target, now, JsonSerializer.SerializeToUtf8Bytes(PackGame(), SaveFormat)); }
        finally
        {
            if (building >= 0) { StartBauPhysik(building); _rig.SetView(view.At, view.Size, view.Yaw, view.Tilt); }
        }
    }

    /// <summary>Vor dem Wechsel in ein anderes Spiel: Der Baumodus stellt Takt und Kamera um und muss vorher zu.</summary>
    public void Leave() => StopBauPhysik();

    private ViewSave ViewNow() => new() { At = _rig.Position, Size = _cam.Size, Yaw = _rig.Yaw, Tilt = _rig.Tilt };

    private GameSave PackGame() => new() { View = ViewNow(), Builds = _stands.Where(s => _host.Sim.World.Building.Crafts.Contains(s.Site)).Select(Pack).ToList() };

    private static BuildSave Pack(Stand s)
    {
        var refs = Refs(s.Pieces);
        BodyRef? Ref(RigidBody3D? b) => b != null && refs.TryGetValue(b, out var r) ? r : null;
        PieceSave Of(Piece p)
        {
            var o = new PieceSave
            {
                Id = p.Id, Kind = p.Kind, IsStick = p.IsStick, IsLeaves = p.IsLeaves, IsFork = p.IsFork, IsLump = p.IsLump, Stuck = p.Stuck, FloorPending = p.FloorPending,
                Length = p.Length, Radius = p.Radius, Depth = p.Depth, BuriedSign = p.BuriedSign, Crotch = p.Crotch, Com = p.Com, Hole = p.Hole - s.Phys, Axis0 = p.Axis0,
                Points = p.Points, Segs = p.Segs.Select(g => new SegSave { From = g.From, To = g.To, R = g.R }).ToList(),
                Look = new() { Color = p.Mat.AlbedoColor, VertexColor = p.Mat.VertexColorUseAsAlbedo, TwoSided = p.Mat.CullMode == BaseMaterial3D.CullModeEnum.Disabled, Roughness = p.Mat.Roughness },
                Bodies = BodiesOf(p).Select(b => Pack(b, p)).ToList(),
            };
            if (p.Chain is { } c) o.Chain = new() { SegPart = c.SegPart, Joint = c.Joint, JointK = c.JointK, Mass = c.Mass };
            if (p.Clay is { } clay)
                o.Clay = new()
                {
                    AnchorsAtStart = clay.AnchorsAtStart, Seed = clay.Seed, Floor = clay.Floor,
                    Cells = clay.Cells.Select(k => new CellSave { At = k.Key, On = Ref(k.Value.Body), Ground = k.Value.Ground }).ToList(),
                    Anchors = clay.Anchors.Where(a => Ref(a.B) != null).Select(a => new AnchorSave { On = Ref(a.B)!, OnClay = a.OnClay, OnCarrier = a.OnCarrier }).ToList(),
                    Excepted = clay.Excepted.Select(Ref).OfType<BodyRef>().ToList(),
                };
            else if (p.Thatch is { } t)
                o.Thatch = new()
                {
                    Strewn = t.Strewn, Pierced = t.Pierced.Select(Ref).OfType<BodyRef>().ToList(),
                    Shingles = t.Shingles.Select(x => t.Strewn ? new ShingleSave { Id = x.Id, Slot = x.Slot, Fill = x.Fill } : new ShingleSave { Leaf = Of(x.P), Slot = x.Slot, Local = x.Local }).ToList(),
                };
            else (o.Mesh, o.Outline) = Forms.GetValue(p, PackForm);
            return o;
        }
        return new BuildSave
        {
            Site = s.Site.Id, Field = s.Field, Fields = s.Fields.ToList(), Pieces = s.Pieces.Select(Of).ToList(),
            Lashings = s.Lashings.Select(l => new LashingSave
            {
                A = l.A.Id, B = l.B.Id, Twin = l.Twin is { } twin ? s.Lashings.IndexOf(twin) : -1, La = l.La, Lb = l.Lb, Na = l.Na, Nb = l.Nb, AxisA = l.AxisA, AxisB = l.AxisB,
                Ra = l.Ra, Rb = l.Rb, Rel = l.Rel, Firm = l.Firm, FirmB = l.FirmB, Tension = l.Tension, Span = l.Span,
                Gap0 = l.Gap0 * (1f - Mathf.Clamp((float)((Now - l.PullFrom) / (Bast.WrapTime * 2f)), 0f, 1f)), // was noch zuzuziehen ist
            }).ToList(),
            Passing = s.Passing.Select(x => new[] { x.A.Id, x.B.Id }).ToList(),
        };
    }

    private static Dictionary<RigidBody3D, BodyRef> Refs(IEnumerable<Piece> pieces) =>
        pieces.SelectMany(p => BodiesOf(p).Select((b, i) => (b, new BodyRef { Piece = p.Id, Link = i }))).ToDictionary(x => x.b, x => x.Item2);

    private static BodySave Pack(RigidBody3D b, Piece p)
    {
        // eben in einer Reihe gesetzt: kurz stark gedämpft (SettleGently), das gehört nicht in den Spielstand
        bool settling = !p.IsLeaves && b.LinearDamp >= Reihe.SettleDamp;
        return new BodySave
        {
            At = b.Transform, Mass = b.Mass, LinearDamp = settling ? 0.3f : b.LinearDamp, AngularDamp = settling ? 1.5f : b.AngularDamp,
            Friction = b.PhysicsMaterialOverride.Friction, Bounce = b.PhysicsMaterialOverride.Bounce, Rough = b.PhysicsMaterialOverride.Rough,
            OnFloor = (b.CollisionMask & FloorLayer) != 0, Contacts = b.ContactMonitor ? b.MaxContactsReported : 0,
            // Lehm und Laub bauen ihre Kästen selbst
            Shapes = p.Clay != null || p.Thatch != null ? new() : b.GetChildren().OfType<CollisionShape3D>().Select(c => new ShapeSave
            {
                At = c.Transform, Box = (c.Shape as BoxShape3D)?.Size, Hull = (c.Shape as ConvexPolygonShape3D)?.Points,
            }).ToList(),
        };
    }

    /// <summary>Netze je Teil, einmal gelesen: Sie ändern sich nie, und Zurückholen von der Grafikkarte dauert.</summary>
    private static readonly ConditionalWeakTable<Piece, Tuple<byte[][], byte[][]?>> Forms = new();

    private static Tuple<byte[][], byte[][]?> PackForm(Piece p)
    {
        var (mesh, line) = (p.View.GetChild<MeshInstance3D>(0).Mesh, p.View.GetChild<MeshInstance3D>(1).Mesh);
        return Tuple.Create(PackMesh(mesh), line == mesh ? null : PackMesh(line));
    }

    /// <summary>Ein Netz, je Oberfläche ein Block: Orte und Normalen in halber Genauigkeit (unter 1 mm), Farben, Dreiecke.</summary>
    private static byte[][] PackMesh(Mesh mesh)
    {
        var blocks = new byte[mesh.GetSurfaceCount()][];
        for (int s = 0; s < blocks.Length; s++)
        {
            using var arrays = mesh.SurfaceGetArrays(s); // bis zum Ende festhalten, siehe SpaceQuery
            var at = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            var index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            void Put(Vector3 v) { w.Write((Half)v.X); w.Write((Half)v.Y); w.Write((Half)v.Z); }
            w.Write(at.Length); w.Write(normals.Length); w.Write(colors.Length); w.Write(index.Length);
            foreach (var v in at) Put(v);
            foreach (var v in normals) Put(v);
            foreach (var c in colors) w.Write(c.ToRgba32());
            foreach (int i in index) w.Write(i);
            w.Flush();
            blocks[s] = stream.ToArray();
        }
        return blocks;
    }

    private static ArrayMesh UnpackMesh(byte[][] blocks)
    {
        var mesh = new ArrayMesh();
        foreach (var block in blocks)
        {
            using var r = new BinaryReader(new MemoryStream(block));
            var (at, normals, colors, index) = (new Vector3[r.ReadInt32()], new Vector3[r.ReadInt32()], new Color[r.ReadInt32()], new int[r.ReadInt32()]);
            Vector3 Get() => new((float)r.ReadHalf(), (float)r.ReadHalf(), (float)r.ReadHalf());
            for (int i = 0; i < at.Length; i++) at[i] = Get();
            for (int i = 0; i < normals.Length; i++) normals[i] = Get();
            for (int i = 0; i < colors.Length; i++) colors[i] = new Color(r.ReadUInt32());
            for (int i = 0; i < index.Length; i++) index[i] = r.ReadInt32();
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = at;
            if (normals.Length > 0) arrays[(int)Mesh.ArrayType.Normal] = normals;
            if (colors.Length > 0) arrays[(int)Mesh.ArrayType.Color] = colors;
            if (index.Length > 0) arrays[(int)Mesh.ArrayType.Index] = index;
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        }
        return mesh;
    }

    // ---------------- Laden ----------------

    private ViewSave? _savedView;

    /// <summary>Bauten aus dem Spielstand hinstellen. Einer, der sich nicht lesen lässt, bekommt die schlichte Darstellung.</summary>
    private void LoadBuilds()
    {
        if (WorldBuilder.LoadedGame is not { Length: > 0 } bytes) return;
        WorldBuilder.LoadedGame = null;
        GameSave save;
        try { save = JsonSerializer.Deserialize<GameSave>(bytes, SaveFormat)!; }
        catch (JsonException e) { GD.PushWarning($"Spielstand: Bauten nicht lesbar: {e.Message}"); return; }
        _savedView = save.View;
        foreach (var b in save.Builds)
        {
            if (_host.Sim.World.Building.Crafts.FirstOrDefault(c => c.Id == b.Site) is not { } site) continue;
            PhysOrigin = PhysRaum(_physSlot++);
            SawBreak(site);
            try { _stands.Add(Unpack(b, site)); }
            catch (Exception e) when (e is IOException or ArgumentException or InvalidOperationException or IndexOutOfRangeException or KeyNotFoundException or NullReferenceException)
            {
                GD.PushWarning($"Spielstand: Bau {b.Site} nicht lesbar: {e}");
                _bp!.QueueFree();
                _bpView!.QueueFree();
            }
            _bp = _bpView = null;
            _pieces.Clear();
            _lashings.Clear();
            _passing.Clear();
        }
    }

    /// <summary>Stellt einen Bau hin, fest wie nach „Fertig“. Nutzt dafür dieselben Listen wie der Baumodus.</summary>
    private Stand Unpack(BuildSave save, CraftSite site)
    {
        var land = _host.Sim.World.Terrain;
        _bp = new Node3D { Name = "Bauphysik", Position = PhysOrigin, ProcessMode = ProcessModeEnum.Always };
        AddChild(_bp);
        _bpView = new Node3D { Name = $"Gebautes{site.Id}", Position = HexMetrics.Center(land, save.Field, land.Layers[save.Field]) + _terrain.Position, Scale = Vector3.One / Meters };
        GetNode<Node3D>("../Presentation").AddChild(_bpView);

        foreach (var s in save.Pieces) _pieces.Add(Unpack(s));
        var byId = _pieces.ToDictionary(p => p.Id);
        RigidBody3D? Body(BodyRef? r) => r != null && byId.TryGetValue(r.Piece, out var p) ? BodiesOf(p).ElementAtOrDefault(r.Link) : null;
        foreach (var s in save.Pieces)
        {
            var p = byId[s.Id];
            if (s.Clay is { } c)
            {
                var clay = p.Clay = new Clay { AnchorsAtStart = c.AnchorsAtStart, Seed = c.Seed, Floor = c.Floor };
                foreach (var k in c.Cells) clay.Cells[k.At] = Body(k.On) is { } on ? new ClayCell(byId[k.On!.Piece], on, k.Ground) : new ClayCell(null, null, k.Ground);
                foreach (var a in c.Anchors)
                    if (Body(a.On) is { } on) clay.Anchors.Add(new ClayAnchor { P = byId[a.On.Piece], B = on, OnClay = a.OnClay, OnCarrier = a.OnCarrier });
                RebuildClay(p);
                RebuildClayShapes(p);
                foreach (var b in c.Excepted.Select(Body).OfType<RigidBody3D>())
                    if (clay.Excepted.Add(b)) { p.Body.AddCollisionExceptionWith(b); b.AddCollisionExceptionWith(p.Body); }
            }
            if (s.Thatch is { } t)
            {
                // Spielstände vom 28.12.2026 haben Gestreutes noch aus großen Bündeln: Es bleibt so, als wären sie gelegt
                p.Thatch = new Thatch { Strewn = t.Strewn && t.Shingles.All(x => x.Leaf == null) };
                foreach (var x in t.Shingles)
                {
                    if (x.Leaf == null)
                    {
                        var heap = new Shingle { Id = x.Id, Slot = x.Slot, Local = new Transform3D(Basis.Identity, new Vector3(x.Slot.X, 0, x.Slot.Y) * Streuen.Cell) };
                        _pieceId = Math.Max(_pieceId, x.Id);
                        SetFill(p.Thatch, heap, x.Fill);
                        p.Thatch.Shingles.Add(heap);
                        continue;
                    }
                    var leaf = Unpack(x.Leaf);
                    p.Thatch.Shingles.Add(new Shingle { P = leaf, Slot = x.Slot, Local = x.Local!.Value });
                    Park(leaf);
                }
                foreach (var b in t.Pierced.Select(Body).OfType<RigidBody3D>()) Except(p, b, true);
                RebuildThatchShapes(p);
                if (p.Thatch.Strewn) FinishLeaves(p); else RebuildThatch(p);
            }
        }
        foreach (var s in save.Lashings)
        {
            var (a, b) = (byId[s.A], byId[s.B]);
            var l = new Lashing
            {
                A = a, B = b, La = s.La, Lb = s.Lb, Na = s.Na, Nb = s.Nb, AxisA = s.AxisA, AxisB = s.AxisB, Ra = s.Ra, Rb = s.Rb, Rel = s.Rel,
                Firm = s.Firm, FirmB = s.FirmB, Tension = s.Tension, Span = s.Span, Gap0 = s.Gap0, PullFrom = Now, Made = Now - Bast.WrapTime,
            };
            foreach (var x in BodiesOf(a)) foreach (var y in BodiesOf(b)) { x.AddCollisionExceptionWith(y); y.AddCollisionExceptionWith(x); }
            MakeLashView(l);
            PlaceLashView(l);
            _lashings.Add(l);
        }
        for (int i = 0; i < _lashings.Count; i++)
            if (save.Lashings[i].Twin is >= 0 and var twin) _lashings[i].Twin = _lashings[twin];
        foreach (var x in save.Passing)
            if (byId.TryGetValue(x[0], out var a) && byId.TryGetValue(x[1], out var b)) LetPass(a, b);

        var stand = new Stand { Field = save.Field, Phys = PhysOrigin, Bodies = _bp, View = _bpView, Site = site };
        stand.Pieces.AddRange(_pieces);
        stand.Lashings.AddRange(_lashings);
        stand.Passing.AddRange(_passing);
        stand.Fields.AddRange(save.Fields);
        return stand;
    }

    /// <summary>Ein Teil mit seinen Körpern und seinem Bild, fest an seinem Ort.</summary>
    private Piece Unpack(PieceSave s)
    {
        var look = new StandardMaterial3D
        {
            AlbedoColor = s.Look.Color, Roughness = s.Look.Roughness, VertexColorUseAsAlbedo = s.Look.VertexColor, VertexColorIsSrgb = s.Look.VertexColor,
            CullMode = s.Look.TwoSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back,
        };
        var bodies = s.Bodies.Select(Unpack).ToArray();
        // Flächen aus Lehm und Laub fangen wie beim Streichen und Streuen mit leeren Netzen an
        var p = Finish(bodies[0], s.Mesh == null ? new ArrayMesh() : UnpackMesh(s.Mesh), look, s.Points, s.IsStick, s.Mesh == null ? new ArrayMesh() : s.Outline == null ? null : UnpackMesh(s.Outline));
        if (s.Mesh != null) Forms.Add(p, Tuple.Create(s.Mesh, s.Outline));
        else p.Body.ContinuousCd = false; // die Flächen sind groß und langsam
        if (s.Clay != null) p.Body.FreezeMode = RigidBody3D.FreezeModeEnum.Kinematic;
        (p.Id, _pieceId) = (s.Id, Math.Max(_pieceId, s.Id));
        (p.Kind, p.IsLeaves, p.IsFork, p.IsLump, p.Stuck, p.FloorPending) = (s.Kind, s.IsLeaves, s.IsFork, s.IsLump, s.Stuck, s.FloorPending);
        (p.Length, p.Radius, p.Depth, p.BuriedSign) = (s.Length, s.Radius, s.Depth, s.BuriedSign);
        (p.Crotch, p.Com, p.Hole, p.Axis0) = (s.Crotch, s.Com, s.Hole + PhysOrigin, s.Axis0);
        p.Segs = s.Segs.Select(g => (g.From, g.To, g.R)).ToList();
        if (s.Chain is { } c)
        {
            p.Chain = new Chain { Bodies = bodies, SegPart = c.SegPart, Joint = c.Joint, JointK = c.JointK, Mass = c.Mass, Prev = new Transform3D[bodies.Length], Curr = new Transform3D[bodies.Length] };
            SkinChain(p, c.Joint.Select(j => j.X).ToArray());
        }
        // Stöße merken sich die Ruhelage beim Anlegen: erst alle Glieder deckungsgleich, dann jedes an seinen Ort
        bodies[0].Transform = s.Bodies[0].At;
        _bp!.AddChild(bodies[0]);
        PlaceChain(p, s.Bodies[0].At, _bp);
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i].Transform = s.Bodies[i].At;
            bodies[i].ForceUpdateTransform();
            bodies[i].CollisionLayer = PieceLayer;
            bodies[i].CollisionMask = s.Bodies[i].OnFloor ? FloorLayer | PieceLayer : PieceLayer;
        }
        _bpView!.AddChild(p.View);
        p.Prev = p.Curr = p.Body.GlobalTransform;
        CaptureChain(p);
        CaptureChain(p); // zweimal: auch die Lage davor
        p.View.Transform = s.Bodies[0].At;
        PoseChain(p, 1f);
        if (p.Stuck) UpdateHole(p);
        return p;
    }

    private static RigidBody3D Unpack(BodySave s)
    {
        var body = new RigidBody3D
        {
            Mass = s.Mass, LinearDamp = s.LinearDamp, AngularDamp = s.AngularDamp, ContinuousCd = true, CanSleep = true, Freeze = true,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = s.Friction, Bounce = s.Bounce, Rough = s.Rough },
        };
        if (s.Contacts > 0) (body.ContactMonitor, body.MaxContactsReported) = (true, s.Contacts);
        foreach (var x in s.Shapes)
            body.AddChild(new CollisionShape3D { Transform = x.At, Shape = x.Box is { } size ? new BoxShape3D { Size = size } : new ConvexPolygonShape3D { Points = x.Hull } });
        return body;
    }
}
