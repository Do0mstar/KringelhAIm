using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;

namespace Kringelheim.Game;

/// <summary>
/// Bauen mit Physik (Adrian, 22.12.2026): Teile aus dem Baukasten greift man mit der Maus, zieht sie herüber und lässt sie
/// fallen, eine kleine Physik lässt sie liegen bleiben, rollen oder kippen. Was dabei entsteht, erkennt das Spiel (ADR 0026,
/// Observer.Bauphysik.Erkennen.cs); „Fertig“ übergibt die Endlage an die Simulation (Observer.Gebautes.cs). Die Physik
/// rechnet in Metern in einem eigenen Bereich weit unter der Welt (1 Einheit der Anzeige = 3 m) und läuft in Echtzeit,
/// unabhängig von Spieltempo und Pause.
/// </summary>
public partial class Observer
{
    /// <summary>Lage des Physikraums: weit unter der sichtbaren Welt, in Metern. Jeder Bau hat seinen eigenen Platz dort.</summary>
    private Vector3 PhysOrigin = PhysRaum(0);
    private const float Meters = 3f;          // Meter je Einheit der Anzeige
    private const float WorkRadius = 1.5f;    // Innenradius der Arbeitsfläche (m): das Feld

    private sealed class Piece
    {
        public int Id;              // fest, auch als Teil in der Simulation
        public RigidBody3D Body = null!;
        public Node3D View = null!;
        public StandardMaterial3D Mat = null!;
        public StandardMaterial3D Line = null!;
        public Vector3[] Points = Array.Empty<Vector3>();
        public bool IsStick;
        public bool IsLeaves;       // Blätterbündel: leicht, weich, hoher Luftwiderstand
        public Transform3D Prev, Curr;
        public double OffSince = -1;
        public float LastSpeed;
        public double ReleasedAt = -1;
        // Stöcke (Schlafplatz-Versuch): Maße und Steckung im Boden
        public float Length, Radius;
        public bool IsFork;         // Ast: an +x eine Gabel; eingraben lässt sich jedes Ende
        public Vector3 Crotch;      // Kerbe der Gabel (lokal)
        public Vector3 Com;         // Schwerpunkt (lokal), für Stöcke aus ihren Stücken
        public bool Stuck;          // steckt im Boden
        public float Depth;         // so tief (m)
        public Vector3 Hole;        // Loch im Physikraum
        public Vector3 Axis0;       // Richtung, die der Boden hält (vom Loch nach oben)
        public int BuriedSign;      // welches Schaftende im Boden steckt (−1 oder +1 entlang x)
        public Node3D? HoleMark;
        public bool FloorPending;   // nach dem Herausziehen: Bodenberührung erst, wenn nichts mehr im Boden steckt
        public double StillSince = -1;
        public bool SeeThrough;
        public List<(Vector3 From, Vector3 To, float R)> Segs = new(); // Stücke des Stocks (lokal), fürs Binden
        public Chain? Chain;        // biegsamer Ast: Glieder (sonst null, starr)
        public string Kind = "";   // Teilart aus dem Baukasten ("ast", "stock" …), für die Reihe
        public bool IsLump;         // Lehmklumpen oder -brocken
        public Clay? Clay;          // gestrichene Lehmfläche (Observer.Bauphysik.Lehm.cs)
        public Thatch? Thatch;      // Dachfläche oder Bett aus Blätterbündeln (Observer.Bauphysik.Dach.cs)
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
    private Button _bpReset = null!, _bpBack = null!;
    private int _pieceId;
    private (float, float, float)? _cutWas; // Schnitt vor dem Baumodus
    private string _bpShown = "";
    private int? _ticksBeforeBuild; // Physiktempo vor dem Baumodus; PhysikticksZurueck stellt es wieder her

    /// <summary>Läuft der Versuch gerade?</summary>
    public bool BauPhysikAktiv => _bp != null;

