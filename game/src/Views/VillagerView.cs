using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game.Views;

/// <summary>
/// Zeigt die Förmlinge als einfache Formen (Kreis, Dreieck, Quadrat) mit Augen, dem, was sie tragen,
/// und einer Gedankenblase. Über der Spielfigur schwebt ein Rhombus. Ihre Größe kommt aus <see cref="Foermling.BodyHeight"/>.
/// In frei Gebautem (ADR 0026) legen sie sich ins Bett, stehen neben Feuer und Gestell und quetschen sich wie Knete durch
/// Lücken (<see cref="Knete"/>).
/// </summary>
public partial class VillagerView : Node3D
{
    [Export] public NodePath HostPath { get; set; } = "../../SimulationHost";
    [Export] public NodePath CreaturesPath { get; set; } = "../CreatureView";

    private SimulationHost _host = null!;
    private CreatureView _creatures = null!;
    private readonly Dictionary<Foermling, Figure> _figures = new();

    private sealed class Figure
    {
        public Node3D Root = null!;
        public Node3D Body = null!;
        public MeshInstance3D Load = null!;
        public Label3D Bubble = null!;
        /// <summary>Bildblase (Gefühl, Traum); was sie zeigt und wie lange (s) sie mindestens noch steht.</summary>
        public Sprite3D Image = null!;
        public Picture? Shown;
        public float ShownFor;
        /// <summary>Augen: Weiß und Pupille je Seite, Blick waagrecht und senkrecht (−1..1), Zeit bis zum nächsten Blinzeln.</summary>
        public readonly List<(Node3D White, Node3D Pupil)> Eyes = new();
        public Vector2 Glance;
        public float Blink = 1f;
        /// <summary>Angel, erst gebaut, wenn er das erste Mal am Steg angelt.</summary>
        public Node3D? Rod;
        public float Yaw, Turn;
        /// <summary>Verschiebung gegenüber der Feldlage, sanft nachgeführt (Bett, Platz am Feuer).</summary>
        public Vector3 Shift;
        /// <summary>Wie stark er gerade vor Freude springt, 0..1.</summary>
        public float Cheer;
        /// <summary>Unterwegs in ein oberes Stockwerk: das Bett dort und wie weit (m) er auf dem Weg hinauf ist.</summary>
        public Spot? Upstairs;
        public float Climbed;
        /// <summary>Knete: aktuelle Stauchung und ihr Tempo (hoch, schmal), damit sie nachfedert; Druckrichtung.</summary>
        public float Tall = 1f, TallSpeed, Narrow = 1f, NarrowSpeed;
        public Vector3 Side = Vector3.Right;
    }

    private static readonly Color[] Colors =
    {
        new("#c97b5a"), new("#d6b25e"), new("#7a9e6b"), new("#6c8fb0"), new("#a77bb0"), new("#c9877f"), new("#8fb0a5"), new("#b59a6e"),
    };

