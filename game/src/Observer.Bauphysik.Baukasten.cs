using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Baukasten des Bau-Versuchs (Adrian, 23.12.2026: „dass man links nicht ganz viele Teile hat, sondern quasi ein Baukasten
/// mit immer wiederkehrenden Teilen … und man kann die halt rüberziehen“): Links je ein Feld pro Teilart mit einem Bild des
/// nächsten Teils. Aus dem Feld herausziehen nimmt das Teil in die Hand, das Feld füllt sich mit einem neuen, leicht anderen.
/// Zurück auf den Baukasten gezogen verschwindet es; was über den Rand fliegt, rollt aus und verschwindet. Vorrat unbegrenzt.
/// Neue Teilarten (Blätter, Schilf, später Waren) sind ein Eintrag in <see cref="TeilArten"/>.
/// </summary>
public partial class Observer
{
    /// <summary>Eine Teilart im Baukasten: Name und wie ein Teil davon entsteht (jedes etwas anders).</summary>
    private sealed record TeilArt(string Id, string Name, Func<Observer, Random, Piece> Make);

    private static readonly string[] StoneColors = { "#77736a", "#6b675e", "#827c70", "#625c53" };

    /// <summary>Alle Teilarten, die es gibt.</summary>
    private static readonly TeilArt[] TeilArten =
    {
        new("stein", "Stein", (o, r) => o.MakeStone(r, new Color(StoneColors[r.Next(StoneColors.Length)]))),
        new("stock", "Stock", (o, r) => o.MakeStick(r)),
        new("ast", "Ast", (o, r) => o.MakeBranch(r)),
        new("blaetter", "Blätter", (o, r) => o.MakeLeaves(r)),
        new("lehm", "Lehm", (o, r) => o.MakeLump(r)),
    };

    /// <summary>Was im Baukasten liegt.</summary>
    private static readonly string[] KitArten = { "ast", "stock", "stein", "blaetter", "lehm" };

    /// <summary>Stellgrößen des Baukastens.</summary>
    private static class Kasten
    {
        /// <summary>Höchstens so viele Teile liegen gleichzeitig im Versuch.</summary>
        public static int MaxPieces = 80;
        /// <summary>So weit (Bildpunkte) muss man aus dem Feld ziehen, bevor ein Teil herauskommt; nur Klicken nimmt nichts.</summary>
        public static float DragStart = 10f;
        /// <summary>Herausgenommenes Teil hängt mit seinem unteren Ende so hoch über dem Boden (m).</summary>
        public static float SpawnClearance = 0.3f;
        /// <summary>Was weiter als so weit (m) außerhalb der Baufläche zur Ruhe kommt, verschwindet nach <see cref="OffTime"/> s.</summary>
        public static float OffMargin = 0.3f, OffTime = 1.0f;
        /// <summary>Bild im Feld (Bildpunkte).</summary>
        public static Vector2 PreviewSize = new(250, 62);
        /// <summary>Kamera im Versuch: Bildhöhe (Anzeige-Einheiten, 1 = 3 m) und so viel mal
        /// die Bildhöhe rückt die Sicht nach links, damit die Baufläche rechts neben der Tafel liegt.</summary>
        public static float View = 2.1f, ViewShift = 0.22f;
        /// <summary>Weiter heraus geht der Zoom im Baumodus nicht (Bildhöhe); dahinter endet die Sichtweite der Perspektive.</summary>
        public static float MaxView = 40f;
        /// <summary>Blickpunkt so hoch über dem Feld (m), damit auch ein hohes Gerüst ins Bild passt.</summary>
        public static float ViewLift = 1.0f;
    }

    private sealed class KitSlot
    {
        public TeilArt Art = null!;
        public int Index;            // wievieltes Teil dieser Art (fester Startwert je Teil)
        public Piece Next = null!;   // das nächste Teil, schon gebaut, noch nicht in der Welt
        public PanelContainer Box = null!;
        public SubViewport View = null!;
        public Node3D Holder = null!;
        public Camera3D Cam = null!;
        public Label Name = null!;
    }

    private readonly List<KitSlot> _kit = new();
    private VBoxContainer _bpKitBox = null!;
    private KitSlot? _kitPress;      // im Feld gedrückt, noch nicht herausgezogen
    private Vector2 _kitPressAt;
    private string _kitNote = "";
    private double _kitNoteUntil;

    private void CreateKitUi(VBoxContainer box)
    {
        _bpKitBox = new VBoxContainer();
        _bpKitBox.AddThemeConstantOverride("separation", 4);
        box.AddChild(_bpKitBox);
        // Loslassen über der Tafel: ein gehaltenes Teil kommt zurück in den Baukasten
        _bpPanel.GuiInput += e => OnKitInput(null, e);
    }

    private void BuildKit()
    {
        ClearKit();
        foreach (var id in KitArten)
        {
            var kind = TeilArten.First(t => t.Id == id);
            var slot = new KitSlot { Art = kind };
            var box = slot.Box = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop, TooltipText = "" };
            box.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.93f, 0.88f, 0.76f), BorderColor = new Color(0.45f, 0.32f, 0.2f),
                BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
                CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
                ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 2, ContentMarginBottom = 2,
            });
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            var name = slot.Name = new Label { Text = kind.Name, CustomMinimumSize = new Vector2(62, 0), VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            name.AddThemeFontSizeOverride("font_size", 17);
            name.AddThemeColorOverride("font_color", new Color(0.25f, 0.16f, 0.08f));
            var pvc = new SubViewportContainer { Stretch = true, CustomMinimumSize = Kasten.PreviewSize, MouseFilter = Control.MouseFilterEnum.Ignore };
            var vp = slot.View = new SubViewport { OwnWorld3D = true, TransparentBg = true, Size = (Vector2I)Kasten.PreviewSize, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
            vp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0), LightEnergy = 1.1f });
            vp.AddChild(new WorldEnvironment { Environment = new Godot.Environment { AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(1, 1, 1), AmbientLightEnergy = 0.6f, BackgroundMode = Godot.Environment.BGMode.ClearColor } });
            slot.Holder = new Node3D();
            vp.AddChild(slot.Holder);
            slot.Cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Position = new Vector3(0, 0, 6), Current = true };
            vp.AddChild(slot.Cam);
            pvc.AddChild(vp);
            row.AddChild(name);
            row.AddChild(pvc);
            box.AddChild(row);
            box.GuiInput += e => OnKitInput(slot, e);
            _bpKitBox.AddChild(box);
            _kit.Add(slot);
            PrepareNext(slot);
        }
    }

    private void ClearKit()
    {
        foreach (var s in _kit)
        {
            foreach (var b in BodiesOf(s.Next)) b.Free();
            s.Next.View.Free();
            s.Box.QueueFree();
        }
        _kit.Clear();
        _kitPress = null;
    }

    /// <summary>Baut das nächste Teil des Felds (fester Startwert je Art und Nummer) und zeigt es im Bild.</summary>
    private void PrepareNext(KitSlot slot)
    {
        if (slot.Next != null) { foreach (var b in BodiesOf(slot.Next)) b.Free(); slot.Next.View.Free(); }
        int kind = Array.IndexOf(TeilArten, slot.Art);
        slot.Next = slot.Art.Make(this, new Random(1009 * (kind + 1) + 7919 * slot.Index));
        slot.Next.Kind = slot.Art.Id;
        foreach (var c in slot.Holder.GetChildren()) c.QueueFree();
        var shown = (Node3D)slot.Next.View.Duplicate();
        // Stöcke liegen waagrecht (x nach rechts), die Gabel des Asts zeigt zur Kamera hin offen; Steine leicht von oben
        shown.Rotation = slot.Next.IsStick ? new Vector3(0, 0, 0) : new Vector3(Mathf.DegToRad(35), Mathf.DegToRad(20), 0);
        slot.Holder.AddChild(shown);
        var pts = slot.Next.Points.Select(pt => shown.Transform * pt).ToList();
        float w = pts.Max(p => p.X) - pts.Min(p => p.X), h = pts.Max(p => p.Y) - pts.Min(p => p.Y);
        var center = new Vector3((pts.Max(p => p.X) + pts.Min(p => p.X)) / 2f, (pts.Max(p => p.Y) + pts.Min(p => p.Y)) / 2f, 0);
        float aspect = Kasten.PreviewSize.X / Kasten.PreviewSize.Y;
        // Stöcke im gleichen Maßstab wie Äste (ein kurzer Stock sieht kurz aus), Steine größer
        float span = slot.Next.IsStick ? 3.1f : w;
        slot.Cam.Size = Mathf.Max(h * 1.2f, span * 1.06f / aspect);
        slot.Cam.Position = center + new Vector3(0, 0, 6);
        slot.View.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        slot.Name.TooltipText = "";
    }

    /// <summary>Maus im Baukasten (Feld oder Tafel): herausziehen, zurücklegen, blättern.</summary>
    private void OnKitInput(KitSlot? slot, InputEvent e)
    {
        if (_bp == null) return;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb when slot != null && _held == null:
                CancelSpan();
                _kitPress = slot;
                _kitPressAt = mb.GlobalPosition;
                slot.Box.AcceptEvent();
                break;
            case InputEventMouseMotion mm when _kitPress != null && _held == null:
                if (mm.GlobalPosition.DistanceTo(_kitPressAt) >= Kasten.DragStart)
                {
                    var from = _kitPress;
                    _kitPress = null;
                    if (_leafBrush) PutBrushAway();
                    TakeFromKit(from, _kitPressAt, mm.GlobalPosition);
                }
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } mr:
                // Lehm: anklicken (nicht herausziehen) nimmt den Pinsel oder legt ihn weg
                if (_kitPress?.Art.Id == "lehm" && _held == null) ToggleBrush();
                // Blätter: ebenso, der Pinsel streut
                else if (_kitPress?.Art.Id == "blaetter" && _held == null) ToggleLeafBrush();
                _kitPress = null;
                if (FixSpanStart()) break;
                if (_held != null)
                {
                    bool back = _bpPanel.GetGlobalRect().HasPoint(mr.GlobalPosition);
                    var p = _held;
                    ReleasePiece();
                    if (back) RemovePiece(p);
                }
                break;
            case InputEventMouseButton { Pressed: true } wheel when wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown:
                if (_held != null) { HandleBauPhysik(e); _rig.Wheel(wheel); break; }
                // über einem Feld blättert das Rad zu einem anderen Teil dieser Art
                if (slot != null)
                {
                    slot.Index = Math.Max(0, slot.Index + (wheel.ButtonIndex == MouseButton.WheelDown ? 1 : -1));
                    PrepareNext(slot);
                }
                break;
            // solange die linke Taste vom Herausziehen festgehalten wird, kommen alle Maustasten hier an: weiter an die Kamera
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right or MouseButton.Middle } look when _held != null:
                _rig.BeginGesture(look);
                break;
            default:
                return;
        }
        (slot?.Box ?? (Control)_bpPanel).AcceptEvent();
    }

    /// <summary>
    /// Nimmt das nächste Teil aus dem Feld in die Hand. Wo man im Bild gedrückt hat, wird es gepackt: in der Mitte gefasst
    /// hängt ein Stock waagrecht, nahe einem Ende gefasst hängt er an diesem Ende herab.
    /// </summary>
    private Piece? TakeFromKit(KitSlot slot, Vector2 pressedAt, Vector2 mouse)
    {
        if (_pieces.Count >= Kasten.MaxPieces)
        {
            _kitNote = $"Höchstens {Kasten.MaxPieces} Teile: erst etwas zurück in den Baukasten legen.";
            _kitNoteUntil = Now + 4;
            _bpShown = "";
            return null;
        }
        // Druckpunkt im Bild → Stelle entlang des Stocks (−0,5 … 0,5)
        var rect = slot.Box.GetGlobalRect();
        var pv = slot.View.GetParent<Control>().GetGlobalRect();
        float along = Mathf.Clamp((pressedAt.X - pv.Position.X) / pv.Size.X - 0.5f, -0.5f, 0.5f);
        if (!rect.HasPoint(pressedAt)) along = 0.3f;
        var p = slot.Next;
        slot.Index++;
        slot.Next = null!;
        PrepareNext(slot);
        return Spawn(p, along, mouse);
    }

    /// <summary>Setzt ein neues Teil hängend an die Hand unter <paramref name="mouse"/>.</summary>
    private Piece Spawn(Piece p, float along, Vector2 mouse)
    {
        var right = Flat(_cam.GlobalBasis.X).Normalized();
        var toCam = Flat(_cam.GlobalBasis.Z).Normalized();
        Basis basis;
        Vector3 grabLocal;
        if (p.IsStick)
        {
            // Stelle im Bild auf den Schaft umrechnen (der Ast ist mit Gabel länger als sein Schaft)
            float minX = p.Points.Min(pt => pt.X), maxX = p.Points.Max(pt => pt.X);
            float x = Mathf.Clamp(Mathf.Lerp(minX, maxX, along + 0.5f), -p.Length / 2f, p.Length / 2f);
            bool middle = Mathf.Abs(x - p.Com.X) < p.Length * 0.15f;
            if (middle) { x = p.Com.X; basis = new Basis(right, Vector3.Up, toCam); } // am Schwerpunkt: hängt waagrecht
            else basis = x > 0 ? new Basis(Vector3.Up, -right, toCam) : new Basis(Vector3.Down, right, toCam); // gefasstes Ende oben
            grabLocal = new Vector3(x, 0, 0);
        }
        else
        {
            basis = new Basis(right, Vector3.Up, toCam);
            grabLocal = new Vector3(0, p.Points.Max(pt => pt.Y), 0);
        }
        basis = basis.Orthonormalized();
        // Hand so hoch, dass das untere Ende knapp über dem Boden hängt
        float below = p.Points.Max(pt => (basis * grabLocal).Y - (basis * pt).Y);
        _handY = Mathf.Clamp(below + Kasten.SpawnClearance, HandMin, Griff.MaxHand);
        var hand = MouseOnHandPlane(mouse);
        var origin = hand - basis * grabLocal;
        p.Body.Transform = new Transform3D(basis, origin - PhysOrigin);
        p.Prev = p.Curr = new Transform3D(basis, origin);
        _bp!.AddChild(p.Body);
        PlaceChain(p, p.Body.Transform, _bp);
        _bpView!.AddChild(p.View);
        _pieces.Add(p);
        Grab(p, hand);
        _home = new PieceHome(true, new());
        _autoFresh = false; // kommt von oben: gleich über das heben, was darunter liegt
        _handY -= Griff.StartLift; // hängt schon in der Hand: nicht noch zusätzlich anheben
        _bpShown = "";
        return p;
    }

    /// <summary>Teil aus dem Versuch nehmen (zurück in den Baukasten, über den Rand gefallen, „Neu anfangen“).</summary>
    private void RemovePiece(Piece p)
    {
        if (_span?.Piece == p) CloseSpan();
        if (_held == p) ReleasePiece();
        UnbindPiece(p);
        Unstick(p, false);
        _pieces.Remove(p);
        _passing.RemoveAll(x => x.A == p || x.B == p);
        _seeThrough.Remove(p);
        _restAt.Remove(p);
        if (p.Thatch != null) foreach (var s in p.Thatch.Shingles.Where(s => s.P != null)) { s.P.Body.QueueFree(); s.P.View.QueueFree(); }
        if (_hovered == p) _hovered = null;
        foreach (var b in BodiesOf(p)) b.QueueFree();
        if (p.Chain != null) foreach (var j in p.Chain.Pins) j.QueueFree();
        p.View.QueueFree();
        _bpShown = "";
    }

    /// <summary>
    /// Leertaste im Versuch: gräbt das untere Ende des gehaltenen Stocks ein und tut sonst nichts. Abgefangen vor allem
    /// anderen, damit sie das Spiel nicht pausiert und keinen Knopf auslöst.
    /// </summary>
    public override void _Input(InputEvent e)
    {
        if (_bp == null) return;
        if ((_brush || _leafBrush) && e is InputEventKey { Keycode: Key.Escape, Pressed: true }) { PutBrushAway(); GetViewport().SetInputAsHandled(); return; }
        if (e is not InputEventKey { Keycode: Key.Space } space) return;
        if (space.Pressed && !space.Echo && _held != null) SpacePressed(_held);
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Hinweis des Baukastens (etwa die Obergrenze), solange er gilt.</summary>
    private string KitNote() => Now < _kitNoteUntil ? $"\n[color=#ffb070]{_kitNote}[/color]" : "";
}