    private void CreateBauPhysik(CanvasLayer layer)
    {
        _bpPanel = MakePanel();
        _bpPanel.CustomMinimumSize = new Vector2(350, 0);
        _bpPanel.Visible = false;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        var title = new Label { Text = "Bauen" };
        title.AddThemeFontSizeOverride("font_size", 20);
        _bpText = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(330, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _bpText.AddThemeFontSizeOverride("normal_font_size", 16);
        _bpReset = new Button { Text = "Alles wegräumen", FocusMode = Control.FocusModeEnum.None };
        _bpReset.Pressed += ResetPieces;
        _bpBack = new Button { Text = "Fertig", FocusMode = Control.FocusModeEnum.None, TooltipText = "Lässt alles so stehen; die Förmlinge dürfen es benutzen. Mit Bauen auf das Feld klicken baut weiter." };
        _bpBack.Pressed += FinishBauPhysik;
        box.AddChild(title);
        box.AddChild(_bpText);
        _bpPanel.AddChild(box);
        layer.AddChild(_bpPanel);
        CreateKitUi(box);
        CreateGriffUi(box);
        CreateWetterUi(box);
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        _bpReset.SizeFlagsHorizontal = _bpBack.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        buttons.AddChild(_bpReset);
        buttons.AddChild(_bpBack);
        box.AddChild(buttons);
    }

    /// <summary>Baumodus auf einem Feld: Kamera nah heran, Arbeitsfläche, Baukasten links. Steht dort schon etwas, geht es damit weiter.</summary>
    private void StartBauPhysik(int field)
    {
        StopBauPhysik();
        var stand = StandAt(field);
        if (stand != null) field = stand.Field;
        var w = _host.Sim.World;
        var t = w.Terrain;
        _bpField = field;
        _bpWorld = HexMetrics.Center(t, field, t.Layers[field]) + _terrain.Position;
        _selected = null;
        _follow = false;
        _rig.MinSize = 1.5f;
        _cam.Size = Kasten.View;
        Tool.Waehle(Werkzeug.Beobachten);
        _ticksBeforeBuild ??= Engine.PhysicsTicksPerSecond; // vorheriges Tempo merken, statt beim Verlassen fest 60 zu setzen
        Engine.PhysicsTicksPerSecond = 120;

        PhysOrigin = stand?.Phys ?? PhysRaum(_physSlot++);
        _bp = stand?.Bodies ?? new Node3D { Name = "Bauphysik", Position = PhysOrigin, ProcessMode = ProcessModeEnum.Always };
        _bpView = new Node3D { Name = "BauphysikAnsicht", Position = _bpWorld, Scale = Vector3.One / Meters };
        GetNode<Node3D>("../Presentation").AddChild(_bpView);
        if (stand == null) AddChild(_bp);

        // Baufläche groß und etwas rechts der Mitte: links liegt die Tafel mit dem Baukasten
        var right = Flat(_cam.GlobalBasis.X).Normalized();
        _rig.Position = _bpWorld - right * (Kasten.ViewShift * _cam.Size) + Vector3.Up * (Kasten.ViewLift / Meters);
        // Bäume und Büsche über dem Feld ausblenden: Schnitt größer und tiefer (zurück beim Beenden)
        if (GetNodeOrNull<Views.Cutaway>("../Presentation/Cutaway") is { } cut)
        {
            _cutWas = (cut.Radius, cut.Widen, cut.EyeLayers);
            (cut.Radius, cut.Widen, cut.EyeLayers) = (0.5f, 1.8f, 0f);
        }

        // Boden: Feld (Sechseck-Prisma), auf eigener Ebene ohne eigene Maske (steckende Stöcke lassen ihn per Maske aus)
        var floor = new StaticBody3D { PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.9f, Bounce = 0f }, CollisionLayer = FloorLayer, CollisionMask = 0 };
        // Gelände rundherum etwas tiefer: Weggeschleudertes rollt dort aus und verschwindet
        _floorEdge = new CollisionShape3D { Shape = new WorldBoundaryShape3D { Plane = new Plane(Vector3.Up, 0f) }, Position = new Vector3(0, FloorLift, 0) };
        floor.AddChild(_floorEdge);
        _bp.AddChild(floor);
        _floor = floor; // je Feld der Baufläche ein Prisma (AddField)

        DrawBauFlaeche();
        StartArea();
        BuildKit();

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
        CreateBindAnzeige();
        _bpShown = "";
        _finishAt = -1;
        StartSpots();
        if (stand != null) Resume(stand);
        _bpPanel.Visible = true;
    }

    /// <summary>Baumodus beenden: Was liegt und steht, bleibt in der Welt (<see cref="Keep"/>).</summary>
    private void StopBauPhysik()
    {
        PhysikticksZurueck(); // auch ohne laufendem Versuch: ein abgebrochener Start stellt das Tempo wieder her
        if (_bp == null) return;
        ReleasePiece();
        PutBrushAway();
        _dig = null;
        _finishAt = -1;
        Keep();
        _bpView?.QueueFree();
        _bp = null;
        _bpView = null;
        _pieces.Clear();
        _lashings.Clear();
        _lashHover = null;
        CancelRow();
        _rowQueue.Clear();
        _lastRow.Clear();
        StopRain();
        StopWind();
        StopWater();
        _floorEdge = null;
        StopSpots();
        _bpFields.Clear();
        _fieldAt.Clear();
        _fieldShapes.Clear();
        _floor = null;
        _areaView = null;
        _areaHex = null;
        _areaLabel = null;
        _areaHover = null;
        ClearKit();
        _held = _hovered = null;
        _bpField = -1;
        _bpPanel.Visible = false;
        _rig.MinSize = _normalMinSize;
        if (_cam.Size < _normalMinSize) _cam.Size = _normalMinSize;
        CameraRig.WheelLocked = false;
        _rig.PivotAt(null);
        if (_cutWas is { } was && GetNodeOrNull<Views.Cutaway>("../Presentation/Cutaway") is { } cut) (cut.Radius, cut.Widen, cut.EyeLayers) = was;
        _cutWas = null;
    }