    /// <summary>Seine Farbe; auch sein Kissen und sein Wimpel haben sie.</summary>
    public static Color ColorOf(Foermling f) => Colors[f.Id % Colors.Length];

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _creatures = GetNode<CreatureView>(CreaturesPath);
        Position = _creatures.Position;
        // für Bildprüfungen: "-- --koerpergroesse=1.26" (Meter) vergleicht mit der alten Größe
        if (Switches.Number("--koerpergroesse") is { } size) Foermling.BodyHeight = size;
    }

    public override void _Process(double delta)
    {
        var w = _host.Sim.World;
        var v = w.Village;
        foreach (var f in v.Members)
            if (!_figures.ContainsKey(f)) _figures[f] = Create(f);

        var gone = new List<Foermling>();
        float dt = Mathf.Min((float)delta, 0.1f);
        ChoosePictures(w, dt);
        foreach (var (f, fig) in _figures)
        {
            if (!f.Alive) { fig.Root.QueueFree(); gone.Add(f); continue; }
            var pos = _creatures.LocalPositionOf(f);
            var climb = Climb(w, f, fig, dt);
            var (goal, lieAlong) = climb ?? PlaceAt(w, f, pos);
            float ease = 1f - Mathf.Exp(-6f * dt);
            fig.Shift = fig.Shift.Lerp(goal - pos, ease);
            pos += fig.Shift;
            fig.Root.Position = pos;
            if (f.PreviousField != f.Field)
            {
                var d = _creatures.LocalPositionOf(f) - HexMetrics.Center(w.Terrain, f.PreviousField, w.Terrain.Layers[f.PreviousField]);
                if (d.LengthSquared() > 0.0001f) fig.Yaw = Mathf.Atan2(-d.X, -d.Z);
            }
            if (lieAlong is { } bedYaw) fig.Yaw = bedYaw;
            var fire = Seat(w, f);
            var look = LookTarget(w, f, pos, fire);
            if (fire != null)
            {
                // sitzt zum Feuer gedreht; der Körper folgt dem Blick nur halb und langsamer als die Augen
                fig.Yaw = YawTo(pos, look.Center);
                float aside = look.At is { } at ? Mathf.Wrap(YawTo(pos, at) - fig.Yaw, -Mathf.Pi, Mathf.Pi) : 0f;
                fig.Turn = Mathf.LerpAngle(fig.Turn, fig.Yaw + Mathf.Clamp(aside, -1.4f, 1.4f) * 0.55f, 1f - Mathf.Exp(-2.5f * dt));
            }
            else
            {
                if (f.Talk != null && look.At is { } partner) fig.Yaw = YawTo(pos, partner); // im Stehen wenden sie sich ganz zu
                fig.Turn = Mathf.LerpAngle(fig.Turn, fig.Yaw, 0.2f);
            }
            bool sleeping = f.Action == ActionKind.Sleep && climb == null;
            // im Bett liegt er lang ausgestreckt, auf dem Boden kauert er sich zusammen
            var pose = lieAlong != null && sleeping ? new Vector3(0.9f, 0.5f, 1.25f) : sleeping ? new Vector3(1.1f, 0.6f, 1.1f)
                : fire != null ? new Vector3(1.13f, 0.8f, 1.13f) : Vector3.One; // im Sitzen unten breiter und niedriger
            fig.Body.Basis = Squeezed(w, f, fig, pos, sleeping, dt) * new Basis(Vector3.Up, fig.Turn) * Basis.FromScale(pose);
            // kleines Hüpfen beim Gehen
            float mp = f.MoveProgressAt(_host.Sim.Alpha);
            float hop = mp < 1f ? Mathf.Abs(Mathf.Sin(mp * Mathf.Pi * 2f)) * Height * 0.1f : 0f;
            // Spaß: Freudensprünge, am Feuer wiegt er sich
            bool cheers = !sleeping && w.Tick < f.FunUntil && f.LastFun is not (FunKind.BadBed or FunKind.LostBed or FunKind.None);
            fig.Cheer = Mathf.MoveToward(fig.Cheer, cheers ? 1f : 0f, dt * 2f);
            if (fig.Cheer > 0f && mp >= 1f)
            {
                float beat = Time.GetTicksMsec() / 1000f * 2.2f + f.Id * 0.37f;
                float up = Mathf.Abs(Mathf.Sin(beat * Mathf.Pi));
                hop += up * Height * 0.45f * fig.Cheer;
                fig.Tall += (up < 0.25f ? -0.6f : 0.25f) * dt * fig.Cheer * 4f; // beim Aufkommen platt, im Sprung lang
            }
            else if (f.Talk is { } talk && mp >= 1f)
            {
                float t = Time.GetTicksMsec() / 1000f;
                if (talk.Speaker(w.Tick) == f.Id)
                {
                    // wer spricht, wippt im Takt seiner Worte
                    float beat = Mathf.Abs(Mathf.Sin(t * 7f + f.Id));
                    hop += beat * Height * 0.07f;
                    fig.Tall += (beat - 0.5f) * dt * 1.6f;
                }
                else if (Mathf.PosMod(t * 0.8f + f.Id * 0.3f, 1f) is < 0.45f and var nod) // wer zuhört, nickt ab und zu
                    fig.Body.Rotate(new Basis(Vector3.Up, fig.Turn) * Vector3.Right, -0.2f * Mathf.Sin(nod / 0.45f * Mathf.Pi));
            }
            else if (f.Gaze.Kind == GazeKind.Dream)
                fig.Body.Rotate(Vector3.Forward, 0.09f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 0.9f + f.Id)); // wiegt sich langsam im Traum
            else if (f.Action == ActionKind.Warm && mp >= 1f && f.Joy > 0.2f)
                fig.Body.Rotate(Vector3.Forward, 0.12f * f.Joy * Mathf.Sin(Time.GetTicksMsec() / 1000f * 3f + f.Id));
            fig.Body.Position = new Vector3(0, hop, 0);
            bool angles = AnglesAt(w, f) != null && mp >= 1f;
            if (angles && fig.Rod == null) fig.Root.AddChild(fig.Rod = MakeRod());
            if (fig.Rod != null)
            {
                fig.Rod.Visible = angles;
                fig.Rod.Rotation = new Vector3(0.03f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 1.7f + f.Id), fig.Turn, 0); // die Rute wippt
            }

            MoveEyes(f, fig, pos, look.At, sleeping, dt);

            fig.Load.Visible = f.Carried != null && f.CarriedAmount > 0.01f;
            if (fig.Load.Visible && fig.Load.MaterialOverride is StandardMaterial3D lm)
                lm.AlbedoColor = new Color(f.Carried!.Look?.Color ?? "#888888");

            string? thought = fig.Shown != null ? null : Thoughts.Bubble(f, w);
            fig.Image.Visible = fig.Shown != null;
            fig.Bubble.Visible = thought != null;
            if (thought != null) fig.Bubble.Text = thought;
        }
        foreach (var f in gone) _figures.Remove(f);
    }

    // ---------- Sitzen, Blick und Bildblasen (Plan Beziehungen, Schritt 1) ----------

    /// <summary>So viele Bildblasen stehen höchstens gleichzeitig im Bild.</summary>
    private const int MaxPictures = 3;
    /// <summary>So lange (s) steht eine mindestens, auch wenn das Spiel schnell läuft.</summary>
    private const float MinPictureSeconds = 1.5f;

    /// <summary>Wer eine Bildblase zeigt: Not geht vor, dann bleibt, wer schon eine hat, dann der Kamera am nächsten.</summary>
    private void ChoosePictures(Sim.Core.World w, float dt)
    {
        int free = MaxPictures;
        foreach (var (f, fig) in _figures)
        {
            if (fig.Shown == null) continue;
            fig.ShownFor -= dt;
            if (f.Alive && !Thoughts.Urgent(f, w) && f.Action != ActionKind.Sleep && (fig.ShownFor > 0f || f.Picture == fig.Shown)) free--;
            else fig.Shown = null;
        }
        if (free <= 0) return;
        var eye = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
        foreach (var (f, fig) in _figures.Where(x => x.Value.Shown == null && x.Key is { Alive: true, Picture: not null } && !Thoughts.Urgent(x.Key, w))
                     .OrderBy(x => x.Value.Root.GlobalPosition.DistanceSquaredTo(eye)).Take(free).ToList())
        {
            var p = f.Picture!.Value;
            var about = p.About < 0 ? null : w.Village.Members.Find(m => m.Id == p.About);
            if (about == null && p.Sign == Sign.None) continue;
            if (PictureBubble.Get(about, p.Sign, f.Gaze.Kind == GazeKind.Dream) is not { } texture) continue; // entsteht noch
            (fig.Shown, fig.ShownFor) = (p, MinPictureSeconds);
            fig.Image.Texture = texture;
        }
    }

    /// <summary>Das Feuer, an dem er sitzt, oder null.</summary>
    private static Fire? Seat(Sim.Core.World w, Foermling f)
    {
        if (f.Seat < 0) return null;
        foreach (var fire in w.Building.Fires) if (fire.SpotId == f.SeatFire) return fire;
        return null;
    }

    private static Vector3 AtFire(Sim.Core.World w, int origin, System.Numerics.Vector3 at) =>
        HexMetrics.Center(w.Terrain, origin, w.Terrain.Layers[origin]) + new Vector3(at.X, at.Y, at.Z) / BuildingState.FieldMeters;

    /// <summary>Drehung, mit der jemand bei <paramref name="from"/> nach <paramref name="to"/> schaut (vorn ist −Z).</summary>
    private static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(from.X - to.X, from.Z - to.Z);

    /// <summary>Mitte des Feuers, an dem er sitzt, und wohin er schaut; null, wenn er einfach geradeaus schaut.</summary>
    private (Vector3 Center, Vector3? At) LookTarget(Sim.Core.World w, Foermling f, Vector3 pos, Fire? fire)
    {
        var center = pos;
        if (fire != null)
        {
            var (origin, c, _) = FireSeats.CenterOf(w, fire);
            center = AtFire(w, origin, c);
        }
        if (f.Gaze.Kind == GazeKind.Fire && fire != null) return (center, center);
        if (f.Gaze.Kind != GazeKind.Person) return (center, null);
        foreach (var (other, fig) in _figures)
            if (other.Id == f.Gaze.Target && other.Alive) return (center, fig.Root.Position + new Vector3(0, Height * 0.5f, 0));
        return (center, null);
    }

    /// <summary>Die Augen gehen voran, der Körper dreht nach. Dazu Blinzeln; im Schlaf sind sie zu, im Traum gehen sie nach oben.</summary>
    private static void MoveEyes(Foermling f, Figure fig, Vector3 pos, Vector3? at, bool sleeping, float dt)
    {
        var goal = Vector2.Zero;
        if (at is { } target)
        {
            float side = Mathf.Wrap(YawTo(pos, target) - fig.Turn, -Mathf.Pi, Mathf.Pi);
            float away = new Vector2(target.X - pos.X, target.Z - pos.Z).Length();
            goal = new Vector2(Mathf.Clamp(-side / 0.8f, -1f, 1f), Mathf.Clamp((target.Y - pos.Y - Height * 0.5f) / Mathf.Max(away, 0.1f) * 1.5f, -0.7f, 0.7f));
        }
        else if (f.Gaze.Kind == GazeKind.Dream) goal = new Vector2(0.35f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 0.5f + f.Id), 0.85f);
        fig.Glance = fig.Glance.Lerp(goal, 1f - Mathf.Exp(-12f * dt));
        fig.Blink -= dt;
        if (fig.Blink < -0.13f) fig.Blink = 2f + 4f * GD.Randf();
        bool shut = sleeping || fig.Blink < 0f;
        float r = EyeRadius;
        foreach (var (white, pupil) in fig.Eyes)
        {
            white.Scale = new Vector3(1f, shut ? 0.12f : f.Gaze.Kind == GazeKind.Dream ? 0.8f : 1f, 1f);
            pupil.Visible = !shut;
            // auf der Kugel des Auges
            var dir = new Vector3(fig.Glance.X * 0.75f, fig.Glance.Y * 0.7f, -1f).Normalized();
            pupil.Position = dir * r * PupilOut;
        }
    }

    /// <summary>So weit (Augenhalbmesser) sitzt die Pupille vor der Augenmitte.</summary>
    private const float PupilOut = 0.58f;
    private static float EyeRadius => Height * 0.105f;

    /// <summary>Körpergröße in Anzeige-Einheiten (1 = 3 m).</summary>
    private static float Height => Foermling.BodyHeight / BuildingState.FieldMeters;

    /// <summary>Tempo auf Rampen und Treppen (m/s) bei einfacher Geschwindigkeit; schneller, wenn das Spiel schneller läuft.</summary>
    private const float ClimbSpeed = 1.2f;

    /// <summary>
    /// Der Weg in ein oberes Stockwerk und zurück (ADR 0027). Für die Simulation liegt er schon im Bett oder ist schon
    /// weitergegangen; hier sieht man ihn die Rampe hinauf- und hinuntergehen. Null, wenn er ganz unten oder ganz oben ist.
    /// </summary>
    private (Vector3, float?)? Climb(Sim.Core.World w, Foermling f, Figure fig, float dt)
    {
        var bed = f.AtSpot && f.Action == ActionKind.Sleep && w.Building.SpotById(f.UseSpot) is { Shape.Way.Count: > 1 } b ? b : null;
        if (bed != null && fig.Upstairs != bed) (fig.Upstairs, fig.Climbed) = (bed, 0f);
        if (fig.Upstairs is not { } to) return null;
        var way = to.Shape.Way;
        float total = 0f;
        for (int i = 0; i + 1 < way.Count; i++) total += System.Numerics.Vector3.Distance(way[i], way[i + 1]);
        float step = dt * ClimbSpeed * (float)Mathf.Clamp(_host.ActualSpeed, 1.0, 20.0);
        // schon weit weg: nicht erst umständlich herunterklettern
        if (bed == null && f.Field != to.Field) step *= 4f;
        fig.Climbed = Mathf.Clamp(fig.Climbed + (bed != null ? step : -step), 0f, total);
        if (bed != null && fig.Climbed >= total) return null;
        if (bed == null && fig.Climbed <= 0f) { fig.Upstairs = null; return null; }
        float left = fig.Climbed;
        for (int i = 0; i + 1 < way.Count; i++)
        {
            float d = System.Numerics.Vector3.Distance(way[i], way[i + 1]);
            if (left > d) { left -= d; continue; }
            var dir = (way[i + 1] - way[i]) * (bed != null ? 1f : -1f);
            return (Observer.InWorld(w, to.Site, System.Numerics.Vector3.Lerp(way[i], way[i + 1], left / d)), Mathf.Atan2(-dir.X, -dir.Z));
        }
        return null;
    }

    /// <summary>Der Angelsteg, an dessen Ende er gerade angelt, sonst null.</summary>
    private static Spot? AnglesAt(Sim.Core.World w, Foermling f) =>
        f.AtSpot && f.Action == ActionKind.Gather && w.Building.SpotById(f.UseSpot) is { Kind: SpotKind.Jetty } jetty ? jetty : null;

    /// <summary>Angel in der Hand: Rute schräg nach vorn, Schnur mit Schwimmer. Maße in Metern, Blick nach -Z.</summary>
    private static Node3D MakeRod()
    {
        var rod = new Node3D { Name = "Angel", Scale = Vector3.One / BuildingState.FieldMeters, Visible = false };
        void Line(Vector3 a, Vector3 b, float r, Color c)
        {
            var y = (b - a).Normalized();
            var x = y.Cross(Vector3.Right).LengthSquared() > 0.01f ? y.Cross(Vector3.Right).Normalized() : y.Cross(Vector3.Back).Normalized();
            rod.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = r * 0.6f, BottomRadius = r, Height = a.DistanceTo(b), RadialSegments = 6, Rings = 0 },
                Transform = new Transform3D(new Basis(x, y, x.Cross(y)), (a + b) / 2f), MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.9f },
            });
        }
        var tip = new Vector3(0.12f, 0.95f, -0.95f);
        Line(new Vector3(0.16f, 0.32f, -0.12f), tip, 0.016f, new Color(0.5f, 0.35f, 0.18f));
        Line(tip, tip with { Y = -0.45f, Z = -1.0f }, 0.005f, new Color(0.92f, 0.92f, 0.88f));
        rod.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.04f, Height = 0.08f, RadialSegments = 8, Rings = 4 }, Position = tip with { Y = -0.45f, Z = -1.0f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.2f, 0.15f) } });
        return rod;
    }

    /// <summary>Wo er genau steht oder liegt: auf dem Bett, neben dem Gestell, um den Steinkreis herum statt darin.</summary>
    private static (Vector3 Pos, float? BedYaw) PlaceAt(Sim.Core.World w, Foermling f, Vector3 pos)
    {
        if (Seat(w, f) is { } fire) return (AtFire(w, FireSeats.CenterOf(w, fire).Origin, FireSeats.Position(w, fire, f.Seat)), null);
        if (w.Building.CraftAt(f.Field) is not { } site) return (pos, null);
        if (f.AtSpot && f.Action == ActionKind.Sleep && w.Building.SpotById(f.UseSpot) is { Kind: SpotKind.Bed } bed)
        {
            float soft = bed.Site.Parts.Where(p => bed.Shape.Parts.Contains(p.Id)).Select(p => p.Top).DefaultIfEmpty(0f).Average();
            var middle = bed.Shape.Center with { Y = Mathf.Lerp(bed.Shape.Center.Y, soft, 0.8f) };
            if (bed.Shape.Double)
            {
                int side = f.BedSide;
                // nach dem Laden kennen beide noch keine Seite
                if (w.Village.Members.Exists(m => m != f && m.Alive && m.AtSpot && m.Action == ActionKind.Sleep && m.UseSpot == bed.Id && m.BedSide == side && m.Id < f.Id)) side = 1 - side;
                var across = new System.Numerics.Vector3(-Mathf.Sin(bed.Shape.Angle), 0, Mathf.Cos(bed.Shape.Angle));
                middle += across * ((side == 0 ? -0.5f : 0.5f) * Foermling.BodyHeight * 0.55f);
            }
            var at = Observer.InWorld(w, bed.Site, middle);
            return (at, Mathf.Atan2(-Mathf.Cos(bed.Shape.Angle), -Mathf.Sin(bed.Shape.Angle)));
        }
        if (AnglesAt(w, f) is { } jetty)
            return (Observer.InWorld(w, jetty.Site, jetty.Shape.Center), Mathf.Atan2(-Mathf.Cos(jetty.Shape.Angle), -Mathf.Sin(jetty.Shape.Angle)));
        foreach (var s in site.Spots)
        {
            if (s.Kind is SpotKind.Bed or SpotKind.Pen or SpotKind.Jetty) continue;
            // aus dem Steinkreis und unter der Stange heraus, an den Rand
            var c = Observer.InWorld(w, site, s.Shape.Center with { Y = 0 });
            float keep = ((s.Kind == SpotKind.Fireplace ? s.Shape.Size + 0.25f : 0.3f) + Foermling.BodyHeight * 0.5f) / BuildingState.FieldMeters;
            var away = (pos - c) with { Y = 0 };
            if (away.Length() < keep) pos += (away.Length() > 0.01f ? away.Normalized() : Vector3.Right) * (keep - away.Length());
        }
        return (pos, null);
    }

    /// <summary>Knete: Er duckt sich und wird schmal, wo es eng ist, und federt danach wackelnd zurück.</summary>
    private static Basis Squeezed(Sim.Core.World w, Foermling? f, Figure fig, Vector3 pos, bool sleeping, float dt, CraftSite? probe = null)
    {
        var fit = Knete.Squeeze.None;
        if (!sleeping && (f == null ? probe : w.Building.CraftAt(f.Field)) is { } site)
        {
            var at = (pos - Observer.InWorld(w, site, default)) * BuildingState.FieldMeters;
            fit = Knete.Fit(site.Parts, new System.Numerics.Vector3(at.X, at.Y, at.Z), Foermling.BodyHeight, Foermling.BodyHeight * 0.42f);
        }
        if (fit.Narrow < 0.98f) fig.Side = new Vector3(fit.Side.X, 0, fit.Side.Z);
        Spring(ref fig.Tall, ref fig.TallSpeed, fit.Tall, dt);
        Spring(ref fig.Narrow, ref fig.NarrowSpeed, fit.Narrow, dt);
        if (Mathf.Abs(fig.Tall - 1f) < 0.002f && Mathf.Abs(fig.Narrow - 1f) < 0.002f) return Basis.Identity;
        var (up, across, along) = Knete.Shape(fig.Tall, fig.Narrow);
        var turn = new Basis(fig.Side, Vector3.Up, fig.Side.Cross(Vector3.Up));
        return turn * Basis.FromScale(new Vector3(across, up, along)) * turn.Transposed();
    }

    private static void Spring(ref float x, ref float v, float goal, float dt)
    {
        // in kleinen Schritten, sonst schaukelt es sich bei wenigen Bildern je Sekunde auf
        for (int i = 0; i < 4; i++)
        {
            v += ((goal - x) * 160f - v * 9f) * dt / 4f;
            x = Mathf.Clamp(x + v * dt / 4f, 0.35f, 1.3f);
        }
    }

    /// <summary>Für Bildprüfungen: Figuren verschiedener Größe (m) mit Schild an festen Stellen in frei Gebautem.</summary>
    public void SizeProbe(CraftSite site, IEnumerable<(Vector3 At, float Size, string Text)> figures)
    {
        var w = _host.Sim.World;
        var model = w.Village.Members.First(m => !m.IsPlayer);
        float normal = Foermling.BodyHeight;
        foreach (var (at, size, text) in figures)
        {
            Foermling.BodyHeight = size;
            var fig = Create(model);
            fig.Root.Position = Observer.InWorld(w, site, new System.Numerics.Vector3(at.X, at.Y, at.Z));
            var fit = Basis.Identity;
            for (int i = 0; i < 200; i++) fit = Squeezed(w, null, fig, fig.Root.Position, false, 0.05f, site); // bis es nicht mehr federt
            fig.Body.Basis = fit * new Basis(Vector3.Up, Mathf.Pi);
            fig.Bubble.Text = text;
            fig.Bubble.PixelSize = 0.0016f;
            fig.Bubble.Position = new Vector3(0, Height * fit.Scale.Y + 0.06f, 0);
            fig.Bubble.Visible = true;
        }
        Foermling.BodyHeight = normal;
    }

    private Figure Create(Foermling f)
    {
        var fig = new Figure { Root = new Node3D { Name = f.Name } };
        AddChild(fig.Root);
        fig.Body = new Node3D();
        fig.Root.AddChild(fig.Body);

        var color = ColorOf(f);
        var mat = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.8f };
        float h = Height, s1 = h / 0.42f; // Augen und Bündel wachsen mit
        Mesh body = f.Shape switch
        {
            FormShape.Circle => new SphereMesh { Radius = h * 0.42f, Height = h * 0.84f, RadialSegments = 12, Rings = 6 },
            FormShape.Triangle => new CylinderMesh { TopRadius = 0.01f, BottomRadius = h * 0.42f, Height = h, RadialSegments = 3 },
            _ => new BoxMesh { Size = new Vector3(h * 0.7f, h * 0.8f, h * 0.7f) },
        };
        float centerY = f.Shape switch { FormShape.Circle => h * 0.42f, FormShape.Triangle => h * 0.5f, _ => h * 0.4f };
        fig.Body.AddChild(new MeshInstance3D { Mesh = body, MaterialOverride = mat, Position = new Vector3(0, centerY, 0) });

        // Augen nach vorn (-Z)
        var whiteMat = new StandardMaterial3D { AlbedoColor = new Color("#f7f3ea"), Roughness = 0.4f };
        var eyeMat = new StandardMaterial3D { AlbedoColor = new Color("#202020"), Roughness = 0.3f };
        float eyeY = f.Shape == FormShape.Triangle ? h * 0.42f : h * 0.5f;
        float eyeZ = f.Shape switch { FormShape.Circle => -h * 0.36f, FormShape.Triangle => -h * 0.2f, _ => -h * 0.36f };
        for (int s = -1; s <= 1; s += 2)
        {
            float r = EyeRadius;
            var white = new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = 2f * r, RadialSegments = 10, Rings = 5 }, MaterialOverride = whiteMat, Position = new Vector3(s * r * 1.02f, eyeY, eyeZ) };
            var pupil = new MeshInstance3D { Mesh = new SphereMesh { Radius = r * 0.6f, Height = r * 1.2f, RadialSegments = 10, Rings = 5 }, MaterialOverride = eyeMat, Position = new Vector3(0, 0, -r * PupilOut) };
            white.AddChild(pupil);
            fig.Body.AddChild(white);
            fig.Eyes.Add((white, pupil));
        }

        // Getragenes: ein Bündel auf dem Kopf
        fig.Load = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.16f, 0.1f, 0.16f) * s1 },
            MaterialOverride = new StandardMaterial3D { Roughness = 0.9f },
            Position = new Vector3(0, h + 0.07f * s1, 0), Visible = false,
        };
        fig.Body.AddChild(fig.Load);

        if (f.IsPlayer)
            fig.Root.AddChild(new MeshInstance3D
            {
                Mesh = new PrismMesh { Size = new Vector3(0.12f, 0.16f, 0.12f) },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.85f, 0.35f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                Position = new Vector3(0, h + 0.3f, 0), RotationDegrees = new Vector3(180, 0, 0),
            });

        fig.Bubble = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 36, OutlineSize = 10, PixelSize = 0.004f,
            Modulate = new Color(1, 1, 1), OutlineModulate = new Color(0.1f, 0.1f, 0.1f, 0.8f),
            Position = new Vector3(0, h + (f.IsPlayer ? 0.5f : 0.3f), 0), NoDepthTest = true, Visible = false,
        };
        fig.Root.AddChild(fig.Bubble);
        fig.Image = new Sprite3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize = 0.0036f, NoDepthTest = true, Visible = false, Shaded = false,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps, RenderPriority = 1,
            Offset = new Vector2(0, PictureBubble.Pixels / 2f), Position = new Vector3(0, h * 0.95f + (f.IsPlayer ? 0.3f : 0f), 0),
        };
        fig.Root.AddChild(fig.Image);
        return fig;
    }
}
