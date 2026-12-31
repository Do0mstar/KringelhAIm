using System.Linq;
using System.Collections.Generic;
using Godot;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt jedes Tier als kleine Low-Poly-Figur. Position wird zwischen altem und neuem Feld
/// weich überblendet, Blickrichtung folgt der Bewegung, schlafende Tiere liegen flach.
/// Eine MultiMesh je Art. Je Bild wird pro Art ein Zahlenpuffer gefüllt und in einem Aufruf übergeben (statt zwei
/// Godot-Aufrufen je Tier); Arten werden nach Verweis gesucht, nicht nach Wert (CreatureSpecies ist ein Record mit rund
/// 30 Feldern, sein Hash kostete je Tier und Bild mehrere Mikrosekunden).
/// </summary>
public partial class CreatureView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath TerrainPath { get; set; } = "../TerrainView";

    private SimulationHost _host = null!;
    private TerrainGrid _t = null!;
    /// <summary>Eine Art im Bild: MultiMesh, Puffer (16 Zahlen je Tier: 3×4 Lage, Farbe) und Zahl der Tiere in diesem Bild.</summary>
    private sealed class Slot(MultiMesh mesh, Color color)
    {
        public readonly MultiMesh Mesh = mesh;
        /// <summary>Instanzfarbe: Grundfarbe der Art, bei Modellen der Umfärbe-Faktor (Modellfarben stecken in den Ecken).</summary>
        public readonly Color Color = color;
        public float[] Buffer = new float[64 * Stride];
        public int Count;
    }

    private const int Stride = 16;
    private readonly Dictionary<CreatureSpecies, Slot> _slots = new(ReferenceEqualityComparer.Instance);
    private readonly List<Slot> _slotList = new();
    private CreatureSpecies? _lastSpecies;
    private Slot? _lastSlot;
    private readonly Dictionary<int, float> _heading = new();

    /// <summary>Flughöhe fliegender Tiere über Boden oder Wasser (ADR 0022), in Schichthöhen.</summary>
    private const float FlyHeight = 0.7f;
    /// <summary>So schnell steigt oder sinkt ein Flieger (Schichthöhen je Sekunde): kurze Pausen zwischen Schritten bleiben in der Luft.</summary>
    private const float LiftRate = 1.2f;
    private readonly Dictionary<int, float> _lift = new();
    private MultiMesh _shadows = null!;
    private float[] _shadowBuffer = new float[64 * Stride];

    /// <summary>
    /// Fertiges Modell (CC0, siehe assets/models/QUELLEN.md) für eine Tierart. Length: Länge im Verhältnis zur
    /// Grundform (Schnauze bis Schwanzspitze); Tint: wie stark das Modell auf die Farbe der Art umgefärbt wird
    /// (1 = ganz, für geliehene Modelle wie Fuchs → Marder; 0 = Modellfarben bleiben).
    /// </summary>
    private sealed record ModelSpec(string Path, float Length, float Tint);

    private static ModelSpec? ModelFor(CreatureSpecies s) => (s.Look?.Shape ?? "Deer") switch
    {
        "Deer" => new(ModelLibrary.Deer, 1.1f, 0.4f),
        "Fox" => new(ModelLibrary.Fox, 1f, s.Id == "fuchs" ? 0.3f : 1f), // Baummarder: Fuchs in dunklem Braun
        "Wolf" => new(ModelLibrary.Wolf, 1f, 0.3f),
        "Boar" => new(ModelLibrary.Pig, 1.05f, 1f),         // Wildschwein: Hausschwein, dunkel umgefärbt
        "Mouse" => new(ModelLibrary.Rat, 1f, 0.8f),          // Feldmaus: Ratte, klein
        "Otter" => new(ModelLibrary.Rat, 1f, 1f),            // Fischotter: Ratte, groß und dunkel (kein CC0-Otter)
        _ => null, // Feldhase, Eichhörnchen, Stockente, Dachs, Waldkauz: kein passendes CC0-Modell, Grundform bleibt
    };

    /// <summary>Mesh und Instanzfarbe einer Art; <paramref name="model"/> = false erzwingt die Grundform (Tierschau).</summary>
    private static (Mesh Mesh, Color Color) LookOf(CreatureSpecies s, bool model = true)
    {
        string shape = s.Look?.Shape ?? "Deer";
        float size = s.Look?.Size ?? 0.2f;
        var color = new Color(s.Look?.Color ?? "#888888");
        var basic = BuildBody(shape, size);
        if (!model || ModelFor(s) is not { } spec) return (basic, color);
        // so lang wie die Grundform; Quaternius-Tiere blicken nach +Z, hier blickt alles nach -Z: halbe Drehung
        var mesh = ModelLibrary.FitLength(spec.Path, basic.GetAabb().Size.Z * spec.Length, 180f);
        if (mesh == null) return (basic, color);
        // Alle Tiere einer Art teilen eine große MultiMesh, dort greift die automatische Stufenwahl nicht: feste
        // vereinfachte Fassung, kleine Tiere (Mäuse, oft rund 1000 Stück) besonders grob
        mesh = ModelLibrary.Simplified(mesh, size < 0.2f ? 300 : 1200);
        var tint = Colors.White.Lerp(ModelLibrary.Tint(color, ModelLibrary.AverageColor(mesh)), spec.Tint);
        return (mesh, tint);
    }

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _t = _host.Sim.World.Terrain;
        Position = GetNode<Node3D>(TerrainPath).Position;
        foreach (var s in _host.Sim.World.Creatures.All) if (s is not Kringelheim.Sim.Dorf.Foermling) EnsureSpecies(s.Species);
        // Schatten unter fliegenden Tieren: flache dunkle Scheiben, eine MultiMesh für alle
        _shadows = NewMultiMesh(new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.01f, RadialSegments = 12, Rings = 1 });
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _shadows,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = Colors.White,
            },
        });
        // für Bildprüfungen: "-- --tierschau" stellt jede Art zweimal neben die Spielfigur (Grundform / Modell)
        if (Switches.Has("--tierschau")) CallDeferred(MethodName.BuildGallery);
    }

    private static StandardMaterial3D NewMaterial() =>
        new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.85f };

    /// <summary>Platz einer Art im Bild, beim ersten Tier der Art angelegt; die letzte Art wird gemerkt (Tiere liegen oft nach Art beisammen).</summary>
    private Slot EnsureSpecies(CreatureSpecies s)
    {
        if (ReferenceEquals(s, _lastSpecies)) return _lastSlot!;
        if (!_slots.TryGetValue(s, out var slot))
        {
            var (mesh, color) = LookOf(s);
            var mm = NewMultiMesh(mesh);
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = NewMaterial() });
            slot = new Slot(mm, color);
            _slots[s] = slot;
            _slotList.Add(slot);
        }
        _lastSpecies = s;
        _lastSlot = slot;
        return slot;
    }

    private static MultiMesh NewMultiMesh(Mesh mesh) => new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = 64,
            VisibleInstanceCount = 0,
        };

    /// <summary>
    /// Tierschau: jede Art zweimal nebeneinander vor der Kamera, hinten die alte Grundform, vorn das Modell, alle mit
    /// Blick nach rechts im Bild. Zeigt der Kopf eines Modells nach rechts, stimmt seine Blickrichtung (-Z) im Spiel.
    /// </summary>
    private void BuildGallery()
    {
        if (_host.Sim.World.Village.Player is not { } player || GetViewport().GetCamera3D() is not { } cam) return;
        var origin = LocalPositionOf(player);
        var right = cam.GlobalBasis.X with { Y = 0 };
        right = right.Normalized();
        var back = new Vector3(-right.Z, 0, right.X); // im Bild nach oben (von der Kamera weg)
        if (back.Dot(cam.GlobalBasis.Z) > 0) back = -back;
        float yaw = Mathf.Atan2(-right.X, -right.Z); // wie im Spiel: -Z zeigt in Laufrichtung
        var species = CreatureCatalog.DefaultAnimals();
        var gallery = new Node3D { Name = "Tierschau" };
        AddChild(gallery);
        const float step = 0.62f;
        if (cam.Projection == Camera3D.ProjectionType.Orthogonal) cam.Size = 4.5f; // nah heran
        // nur die Schau zeigen: Pflanzen, Förmlinge und die echten Tiere ausblenden
        foreach (var name in new[] { "../VegetationView", "../VillagerView" }) if (GetNodeOrNull<Node3D>(name) is { } v) v.Visible = false;
        foreach (var n in GetChildren()) if (n is MultiMeshInstance3D mmi) mmi.Visible = false;
        for (int i = 0; i < species.Count; i++)
        {
            for (int row = 0; row < 2; row++)
            {
                var (mesh, color) = LookOf(species[i], model: row == 1);
                var p = origin + right * ((i - (species.Count - 1) / 2f) * step) + back * (row == 0 ? 1.6f : 0.9f);
                int f = HexMetrics.FieldAt(_t, p);
                if (f >= 0) p.Y = _t.Layers[f] * HexMetrics.LayerStep;
                var mat = NewMaterial();
                mat.AlbedoColor = color;
                gallery.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Transform = new Transform3D(new Basis(Vector3.Up, yaw), p) });
                if (row == 1)
                    gallery.AddChild(new Label3D
                    {
                        Text = species[i].Name, PixelSize = 0.0025f, FontSize = 32, OutlineSize = 10, NoDepthTest = true,
                        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Position = p - back * 0.3f,
                    });
            }
        }
    }

    /// <summary>Weltposition eines Lebewesens (ohne den Versatz dieser Ansicht).</summary>
    public Vector3 LocalPositionOf(Creature c)
    {
        bool floats = c.Species.Swims || c is Kringelheim.Sim.Dorf.Foermling { Boat: not null };
        // Ein Förmling im tiefen Wasser schwimmt: Der Kopf bleibt oben, statt dass er am Grund geht (Brücke unter ihm gebrochen)
        bool swims = c is Kringelheim.Sim.Dorf.Foermling { Boat: null };
        var a = HexMetrics.Center(_t, c.PreviousField, swims ? SwimHeight(c.PreviousField) : StandHeight(c.PreviousField, floats));
        var b = HexMetrics.Center(_t, c.Field, swims ? SwimHeight(c.Field) : StandHeight(c.Field, floats));
        float k = c.MoveProgressAt(_host.Sim.Alpha); // fein zwischen zwei Ticks: bei rund 2 Ticks/s sonst ruckelig
        var p = a.Lerp(b, k);
        if (c is Kringelheim.Sim.Dorf.Foermling { Boat: null } || c.LedBy != null)
        {
            var w = _host.Sim.World;
            if (c.PreviousField != c.Field && k < 1f && w.Building.DeckBetween(c.PreviousField, c.Field) is { } way) return OnDeck(w, way, a, b, k);
            if ((k >= 1f || c.PreviousField == c.Field) && !CanWade(c.Field) && w.Building.DeckOn(c.Field) is { } deck) return Observer.InWorld(w, deck.Site, deck.Points[0]);
        }
        // kleiner Bogen beim Schichtwechsel, leichter Versatz je Tier, damit Gruppen nicht ineinander stehen
        p.Y = Mathf.Lerp(a.Y, b.Y, Mathf.SmoothStep(0, 1, k)) + Mathf.Sin(k * Mathf.Pi) * 0.08f;
        if (c.Pen is { } pen) return _penned.TryGetValue(c.Id, out var inPen) ? inPen.At : PenPoint(pen, c, 0);
        float ang = c.Id * 2.399f;
        p += new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 0.18f;
        return p;
    }

    /// <summary>So tief (Schichten, je 1 m) hängt ein schwimmender Förmling im Wasser.</summary>
    private const float SwimDepth = 0.5f;
    private float SwimHeight(int field) => Mathf.Max(_t.Layers[field], StandHeight(field, true) - SwimDepth);

    private bool CanWade(int field) => _t.Layers[field] > TerrainGrid.WaterLayer && _host.Sim.World.Ecology.WaterDepth[field] <= 0.05f;

    /// <summary>Stelle beim Anteil <paramref name="k"/> eines Wegs über Gebautes; an Land beginnt und endet er an der Feldmitte.</summary>
    private static Vector3 OnDeck(Kringelheim.Sim.Core.World w, Kringelheim.Sim.Bauen.DeckStep way, Vector3 from, Vector3 to, float k)
    {
        var points = way.Points.Select(p => Observer.InWorld(w, way.Site, p)).ToList();
        if (way.FromGround) points.Insert(0, from);
        if (way.ToGround) points.Add(to);
        float left = k * points.Zip(points.Skip(1), (x, y) => x.DistanceTo(y)).Sum();
        for (int i = 0; i + 1 < points.Count; i++)
        {
            float d = points[i].DistanceTo(points[i + 1]);
            if (left <= d) return points[i].Lerp(points[i + 1], d > 0f ? left / d : 0f);
            left -= d;
        }
        return points[^1];
    }

    /// <summary>
    /// Höhe, auf der ein Lebewesen steht: der Boden, oder für Schwimmer und Förmlinge im Boot die Wasseroberfläche
    /// (wie TerrainView sie zeichnet; ADR 0015).
    /// </summary>
    public float StandHeight(int field, bool floats)
    {
        if (!floats) return _t.Layers[field];
        if (_t.Layers[field] <= TerrainGrid.WaterLayer) return EcologyState.SeaLevel;
        float depth = _host.Sim.World.Ecology.WaterDepth[field];
        return depth > 0.15f ? _t.Layers[field] + depth : _t.Layers[field];
    }

    /// <summary>Wo ein Tier im Gehege gerade steht und wohin es trottet.</summary>
    private readonly Dictionary<int, (Vector3 At, int Leg, double Next)> _penned = new();

    private Vector3 PenPoint(Kringelheim.Sim.Bauen.Spot pen, Creature c, int leg)
    {
        var floor = pen.Shape.Floor;
        var p = floor[(int)((uint)(c.Id * 7919 + leg * 104729) % (uint)floor.Count)];
        return Observer.InWorld(_host.Sim.World, pen.Site, new System.Numerics.Vector3(p.X, 0, p.Y));
    }

    /// <summary>Nur Anzeige: Das Tier trottet im Zaun von Stelle zu Stelle; schläft es, bleibt es liegen.</summary>
    private Vector3 WalkInPen(Creature c, float dt)
    {
        var pen = c.Pen!;
        double now = Time.GetTicksMsec() / 1000.0;
        if (!_penned.TryGetValue(c.Id, out var s)) s = (PenPoint(pen, c, 0), 0, now + 1);
        var goal = PenPoint(pen, c, s.Leg);
        var way = goal - s.At;
        if (c.Action != ActionKind.Sleep && !_host.Sim.Paused)
        {
            if (way.Length() > 2.5f) s.At = goal; // anderes Gehege
            else if (way.Length() > 0.01f)
            {
                s.At = s.At.MoveToward(goal, 0.16f * dt);
                _heading[c.Id] = Mathf.LerpAngle(_heading.GetValueOrDefault(c.Id), Mathf.Atan2(-way.X, -way.Z), Mathf.Min(1f, 4f * dt));
                s.Next = now + 2 + c.Id % 5;
            }
            else if (now > s.Next) s.Leg++;
        }
        _penned[c.Id] = s;
        return s.At;
    }

    public override void _Process(double delta) => PerfProbe.Time("CreatureView", Draw);

    private void Draw()
    {
        var all = _host.Sim.World.Creatures.All;
        var village = _host.Sim.World.Village;
        foreach (var s in _slotList) s.Count = 0;
        int shadows = 0;
        float dt = (float)GetProcessDeltaTime();
        foreach (var c in all)
        {
            // Förmlinge zeigt VillagerView; Tiere im Nebel bleiben verborgen
            if (c is Kringelheim.Sim.Dorf.Foermling || !village.IsKnown(c.Field)) continue;
            var slot = EnsureSpecies(c.Species);
            int n = slot.Count++;
            if ((n + 1) * Stride > slot.Buffer.Length) System.Array.Resize(ref slot.Buffer, slot.Buffer.Length * 2); // wächst mit der Population

            var pos = LocalPositionOf(c);
            if (c.Pen != null) pos = WalkInPen(c, dt);
            else if (c.PreviousField != c.Field)
            {
                var from = HexMetrics.Center(_t, c.PreviousField, 0);
                var to = HexMetrics.Center(_t, c.Field, 0);
                _heading[c.Id] = Mathf.Atan2(-(to.X - from.X), -(to.Z - from.Z));
            }
            float yaw = _heading.GetValueOrDefault(c.Id, c.Id * 0.7f);
            float grow = c.IsAdult ? 1f : 0.55f + 0.45f * c.Age / c.Species.Maturity;
            var scale = c.Action == ActionKind.Sleep ? new Vector3(grow, grow * 0.55f, grow) : new Vector3(grow, grow, grow);
            var b = new Basis(Vector3.Up, yaw).Scaled(scale);
            // Fliegen (ADR 0022): in der Bewegung etwas über dem Boden, darunter ein Schatten
            if (c.Species.Flies)
            {
                bool moving = c.MoveProgressAt(_host.Sim.Alpha) < 1f || c.Action is ActionKind.Hunt or ActionKind.Flee;
                float lift = _lift.GetValueOrDefault(c.Id);
                lift = Mathf.MoveToward(lift, moving && c.Action != ActionKind.Sleep ? FlyHeight : 0f, LiftRate * dt);
                _lift[c.Id] = lift;
                if (lift > 0.01f)
                {
                    float ground = pos.Y;
                    pos.Y += lift;
                    if ((shadows + 1) * Stride > _shadowBuffer.Length) System.Array.Resize(ref _shadowBuffer, _shadowBuffer.Length * 2);
                    float r = (c.Species.Look?.Size ?? 0.2f) * 2.2f * grow * (1f - 0.25f * lift / FlyHeight);
                    var sb = _shadowBuffer;
                    int si = shadows++ * Stride;
                    sb[si] = r; sb[si + 1] = 0; sb[si + 2] = 0; sb[si + 3] = pos.X;
                    sb[si + 4] = 0; sb[si + 5] = 1; sb[si + 6] = 0; sb[si + 7] = ground + 0.03f;
                    sb[si + 8] = 0; sb[si + 9] = 0; sb[si + 10] = r; sb[si + 11] = pos.Z;
                    sb[si + 12] = 0; sb[si + 13] = 0; sb[si + 14] = 0; sb[si + 15] = 0.35f;
                }
            }
            // Godot-Pufferform: Zeilen der 3×4-Matrix (Spalten der Basis sind X, Y, Z), dann die Farbe
            var buf = slot.Buffer;
            int i = n * Stride;
            buf[i] = b.X.X; buf[i + 1] = b.Y.X; buf[i + 2] = b.Z.X; buf[i + 3] = pos.X;
            buf[i + 4] = b.X.Y; buf[i + 5] = b.Y.Y; buf[i + 6] = b.Z.Y; buf[i + 7] = pos.Y;
            buf[i + 8] = b.X.Z; buf[i + 9] = b.Y.Z; buf[i + 10] = b.Z.Z; buf[i + 11] = pos.Z;
            buf[i + 12] = slot.Color.R; buf[i + 13] = slot.Color.G; buf[i + 14] = slot.Color.B; buf[i + 15] = slot.Color.A;
        }
        foreach (var s in _slotList)
        {
            var mm = s.Mesh;
            int capacity = s.Buffer.Length / Stride;
            if (mm.InstanceCount != capacity) mm.InstanceCount = capacity;
            if (s.Count > 0) mm.Buffer = s.Buffer;
            mm.VisibleInstanceCount = s.Count;
        }
        if (_shadows.InstanceCount != _shadowBuffer.Length / Stride) _shadows.InstanceCount = _shadowBuffer.Length / Stride;
        if (shadows > 0) _shadows.Buffer = _shadowBuffer;
        _shadows.VisibleInstanceCount = shadows;
        if (_penned.Count > 200) foreach (int id in _penned.Keys.Except(all.Where(c => c.Pen != null).Select(c => c.Id)).ToList()) _penned.Remove(id);
        if (_heading.Count > all.Count * 2 + 100) _heading.Clear();
        if (_lift.Count > all.Count * 2 + 100) _lift.Clear();
    }

    /// <summary>Einfacher Körper aus Grundformen, je nach Gestalt der Art; nach -Z blickend.</summary>
    private static Mesh BuildBody(string shape, float size)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Add(PrimitiveMesh m, Vector3 at, Vector3 scale)
        {
            var xf = new Transform3D(Basis.Identity.Scaled(scale), at);
            var tmp = new SurfaceTool();
            tmp.CreateFrom(m, 0);
            st.AppendFrom(tmp.Commit(), 0, xf);
        }
        var box = new BoxMesh { Size = Vector3.One };
        var ball = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 6, Rings = 3 };
        float s = size;
        switch (shape)
        {
            case "Hopper": // rundlicher Körper, langer Kopf mit Ohren
                Add(ball, new(0, s * 0.45f, 0), new(s * 0.7f, s * 0.6f, s));
                Add(ball, new(0, s * 0.8f, -s * 0.45f), new(s * 0.4f, s * 0.4f, s * 0.45f));
                Add(box, new(-s * 0.08f, s * 1.15f, -s * 0.4f), new(s * 0.08f, s * 0.45f, s * 0.12f));
                Add(box, new(s * 0.08f, s * 1.15f, -s * 0.4f), new(s * 0.08f, s * 0.45f, s * 0.12f));
                break;
            case "Fox": // flach, spitze Schnauze, Schwanz
                Add(box, new(0, s * 0.5f, 0), new(s * 0.45f, s * 0.4f, s * 1.1f));
                Add(box, new(0, s * 0.7f, -s * 0.65f), new(s * 0.35f, s * 0.35f, s * 0.45f));
                Add(box, new(0, s * 0.55f, s * 0.75f), new(s * 0.2f, s * 0.2f, s * 0.6f));
                for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2)
                    Add(box, new(i * s * 0.15f, s * 0.15f, j * s * 0.35f), new(s * 0.1f, s * 0.3f, s * 0.1f));
                break;
            case "Boar": // massig, tief
                Add(box, new(0, s * 0.45f, 0), new(s * 0.7f, s * 0.6f, s * 1.1f));
                Add(box, new(0, s * 0.45f, -s * 0.7f), new(s * 0.45f, s * 0.45f, s * 0.4f));
                for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2)
                    Add(box, new(i * s * 0.22f, s * 0.08f, j * s * 0.35f), new(s * 0.15f, s * 0.2f, s * 0.15f));
                break;
            case "Mouse": // kleiner Tropfen mit dünnem Schwanz
                Add(ball, new(0, s * 0.35f, 0), new(s * 0.6f, s * 0.55f, s));
                Add(ball, new(0, s * 0.45f, -s * 0.5f), new(s * 0.4f, s * 0.4f, s * 0.45f));
                Add(box, new(0, s * 0.2f, s * 0.8f), new(s * 0.06f, s * 0.06f, s * 0.7f));
                break;
            case "Squirrel": // aufrecht, buschiger Schwanz nach oben gebogen
                Add(ball, new(0, s * 0.5f, 0), new(s * 0.5f, s * 0.75f, s * 0.6f));
                Add(ball, new(0, s * 1.0f, -s * 0.15f), new(s * 0.4f, s * 0.38f, s * 0.42f));
                Add(ball, new(0, s * 0.9f, s * 0.45f), new(s * 0.45f, s * 1.2f, s * 0.4f));
                break;
            case "Bird": // Ente: flacher Rumpf, Kopf auf kurzem Hals, Schnabel
                Add(ball, new(0, s * 0.3f, 0), new(s * 0.6f, s * 0.45f, s * 1.0f));
                Add(ball, new(0, s * 0.7f, -s * 0.4f), new(s * 0.32f, s * 0.32f, s * 0.36f));
                Add(box, new(0, s * 0.66f, -s * 0.66f), new(s * 0.14f, s * 0.07f, s * 0.24f));
                Add(box, new(0, s * 0.38f, s * 0.5f), new(s * 0.28f, s * 0.08f, s * 0.2f));
                break;
            case "Owl": // aufrechter Körper, runder Kopf mit Federohren
                Add(ball, new(0, s * 0.45f, 0), new(s * 0.6f, s * 0.9f, s * 0.55f));
                Add(ball, new(0, s * 1.05f, 0), new(s * 0.55f, s * 0.48f, s * 0.5f));
                Add(box, new(-s * 0.16f, s * 1.3f, 0), new(s * 0.08f, s * 0.16f, s * 0.08f));
                Add(box, new(s * 0.16f, s * 1.3f, 0), new(s * 0.08f, s * 0.16f, s * 0.08f));
                break;
            case "Otter": // lang und flach, runder Kopf, kräftiger spitzer Schwanz (ADR 0015)
                Add(ball, new(0, s * 0.25f, 0), new(s * 0.38f, s * 0.32f, s * 1.2f));
                Add(ball, new(0, s * 0.35f, -s * 0.66f), new(s * 0.3f, s * 0.26f, s * 0.32f));
                Add(box, new(0, s * 0.18f, s * 0.85f), new(s * 0.12f, s * 0.1f, s * 0.6f));
                for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2)
                    Add(box, new(i * s * 0.16f, s * 0.06f, j * s * 0.35f), new(s * 0.09f, s * 0.12f, s * 0.1f));
                break;
            case "Badger": // breit und tief, keilförmiger Kopf
                Add(box, new(0, s * 0.32f, 0), new(s * 0.65f, s * 0.42f, s * 1.0f));
                Add(box, new(0, s * 0.3f, -s * 0.62f), new(s * 0.36f, s * 0.28f, s * 0.38f));
                for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2)
                    Add(box, new(i * s * 0.24f, s * 0.06f, j * s * 0.32f), new(s * 0.13f, s * 0.14f, s * 0.13f));
                break;
            default: // "Deer", "Wolf": Körper auf langen Beinen, Hals und Kopf
                bool wolf = shape == "Wolf";
                float leg = wolf ? 0.45f : 0.65f;
                Add(box, new(0, s * (leg + 0.2f), 0), new(s * 0.4f, s * 0.4f, s * 1.0f));
                Add(box, new(0, s * (leg + 0.45f), -s * 0.5f), new(s * 0.22f, s * 0.45f, s * 0.22f));
                Add(box, new(0, s * (leg + 0.65f), -s * 0.65f), new(s * 0.28f, s * 0.25f, s * 0.4f));
                if (wolf) Add(box, new(0, s * (leg + 0.15f), s * 0.6f), new(s * 0.15f, s * 0.15f, s * 0.45f));
                for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2)
                    Add(box, new(i * s * 0.14f, s * leg * 0.5f, j * s * 0.38f), new(s * 0.09f, s * leg, s * 0.09f));
                break;
        }
        st.GenerateNormals();
        return st.Commit();
    }
}