    /// <summary>Stellt das Physiktempo wieder her, das vor dem Betreten des Baumodus galt.</summary>
    private void PhysikticksZurueck()
    {
        if (_ticksBeforeBuild is int previous)
        {
            Engine.PhysicsTicksPerSecond = previous;
            _ticksBeforeBuild = null;
        }
    }

    /// <summary>Arbeitslicht; Fläche, Rand und Abdunklung zeichnet <see cref="RebuildArea"/>.</summary>
    private void DrawBauFlaeche()
    {
        var view = _bpView!;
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

    /// <summary>Stock: kurz und gerade, auch Brennholz (trocken, leicht), sechskantig: rollt ein Stück und bleibt liegen.</summary>
    private Piece MakeStick(Random rng)
    {
        float len = 0.6f + 0.5f * (float)rng.NextDouble();
        float shade = 0.9f + 0.2f * (float)rng.NextDouble();
        var segs = new List<(Vector3, Vector3, float)> { (new Vector3(-len / 2, 0, 0), new Vector3(len / 2, 0, 0), 0.04f) };
        return MakeRod(len, len * 0.8f, segs, new Color(0.42f * shade, 0.27f * shade, 0.14f * shade));
    }

    private Piece Finish(RigidBody3D body, Mesh mesh, StandardMaterial3D mat, Vector3[] points, bool stick, Mesh? outline = null)
    {
        body.CollisionLayer = PieceLayer;
        body.CollisionMask = FloorLayer | PieceLayer;
        var view = new Node3D();
        var line = FormView.OutlineMaterial(new Color(0.1f, 0.08f, 0.06f));
        view.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat });
        view.AddChild(new MeshInstance3D { Mesh = outline ?? mesh, MaterialOverride = line, Scale = outline != null ? Vector3.One : new Vector3(1.07f, 1.1f, 1.07f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var piece = new Piece { Id = ++_pieceId, Body = body, View = view, Mat = mat, Line = line, Points = points, IsStick = stick };
        body.BodyEntered += _ => OnImpact(piece);
        return piece;
    }

    /// <summary>„Alles wegräumen“: alle Teile weg.</summary>
    private void ResetPieces()
    {
        CancelRow();
        _rowQueue.Clear();
        _lastRow.Clear();
        foreach (var p in _pieces.ToList()) RemovePiece(p);
        _held = null;
        _bpShown = "";
    }

    // ---------------- Maus ----------------

    /// <summary>Mausstrahl im Physikraum (Meter).</summary>
    private (Vector3 From, Vector3 Dir) PhysRay(Vector2 screen)
    {
        var o = (_cam.ProjectRayOrigin(screen) - _bpWorld) * Meters + PhysOrigin;
        return (o, _cam.ProjectRayNormal(screen));
    }

    private RayHit? Cast(Vector3 from, Vector3 to) => _cam.GetWorld3D().DirectSpaceState.Ray(from, to);

    private static IEnumerable<Rid> RidsOf(IEnumerable<PhysicsBody3D> bodies) => bodies.Select(b => b.GetRid());

    private Piece? PieceUnder(Vector2 screen)
    {
        var (o, d) = PhysRay(screen);
        if (Cast(o, o + d * 400f) is not { } hit) return null;
        var col = hit.Collider;
        return _pieces.FirstOrDefault(p => p.Body == col || p.Chain != null && p.Chain.Bodies.Contains(col));
    }


    public override void _PhysicsProcess(double delta)
    {
        if (_bp == null) return;
        ProfBegin();
        float dt = (float)delta;
        var mouse = _scriptMouse ?? GetViewport().GetMousePosition();
        foreach (var p in _pieces) { p.Prev = p.Curr; p.Curr = p.Body.GlobalTransform; CaptureChain(p); }
        Prof("lage");

        // Überfahren: Teil unter der Maus leuchtet
        _hovered = _held ?? (_scriptMouse == null && GetViewport().GuiGetHoveredControl() != null ? null : PieceUnder(mouse));
        Prof("maus");

        if (_held != null) DriveHeld(dt);
        Prof("hand");
        ProcessRowQueue();
        Prof("reihe");
        ProcessForkPull(dt);
        Prof("gabelzug");
        StepDig();
        ProcessSockets(dt);
        Prof("fassungen");
        ProcessLashings(dt);
        Prof("bindungen");
        ProcessClay(dt);
        Prof("lehm");
        ProcessThatch();
        Prof("dach");
        ProcessRain(dt);
        Prof("regen");
        ProcessWind(dt);
        Prof("wind");
        ProcessWater(dt);
        Prof("wasser");
        MeasureZitter();
        SettleAll();
        Prof("einschlafen");
        UpdateSeeThrough();
        Prof("durchsicht");

        // Was über den Rand fliegt, rollt aus und verschwindet dann; was ins Bodenlose fällt, sofort
        _edgeBuf.Clear();
        _edgeBuf.AddRange(_pieces);
        foreach (var p in _edgeBuf)
        {
            if (p == _held || p == _dig?.Piece) continue;
            var lp = p.Body.GlobalPosition - PhysOrigin;
            if (lp.Y < MinFieldY - 8f) { RemovePiece(p); continue; }
            if (p.Stuck) continue;
            bool off = lp.Y < MinFieldY - 0.6f || OffField(p);
            bool resting = p.Body.LinearVelocity.Length() < 0.1f;
            if (!off || !resting) { p.OffSince = -1; continue; }
            if (p.OffSince < 0) p.OffSince = Now;
            else if (Now - p.OffSince > Kasten.OffTime) RemovePiece(p);
        }
        foreach (var p in _pieces) p.LastSpeed = p.Body.LinearVelocity.Length();
        Prof("rand");

        LookForSpots();
        Prof("erkennen");
        ProfEnd();
    }

    /// <summary>Liegt das Teil ganz außerhalb der Baufläche (mit etwas Rand)? Ein langer Ast, der halb darüber ragt, bleibt.</summary>
    private readonly List<Piece> _edgeBuf = new();

    private bool OffField(Piece p)
    {
        var lp = p.Body.GlobalPosition - PhysOrigin;
        if (OnArea(lp, Kasten.OffMargin)) return false;
        var tr = p.Body.GlobalTransform;
        foreach (var pt in p.Points)
            if (OnArea(tr * pt - PhysOrigin, Kasten.OffMargin)) return false;
        return true;
    }

    private void OnImpact(Piece p)
    {
        if (p.LastSpeed < 0.9f || _bpView == null || p.IsLeaves) return; // Blätter landen weich, ohne Staub
        // kurzer Staub, wo das Teil aufschlägt
        var lp = p.Body.GlobalPosition - PhysOrigin;
        var dust = new CpuParticles3D
        {
            OneShot = true, Emitting = true, Amount = 12, Lifetime = 0.5f, Explosiveness = 0.9f,
            Mesh = new SphereMesh { Radius = 0.03f, Height = 0.06f, RadialSegments = 4, Rings = 2 },
            Direction = Vector3.Up, Spread = 80f, InitialVelocityMin = 0.4f, InitialVelocityMax = 0.9f, Gravity = new Vector3(0, -1.5f, 0),
            ScaleAmountMin = 0.6f, ScaleAmountMax = 1.4f, Position = lp with { Y = Mathf.Max(MinFieldY + 0.02f, lp.Y - 0.08f) },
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
            PoseChain(p, f);
            ApplySeeThrough(p);
            var c = p == _held ? new Color(1f, 0.6f, 0.15f) : p == _hovered ? new Color(1f, 0.9f, 0.3f) : new Color(0.1f, 0.08f, 0.06f);
            if (p.Line.AlbedoColor != c) p.Line.AlbedoColor = c;
        }

        UpdateGriffAnzeige();
        UpdateLashViews();
        UpdateAreaHover();
        UpdateRow();


        // Arbeitslicht nur, wenn es dunkel ist
        if (_bpView.GetNodeOrNull<OmniLight3D>("Arbeitslicht") is { } lamp)
        {
            var w = _host.Sim.World;
            float hour = w.Calendar.TimeOfDay(w.Tick) * 24f;
            float day = Mathf.Clamp(Mathf.Sin((hour - 6f) / 12f * Mathf.Pi) * 2.5f, 0f, 1f);
            lamp.LightEnergy = 1.2f * (1f - day);
        }

        UpdateSpotMarks();
        if (_finishAt >= 0 && FinishReady()) { StopBauPhysik(); return; }

        string text = LehmText(_brush) + SchlafplatzText() + SpotText() + KitNote();
        if (text != _bpShown)
        {
            _bpShown = text;
            _bpText.Text = text;
            _bpPanel.Size = _bpPanel.GetCombinedMinimumSize();
        }
        _bpPanel.Position = new Vector2(12, BelowTopBar());
    }
}
