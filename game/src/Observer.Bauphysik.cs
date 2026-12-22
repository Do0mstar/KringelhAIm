using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;

namespace Kringelheim.Game;

/// <summary>
/// Versuch „Bauen mit Physik“ (Adrian, 22.12.2026): Für die Feuerstelle liegen Steine und Stöcke bereit; man greift sie mit
/// der Maus, zieht sie herüber und lässt sie fallen, eine kleine Physik lässt sie liegen bleiben, rollen oder kippen.
/// Nur Darstellung und Gefühl: Die Simulation kennt den Versuch nicht. Die Physik rechnet in Metern in einem eigenen Bereich
/// weit unter der Welt (1 Einheit der Anzeige = 3 m) und läuft in Echtzeit, unabhängig von Spieltempo und Pause.
/// </summary>
public partial class Observer
{
    /// <summary>Lage des Physikraums: weit unter der sichtbaren Welt, in Metern.</summary>
    private static readonly Vector3 PhysOrigin = new(0, -600f, 0);
    private const float Meters = 3f;          // Meter je Einheit der Anzeige
    private const float WorkRadius = 1.5f;    // Innenradius der Arbeitsfläche (m): das Feld
    private const float PadTop = 0.06f;       // Vorratsbrett etwas über dem Boden, damit es nicht mit dem Gelände flimmert

    private sealed class Piece
    {
        public RigidBody3D Body = null!;
        public Node3D View = null!;
        public StandardMaterial3D Mat = null!;
        public StandardMaterial3D Line = null!;
        public Vector3[] Points = Array.Empty<Vector3>();
        public bool IsStick;
        public Transform3D Slot;
        public Transform3D Prev, Curr;
        public double OffSince = -1;
        public float LastSpeed;
        public double ReleasedAt = -1;
        // Stöcke (Schlafplatz-Versuch): Maße und Steckung im Boden
        public float Length, Radius;
        public bool IsFork;
        public bool Stuck;          // steckt im Boden
        public float Depth;         // so tief (m)
        public Vector3 Hole;        // Loch im Physikraum
        public Vector3 Axis0;       // Richtung, die der Boden hält (vom Loch nach oben)
        public int BuriedSign;      // welches Schaftende im Boden steckt (−1 oder +1 entlang x)
        public Node3D? HoleMark;
        public bool FloorPending;   // nach dem Herausziehen: Bodenberührung erst, wenn nichts mehr im Boden steckt
        public double StillSince = -1;
        public bool SeeThrough;
    }

    private Node3D? _bp;            // Physik (Körper) unter PhysOrigin
    private Node3D? _bpView;        // Darstellung, skaliert 1/3, am Feld
    private readonly List<Piece> _pieces = new();
    private int _bpField = -1;
    private Vector3 _bpWorld;       // Feldmitte in der Welt (Anzeige)
    private Piece? _held, _hovered;
    private MeshInstance3D _landing = null!;
    private PanelContainer _bpPanel = null!;
    private RichTextLabel _bpText = null!;
    private Button _bpLight = null!, _bpReset = null!, _bpBack = null!;
    private bool _bpLit;
    private (float, float, float)? _cutWas; // Schnitt vor dem Schlafplatz-Versuch
    private FireView? _bpFire;
    private string _bpShown = "";
    private double _bpGoalAt;
    private (bool Ring, int Stones, float Gap, int Sticks, bool Still) _bpGoal;

    /// <summary>Läuft der Versuch gerade?</summary>
    public bool BauPhysikAktiv => _bp != null;

    private void CreateBauPhysik(CanvasLayer layer)
    {
        _bpPanel = MakePanel();
        _bpPanel.CustomMinimumSize = new Vector2(380, 0);
        _bpPanel.Visible = false;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        var title = _bpTitle = new Label { Text = "Feuerstelle legen" };
        title.AddThemeFontSizeOverride("font_size", 20);
        _bpText = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(350, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _bpText.AddThemeFontSizeOverride("normal_font_size", 16);
        _bpLight = new Button { Text = "Anzünden", FocusMode = Control.FocusModeEnum.None, Visible = false };
        _bpLight.Pressed += () => { _bpLit = true; _bpShown = ""; };
        _bpReset = new Button { Text = "Neu anfangen", FocusMode = Control.FocusModeEnum.None };
        _bpReset.Pressed += ResetPieces;
        _bpBack = new Button { Text = "Zurück", FocusMode = Control.FocusModeEnum.None };
        _bpBack.Pressed += StopBauPhysik;
        box.AddChild(title);
        box.AddChild(_bpText);
        box.AddChild(_bpLight);
        CreateGriffUi(box);
        box.AddChild(_bpReset);
        box.AddChild(_bpBack);
        _bpPanel.AddChild(box);
        layer.AddChild(_bpPanel);
    }

    /// <summary>Startet den Versuch auf einem Feld: Kamera nah heran, Arbeitsfläche, Vorrat an Steinen und Stöcken.</summary>
    private void StartBauPhysik(int field, BauArt art = BauArt.Feuerstelle)
    {
        StopBauPhysik();
        _bpArt = art;
        bool haus = art == BauArt.Schlafplatz;
        var w = _host.Sim.World;
        var t = w.Terrain;
        _bpField = field;
        _bpWorld = HexMetrics.Center(t, field, t.Layers[field]) + _terrain.Position;
        _selected = null;
        _follow = false;
        _rig.MinSize = 1.5f;
        _rig.Position = _bpWorld;
        _cam.Size = haus ? 2.0f : 2.4f;
        Tool.Waehle(Werkzeug.Beobachten);
        Engine.PhysicsTicksPerSecond = 120;

        _bp = new Node3D { Name = "Bauphysik", Position = PhysOrigin, ProcessMode = ProcessModeEnum.Always };
        _bpView = new Node3D { Name = "BauphysikAnsicht", Position = _bpWorld, Scale = Vector3.One / Meters };
        GetNode<Node3D>("../Presentation").AddChild(_bpView);
        AddChild(_bp);

        // Vorrat links neben dem Feld (vom Bildschirm aus), quer zur Blickrichtung
        var right = _cam.GlobalBasis.X with { Y = 0 };
        right = right.Normalized();
        var fwd = new Vector3(-right.Z, 0, right.X);
        var padCenter = -right * (WorkRadius + (haus ? 1.85f : 1.35f));
        var padBasis = new Basis(right, Vector3.Up, fwd).Orthonormalized(); // rechtshändig: X × Y = Z
        var padSize = haus ? new Vector3(3.2f, 0.3f, 2.9f) : new Vector3(2.0f, 0.3f, 2.9f);
        // Schlafplatz: mehr Teile, das Brett ist breiter; die Sicht rückt so, dass Brett und Feld rechts neben der Tafel liegen
        if (haus) _rig.Position = _bpWorld - right * (2.1f / Meters);
        // Bäume und Büsche über Brett und Feld ausblenden: Schnitt größer und tiefer (zurück beim Beenden)
        if (haus && GetNodeOrNull<Views.Cutaway>("../Presentation/Cutaway") is { } cut)
        {
            _cutWas = (cut.Radius, cut.Widen, cut.EyeLayers);
            (cut.Radius, cut.Widen, cut.EyeLayers) = (0.5f, 1.8f, 0f);
        }

        // Böden: Feld (Sechseck-Prisma) und Vorratsbrett
        // Boden auf eigener Ebene, ohne eigene Maske: steckende Stöcke lassen ihn per Maske aus
        var floor = new StaticBody3D { PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.9f, Bounce = 0f }, CollisionLayer = FloorLayer, CollisionMask = 0 };
        var hex = HexCorners(WorkRadius);
        var prism = hex.Select(p => p with { Y = 0 }).Concat(hex.Select(p => p with { Y = -0.4f })).ToArray();
        floor.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = prism } });
        floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = padSize }, Transform = new Transform3D(padBasis, padCenter + new Vector3(0, PadTop - padSize.Y / 2f, 0)) });
        // Gelände rundherum etwas tiefer: Weggeschleudertes rollt dort aus
        floor.AddChild(new CollisionShape3D { Shape = new WorldBoundaryShape3D { Plane = new Plane(Vector3.Up, -0.05f) } });
        _bp.AddChild(floor);

        DrawBauFlaeche(hex, padBasis, padCenter, padSize, haus ? WorkRadius + 4.1f : WorkRadius + 2.9f);

        // Teile: 8 Steine, 6 Stöcke, auf dem Brett in zwei Reihen
        var rng = new Random(7);
        var stoneColors = new[] { "#77736a", "#6b675e", "#827c70", "#625c53" };
        if (haus) LayOutSchlafplatz(padBasis, padCenter, rng, stoneColors);
        else for (int i = 0; i < 14; i++)
        {
            bool stick = i >= 8;
            int row = stick ? i - 8 : i % 4;
            float x = stick ? 0.52f : i < 4 ? -0.65f : -0.15f;
            float z = stick ? -1.15f + row * 0.46f : -1.05f + row * 0.7f;
            var slotPos = padCenter + padBasis * new Vector3(x, PadTop + (stick ? 0.05f : 0.12f), z);
            var slotBasis = padBasis; // Stöcke liegen quer über dem Brett, nebeneinander
            var piece = stick ? MakeStick(rng) : MakeStone(rng, new Color(stoneColors[i % stoneColors.Length]));
            piece.Slot = new Transform3D(slotBasis, slotPos);
            _bp.AddChild(piece.Body);
            _bpView.AddChild(piece.View);
            _pieces.Add(piece);
        }
        ResetPieces();

        // Landemarke: dunkler Fleck, wo das gehaltene Teil landen würde
        _landing = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.01f, RadialSegments = 20 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.05f, 0.03f, 0.02f, 0.45f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
            Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _bpView.AddChild(_landing);
        CreateGriffAnzeige();
        _bpLit = false;
        _bpShown = "";
        _bpTitle.Text = haus ? "Schlafplatz: Gerüst bauen" : "Feuerstelle legen";
        _bpPanel.Visible = true;
    }

    private void StopBauPhysik()
    {
        if (_bp == null) return;
        _bp.QueueFree();
        _bpView?.QueueFree();
        _bp = null;
        _bpView = null;
        _bpFire = null;
        _pieces.Clear();
        _held = _hovered = null;
        _bpField = -1;
        _bpPanel.Visible = false;
        _rig.MinSize = _normalMinSize;
        if (_cam.Size < _normalMinSize) _cam.Size = _normalMinSize;
        CameraRig.WheelLocked = false;
        Engine.PhysicsTicksPerSecond = 60;
        if (_cutWas is { } was && GetNodeOrNull<Views.Cutaway>("../Presentation/Cutaway") is { } cut) (cut.Radius, cut.Widen, cut.EyeLayers) = was;
        _cutWas = null;
    }

    /// <summary>Arbeitsfläche ohne Raster: ruhige helle Fläche mit dunklem Rand, Vorratsbrett, abgedunkelte Umgebung, Arbeitslicht.</summary>
    private void DrawBauFlaeche(Vector3[] hex, Basis padBasis, Vector3 padCenter, Vector3 padSize, float clear)
    {
        var view = _bpView!;
        var area = new ImmediateMesh();
        area.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        for (int n = 0; n < 6; n++)
        {
            area.SurfaceAddVertex(new Vector3(0, 0.01f, 0));
            area.SurfaceAddVertex(hex[(n + 1) % 6] with { Y = 0.01f });
            area.SurfaceAddVertex(hex[n] with { Y = 0.01f });
        }
        area.SurfaceEnd();
        view.AddChild(new MeshInstance3D { Mesh = area, MaterialOverride = Unshaded(new Color(0.86f, 0.8f, 0.66f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var rim = new ImmediateMesh();
        rim.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        for (int n = 0; n < 6; n++) Strip(rim, hex[n] with { Y = 0.015f }, hex[(n + 1) % 6] with { Y = 0.015f }, 0.025f);
        rim.SurfaceEnd();
        view.AddChild(new MeshInstance3D { Mesh = rim, MaterialOverride = Unshaded(new Color(0.3f, 0.24f, 0.18f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // Mitte dezent markieren: hier kommt das Feuer hin
        if (_bpArt == BauArt.Feuerstelle) view.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.5f, OuterRadius = 0.53f, Rings = 24, RingSegments = 3 },
            MaterialOverride = Unshaded(new Color(0.72f, 0.6f, 0.45f)), Position = new Vector3(0, 0.012f, 0), Scale = new Vector3(1, 0.05f, 1),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        // Vorratsbrett
        view.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = padSize }, Transform = new Transform3D(padBasis, padCenter + new Vector3(0, PadTop - padSize.Y / 2f, 0)),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.4f, 0.26f), Roughness = 1f },
        });
        // Umgebung abdunkeln
        var dim = new ImmediateMesh();
        dim.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        var outer = HexCorners(27f);
        var inner = HexCorners(clear); // Feld und Vorratsbrett bleiben hell
        for (int n = 0; n < 6; n++)
        {
            int m = (n + 1) % 6;
            var (i0, i1, o0, o1) = (inner[n] with { Y = 0.25f }, inner[m] with { Y = 0.25f }, outer[n] with { Y = 0.25f }, outer[m] with { Y = 0.25f });
            dim.SurfaceAddVertex(i0); dim.SurfaceAddVertex(o1); dim.SurfaceAddVertex(o0);
            dim.SurfaceAddVertex(i0); dim.SurfaceAddVertex(i1); dim.SurfaceAddVertex(o1);
        }
        dim.SurfaceEnd();
        var dimMat = Unshaded(new Color(0.05f, 0.04f, 0.06f, 0.5f));
        view.AddChild(new MeshInstance3D { Mesh = dim, MaterialOverride = dimMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        view.AddChild(new OmniLight3D
        {
            Name = "Arbeitslicht", Position = new Vector3(0, 4f, 0), OmniRange = 8f, LightEnergy = 0f, OmniAttenuation = 0.9f,
            LightColor = new Color(1f, 0.96f, 0.88f), ShadowEnabled = false,
        });
    }

    private Piece MakeStone(Random rng, Color color)
    {
        float l = 0.34f + 0.14f * (float)rng.NextDouble();
        float b = 0.26f + 0.08f * (float)rng.NextDouble();
        float h = 0.16f + 0.06f * (float)rng.NextDouble();
        var (points, mesh) = BauTeile.Stone(l, h, b, rng, color);
        float mass = l * b * h * 2600f;
        var body = new RigidBody3D
        {
            Mass = mass, ContinuousCd = true, ContactMonitor = true, MaxContactsReported = 4, CanSleep = true,
            LinearDamp = 0.3f, AngularDamp = 1.2f,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.7f, Bounce = 0.05f },
        };
        body.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = points } });
        var mat = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.95f };
        return Finish(body, mesh, mat, points, false);
    }

    /// <summary>Brennholz: kurzer, leichter Stock (trocken), sechskantig: rollt ein Stück und bleibt liegen.</summary>
    private Piece MakeStick(Random rng)
    {
        float len = 0.55f + 0.25f * (float)rng.NextDouble();
        return MakeRod(len, 0.045f, len * 0.8f, Array.Empty<(Vector3, Vector3, float)>(), new Color(0.42f, 0.27f, 0.14f));
    }

    private Piece Finish(RigidBody3D body, Mesh mesh, StandardMaterial3D mat, Vector3[] points, bool stick, Mesh? outline = null)
    {
        body.CollisionLayer = PieceLayer;
        body.CollisionMask = FloorLayer | PieceLayer;
        var view = new Node3D();
        var line = FormView.OutlineMaterial(new Color(0.1f, 0.08f, 0.06f));
        view.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat });
        view.AddChild(new MeshInstance3D { Mesh = outline ?? mesh, MaterialOverride = line, Scale = outline != null ? Vector3.One : new Vector3(1.07f, 1.1f, 1.07f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var piece = new Piece { Body = body, View = view, Mat = mat, Line = line, Points = points, IsStick = stick };
        body.BodyEntered += _ => OnImpact(piece);
        return piece;
    }

    /// <summary>„Neu anfangen“: alle Teile zurück auf das Brett, das Feuer aus.</summary>
    private void ResetPieces()
    {
        foreach (var p in _pieces) PutBack(p);
        _held = null;
        _bpLit = false;
        _bpShown = "";
    }

    private void PutBack(Piece p)
    {
        Unstick(p, false);
        p.FloorPending = false;
        p.Body.CollisionMask = FloorLayer | PieceLayer;
        p.Body.Transform = p.Slot;
        p.Body.LinearVelocity = Vector3.Zero;
        p.Body.AngularVelocity = Vector3.Zero;
        p.Body.GravityScale = 1f;
        p.Body.Sleeping = false;
        p.Prev = p.Curr = p.Slot;
        p.OffSince = -1;
    }

    // ---------------- Maus ----------------

    /// <summary>Mausstrahl im Physikraum (Meter).</summary>
    private (Vector3 From, Vector3 Dir) PhysRay(Vector2 screen)
    {
        var o = (_cam.ProjectRayOrigin(screen) - _bpWorld) * Meters + PhysOrigin;
        return (o, _cam.ProjectRayNormal(screen));
    }

    private Godot.Collections.Dictionary Cast(Vector3 from, Vector3 to, Rid? exclude = null)
    {
        var q = PhysicsRayQueryParameters3D.Create(from, to);
        if (exclude is { } rid) q.Exclude = new Godot.Collections.Array<Rid> { rid };
        return _cam.GetWorld3D().DirectSpaceState.IntersectRay(q);
    }

    private Piece? PieceUnder(Vector2 screen)
    {
        var (o, d) = PhysRay(screen);
        var hit = Cast(o, o + d * 400f);
        if (hit.Count == 0) return null;
        var col = hit["collider"].AsGodotObject();
        return _pieces.FirstOrDefault(p => p.Body == col);
    }


    public override void _PhysicsProcess(double delta)
    {
        if (_bp == null) return;
        float dt = (float)delta;
        var mouse = _scriptMouse ?? GetViewport().GetMousePosition();
        foreach (var p in _pieces) { p.Prev = p.Curr; p.Curr = p.Body.GlobalTransform; }

        // Überfahren: Teil unter der Maus leuchtet
        _hovered = _held ?? (_scriptMouse == null && GetViewport().GuiGetHoveredControl() != null ? null : PieceUnder(mouse));

        if (_held != null) DriveHeld(dt);
        ProcessSockets(dt);
        SettleAll();
        UpdateSeeThrough();

        // Was über den Rand fällt, kommt nach kurzer Zeit zurück aufs Brett
        foreach (var p in _pieces)
        {
            if (p == _held) continue;
            var lp = p.Body.GlobalPosition - PhysOrigin;
            // Weggeflogenes erst fliegen und ausrollen lassen, dann zurück; was ins Bodenlose fällt, sofort
            if (lp.Y < -8f) { PutBack(p); continue; }
            if (p.Stuck) continue;
            bool off = lp.Y < -0.6f || new Vector2(lp.X, lp.Z).Length() > (_bpArt == BauArt.Schlafplatz ? 6.2f : 4.6f);
            bool resting = p.Body.LinearVelocity.Length() < 0.1f;
            if (!off || !resting) { p.OffSince = -1; continue; }
            if (p.OffSince < 0) p.OffSince = Now;
            else if (Now - p.OffSince > 1.0) PutBack(p);
        }
        foreach (var p in _pieces) p.LastSpeed = p.Body.LinearVelocity.Length();

        if (Now >= _bpGoalAt) { _bpGoalAt = Now + 0.2; _bpGoal = EvaluateGoal(); }
    }

    /// <summary>Ziel großzügig werten: Steine rings um die Mitte, Stöcke in der Mitte, alles still.</summary>
    private (bool Ring, int Stones, float Gap, int Sticks, bool Still) EvaluateGoal()
    {
        var angles = new List<float>();
        int sticks = 0;
        bool still = true;
        foreach (var p in _pieces)
        {
            var lp = p.Body.GlobalPosition - PhysOrigin;
            float r = new Vector2(lp.X, lp.Z).Length();
            bool onField = r < WorkRadius + 0.1f && lp.Y > -0.3f;
            if (!onField) continue;
            if (p == _held || p.Body.LinearVelocity.Length() > 0.05f || p.Body.AngularVelocity.Length() > 0.2f) still = false;
            if (!p.IsStick && r > 0.35f && r < 1.3f) angles.Add(Mathf.Atan2(lp.Z, lp.X));
            if (p.IsStick && r < 0.45f) sticks++;
        }
        angles.Sort();
        float gap = 360f;
        if (angles.Count >= 2)
        {
            gap = 0f;
            for (int i = 0; i < angles.Count; i++)
            {
                float a = angles[i], b = i + 1 < angles.Count ? angles[i + 1] : angles[0] + Mathf.Tau;
                gap = Mathf.Max(gap, Mathf.RadToDeg(b - a));
            }
        }
        return (angles.Count >= 5 && gap <= 140f, angles.Count, gap, sticks, still);
    }

    private void OnImpact(Piece p)
    {
        if (p.LastSpeed < 0.9f || _bpView == null) return;
        // kurzer Staub, wo das Teil aufschlägt
        var lp = p.Body.GlobalPosition - PhysOrigin;
        var dust = new CpuParticles3D
        {
            OneShot = true, Emitting = true, Amount = 12, Lifetime = 0.5f, Explosiveness = 0.9f,
            Mesh = new SphereMesh { Radius = 0.03f, Height = 0.06f, RadialSegments = 4, Rings = 2 },
            Direction = Vector3.Up, Spread = 80f, InitialVelocityMin = 0.4f, InitialVelocityMax = 0.9f, Gravity = new Vector3(0, -1.5f, 0),
            ScaleAmountMin = 0.6f, ScaleAmountMax = 1.4f, Position = lp with { Y = Mathf.Max(0.02f, lp.Y - 0.08f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.68f, 0.55f, 0.7f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        };
        _bpView.AddChild(dust);
        GetTree().CreateTimer(1.0).Timeout += dust.QueueFree;
    }

    // ---------------- Darstellung je Bild ----------------

    private void ProcessBauPhysik()
    {
        RunBauPhysikScript();
        if (_bp == null || _bpView == null) return;
        float f = (float)Engine.GetPhysicsInterpolationFraction();
        foreach (var p in _pieces)
        {
            var tr = p.Prev.InterpolateWith(p.Curr, f);
            p.View.Transform = new Transform3D(tr.Basis, tr.Origin - PhysOrigin);
            ApplySeeThrough(p);
            var c = p == _held ? new Color(1f, 0.6f, 0.15f) : p == _hovered ? new Color(1f, 0.9f, 0.3f) : new Color(0.1f, 0.08f, 0.06f);
            if (p.Line.AlbedoColor != c) p.Line.AlbedoColor = c;
        }

        UpdateGriffAnzeige();


        // Arbeitslicht nur, wenn es dunkel ist
        if (_bpView.GetNodeOrNull<OmniLight3D>("Arbeitslicht") is { } lamp)
        {
            var w = _host.Sim.World;
            float hour = w.Calendar.TimeOfDay(w.Tick) * 24f;
            float day = Mathf.Clamp(Mathf.Sin((hour - 6f) / 12f * Mathf.Pi) * 2.5f, 0f, 1f);
            lamp.LightEnergy = 1.2f * (1f - day);
        }

        // Feuer als Belohnung: Flamme und Licht genau an der Mitte, oben auf den Stöcken (nur Schau)
        if (_bpLit)
        {
            _bpFire ??= new FireView(_bpView);
            float top = _pieces.Where(p => p.IsStick).Select(p => p.Body.GlobalPosition - PhysOrigin)
                .Where(lp => new Vector2(lp.X, lp.Z).Length() < 0.5f).Select(lp => lp.Y).DefaultIfEmpty(0f).Max();
            _bpFire.Show(new Vector3(0, top + 0.02f, 0) / 1f, true, 1f, (float)Now);
            _bpFire.ScaleTo(1.3f); // im Meter-Maßstab: Flamme etwa so hoch wie die Steine breit
        }
        else _bpFire?.Hide();

        if (_bpArt == BauArt.Schlafplatz)
        {
            string hs = SchlafplatzText();
            if (hs != _bpShown)
            {
                _bpShown = hs;
                _bpText.Text = hs;
                _bpLight.Visible = false;
                _bpPanel.Size = _bpPanel.GetCombinedMinimumSize();
            }
            _bpPanel.Position = new Vector2(12, BelowTopBar());
            return;
        }

        // Ziel-Anzeige links
        var g = _bpGoal;
        bool done = g.Ring && g.Sticks >= 3 && g.Still;
        string Mark(bool ok) => ok ? "[color=#8ef09a]✓[/color]" : "[color=#ff8f80]✗[/color]";
        string text = $"{Mark(g.Ring)}  Steine rings um die Mitte: {g.Stones} (mindestens 5" + (g.Stones >= 2 ? $", größte Lücke {g.Gap:0}°)" : ")")
            + $"\n{Mark(g.Sticks >= 3)}  Stöcke in der Mitte: {g.Sticks} (mindestens 3)"
            + $"\n{Mark(g.Still)}  Alles liegt still"
            + (_bpLit ? "\n[color=#ffd27a]Das Feuer brennt.[/color] (nur Schau: die Förmlinge wissen davon noch nichts)" : done ? "\nFertig – jetzt anzünden!" : "\nLinke Maustaste halten: greifen · Rad: heben/senken · Umschalt+Rad: drehen · Strg+Rad: kippen");
        if (text != _bpShown)
        {
            _bpShown = text;
            _bpText.Text = text;
            _bpLight.Visible = done && !_bpLit;
            _bpPanel.Size = _bpPanel.GetCombinedMinimumSize();
        }
        _bpPanel.Position = new Vector2(12, BelowTopBar());
    }
}
