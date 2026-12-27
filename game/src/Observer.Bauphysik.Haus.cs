using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;

namespace Kringelheim.Game;

/// <summary>
/// Versuch „Schlafplatz“, Schritt 1 aus docs/plan-schlafplatz-und-haus.md: Äste eingraben, in Gabeln legen, anlehnen.
/// Frage: Bekommt man leicht ein stabiles Gerüst hin, und fällt ein schlechtes lustig um?
/// Eingraben (Adrian, 23.12.2026: „Stöckchen so über den Boden hält und dann Leertaste drückt“): Leertaste gräbt das untere
/// Ende des gehaltenen Stocks ein Stück ein, so schräg, wie man ihn hält; das Mausrad stellt die Tiefe nach. Der Boden hält ihn wie eine weiche Fassung: eine Feder hält den Eintrittspunkt im Loch und die Richtung, aber
/// nur bis zu einer Grenze, die mit der Tiefe wächst. Mehr Last drückt ihn schief, kippt er zu weit, fällt er heraus.
/// Nur Darstellung und Gefühl: Die Simulation kennt den Versuch nicht.
/// </summary>
public partial class Observer
{
    /// <summary>Alle Stellgrößen des Gerüstbaus an einer Stelle.</summary>
    private static class Gerüst
    {
        /// <summary>Leertaste: so tief gräbt sie das untere Ende ein (m), in so vielen Sekunden.</summary>
        public static float DigDepth = 0.2f, DigTime = 0.25f;
        /// <summary>Leertaste geht, wenn das untere Ende höchstens so hoch über dem Boden ist (m) …</summary>
        public static float DigReach = 0.4f;
        /// <summary>… und es klar tiefer liegt als das obere: Neigung mindestens so viel Grad gegen die Waagrechte.</summary>
        public static float DigMinSlope = 15f;
        /// <summary>Mausrad an einem steckenden Stock: so viel tiefer oder höher je Raste (m).</summary>
        public static float DepthStep = 0.05f;
        /// <summary>Tiefste Steckung (m) und höchstens dieser Anteil der Stocklänge.</summary>
        public static float MaxDepth = 0.4f, MaxDepthShare = 0.3f;
        /// <summary>Bis zu dieser Neigung (Grad gegen die Senkrechte) gilt ein Stock als aufrecht: seine Drehung um die eigene Achse wird gehalten.</summary>
        public static float MaxInsertTilt = 35f;
        /// <summary>Umschalt+Rad an einem aufrecht gehaltenen Stock: so viel Grad dreht eine Raste ihn um die eigene Achse.</summary>
        public static float TwistStep = 20f;
        /// <summary>Drehung halten: so schnell (1/s) holt der Stock einen Winkelfehler um die eigene Achse auf, höchstens TwistMaxSpin rad/s.</summary>
        public static float TwistRate = 8f, TwistMaxSpin = 4f;
        /// <summary>Steckend gehalten folgt das obere Ende der Maus, höchstens so schräg (Grad gegen die Senkrechte).</summary>
        public static float MaxPivot = 75f; // = 90° − DigMinSlope: so schräg, wie man eingraben kann
        /// <summary>Eigenfrequenz (1/s), mit der der Boden den Eintrittspunkt im Loch hält.</summary>
        public static float HoldFrequency = 30f;
        /// <summary>Eigenfrequenz (1/s), mit der der Boden die Richtung hält (bezogen aufs Kippen um das Loch).</summary>
        public static float TiltFrequency = 28f;
        /// <summary>Mindestmasse (kg) und Mindest-Trägheit (kg·m²) für die Härte der Fassung: auch ein leichter Stock trägt Last.</summary>
        public static float HoldMass = 8f, TiltInertia = 5f;
        /// <summary>Dämpfungsgrad beider Federn.</summary>
        public static float Damping = 1.0f; // implizit gelöst: auch kritisch gedämpft stabil
        /// <summary>Durchläufe je Schritt, in denen Loch und Richtung gemeinsam gelöst werden.</summary>
        public static int Iterations = 4;
        /// <summary>Größtes Moment (Nm), das der Boden hält: Grund + Faktor · Tiefe². Mehr drückt den Stock schief.</summary>
        public static float TorqueBase = 1.5f, TorquePerDepth2 = 4200f; // Äste stehen 2 m hoch: mehr Hebel als die alten Gabeln
        /// <summary>Herausreißen: Weicht der Eintrittspunkt weiter als Grund + Faktor · Tiefe aus dem Loch, ist der Stock heraus.</summary>
        public static float RipBase = 0.04f, RipPerDepth = 0.25f;
        /// <summary>Kippt ein steckender Stock weiter als das (Grad gegen die Senkrechte), fällt er heraus.</summary>
        public static float FallTilt = 80f; // flacher als 90° − DigMinSlope: auch schräg Eingegrabenes bleibt stecken
        /// <summary>Drehung um die eigene Achse: so viel bleibt je Physikschritt übrig (der Boden bremst das Drehen).</summary>
        public static float SpinKeep = 0.8f;
        /// <summary>Unter diesem Tempo (m/s, rad/s) dämpft der Boden einen steckenden Stock stark: so viel bleibt je Physikschritt.</summary>
        public static float QuietSpeed = 0.3f, QuietSpin = 0.8f, QuietKeep = 0.85f;
        /// <summary>Ruht ein steckender Stock so lange (s), schläft er bis zum nächsten Stoß.</summary>
        public static float SleepAfter = 0.6f;
        /// <summary>Ruht alles so lange (s) und hält niemand etwas, schläft der ganze Bau bis zum nächsten Stoß.</summary>
        public static float AllSleepAfter = 0.8f;
        /// <summary>Als ruhig gilt, was langsamer ist (m/s, rad/s): Kontakte und Fassungen zittern sonst leise weiter.</summary>
        public static float StillSpeed = 0.1f, StillSpin = 0.7f;
        /// <summary>Durchscheinende Teile: Deckkraft.</summary>
        public static float SeeThrough = 0.28f;
        /// <summary>Durchscheinend wird, was so nah (m) am Blick auf das gehaltene oder überfahrene Teil liegt.</summary>
        public static float SeeRadius = 0.18f;
    }

    private const uint FloorLayer = 1, PieceLayer = 2;

    // ---------------- Teile ----------------

    /// <summary>
    /// Stock aus geraden Stücken (Schaft, beim Ast Gabel und Abgänge): Jedes Stück ist ein sechskantiges Prisma, im Mesh und
    /// als eigene Kollisionsform, sodass andere Äste in Gabel und Abgängen liegen bleiben. Die Schaftenden liegen bei
    /// x = ±len/2 auf der x-Achse.
    /// </summary>
    private Piece MakeRod(float len, float mass, List<(Vector3 From, Vector3 To, float R)> segs, Color color, bool fork = false)
    {
        var body = new RigidBody3D
        {
            Mass = mass, ContinuousCd = true, ContactMonitor = true, MaxContactsReported = 4, CanSleep = true,
            LinearDamp = 0.3f, AngularDamp = 1.5f,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.9f, Bounce = 0.02f },
        };
        var mesh = new SurfaceTool();
        var line = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        line.Begin(Mesh.PrimitiveType.Triangles);
        var all = new List<Vector3>();
        foreach (var (a, b, sr) in segs)
        {
            var d = b - a;
            float l = d.Length();
            var y = d / l;
            var x = Mathf.Abs(y.Y) < 0.95f ? y.Cross(Vector3.Up).Normalized() : y.Cross(Vector3.Right).Normalized();
            var z = x.Cross(y);
            var basis = new Basis(x, y, z);
            var mid = (a + b) / 2f;
            mesh.AppendFrom(BauTeile.Stick(l + sr * 0.6f, sr), 0, new Transform3D(basis, mid)); // etwas länger: keine Lücken an Knicken
            // Umriss: etwas dicker und länger, nach innen gekehrt
            line.AppendFrom(new CylinderMesh { TopRadius = sr * 1.25f, BottomRadius = sr * 1.4f, Height = l + 0.02f, RadialSegments = 6, Rings = 1 }, 0, new Transform3D(basis, mid));
            var pts = Enumerable.Range(0, 12).Select(n =>
            {
                float ang = n * Mathf.Pi / 3f;
                return (n < 6 ? a : b) + x * (sr * Mathf.Cos(ang)) + z * (sr * Mathf.Sin(ang));
            }).ToArray();
            body.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = pts } });
            all.AddRange(pts);
        }
        var mat = new StandardMaterial3D { AlbedoColor = color, Roughness = 1f };
        var p = Finish(body, mesh.Commit(), mat, all.ToArray(), true, line.Commit());
        // Schwerpunkt aus den Stücken (Volumen × Mitte): hier gefasst hängt der Stock waagrecht
        float vol = 0f;
        var sum = Vector3.Zero;
        foreach (var (a, b, sr) in segs) { float v = sr * sr * (b - a).Length(); vol += v; sum += (a + b) / 2f * v; }
        p.Com = sum / vol;
        p.Length = len;
        p.Radius = segs[0].R;
        p.IsFork = fork;
        p.Segs = segs;
        return p;
    }

    private static float Rnd(Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

    /// <summary>
    /// Ast (Adrian: „einen Ast, der so unregelmäßig, so leicht V-förmig sich verhält … mit ein paar Abgängen“): 2–2,6 m,
    /// leicht gebogen, oben (+x) eine V-Gabel, dazu 0–3 kurze Abgänge. Von hübsch und gerade bis krumm und sperrig.
    /// </summary>
    private Piece MakeBranch(Random rng)
    {
        float q = (float)rng.NextDouble(); // 0 hübsch … 1 sperrig
        float len = Rnd(rng, 2.0f, 2.6f);
        float r = Rnd(rng, 0.036f, 0.048f);
        // Schaft: Enden auf der x-Achse, dazwischen leicht gebogen (an den Enden flach, damit er gerade im Loch steckt)
        const int n = 6;
        float bend = 0.02f + 0.11f * q;
        float phi = Rnd(rng, 0f, Mathf.Tau);
        var dir = new Vector3(0, Mathf.Cos(phi), Mathf.Sin(phi));
        var pts = new Vector3[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float s = Mathf.Sin(Mathf.Pi * t);
            var jitter = i == 0 || i == n ? Vector3.Zero : new Vector3(0, Rnd(rng, -1f, 1f), Rnd(rng, -1f, 1f)) * (0.025f * q);
            pts[i] = new Vector3(-len / 2 + len * t, 0, 0) + dir * (bend * s * s) + jitter;
        }
        var segs = new List<(Vector3, Vector3, float)>();
        for (int i = 0; i < n; i++) segs.Add((pts[i], pts[i + 1], r * (1f - 0.3f * i / n)));
        // Gabel: zwei Zinken in der x-y-Ebene, ungleich lang und gespreizt
        var crotch = pts[n];
        float pr = r * 0.72f;
        for (int k = 0; k < 2; k++)
        {
            float spread = Mathf.DegToRad(Rnd(rng, 20f, 38f + 10f * q));
            float l = Rnd(rng, 0.24f, 0.42f);
            var d = new Vector3(Mathf.Cos(spread), (k == 0 ? 1 : -1) * Mathf.Sin(spread), Rnd(rng, -0.12f, 0.12f) * q).Normalized();
            segs.Add((crotch, crotch + d * l, pr));
        }
        // Abgänge: in der Schaftmitte, schräg nach oben (zur Gabel hin) in alle Richtungen
        int stubs = Mathf.Clamp((int)Mathf.Round(q * 3f + Rnd(rng, -0.4f, 0.6f)), 0, 3);
        for (int k = 0; k < stubs; k++)
        {
            float t = Rnd(rng, 0.35f, 0.7f);
            float fi = t * n;
            int i0 = Mathf.Min((int)fi, n - 1);
            var at = pts[i0].Lerp(pts[i0 + 1], fi - i0);
            float a = Rnd(rng, 0f, Mathf.Tau);
            float tilt = Mathf.DegToRad(Rnd(rng, 30f, 60f));
            var d = new Vector3(Mathf.Cos(tilt), Mathf.Sin(tilt) * Mathf.Cos(a), Mathf.Sin(tilt) * Mathf.Sin(a));
            segs.Add((at, at + d * Rnd(rng, 0.12f, 0.28f), r * 0.55f));
        }
        float mass = segs.Sum(s => Mathf.Pi * s.Item3 * s.Item3 * (s.Item2 - s.Item1).Length()) * 600f;
        float shade = 0.85f + 0.25f * (float)rng.NextDouble();
        var p = MakeRod(len, mass, segs, new Color(0.45f * shade, 0.3f * shade, 0.16f * shade), fork: true);
        p.Crotch = crotch;
        MakeChain(p, p.Body, segs, n, mass); // biegsam: wenige Glieder in einer Kette
        return p;
    }

    // ---------------- Einstecken ----------------

    /// <summary>Das Glied am Schaftende <paramref name="sign"/> (−1: unten am Schaft, +1: an der Gabel); starr: der Körper.</summary>
    private static RigidBody3D EndBody(Piece p, int sign) => p.Chain is { } c ? (sign < 0 ? c.Bodies[0] : c.Bodies[^1]) : p.Body;

    /// <summary>Schaftende in der Welt, im Rahmen seines Glieds.</summary>
    private static Vector3 EndAt(Piece p, int sign) => EndBody(p, sign).GlobalTransform * new Vector3(sign * p.Length / 2, 0, 0);

    /// <summary>Boden unter einem Punkt (nur das Feld, nicht Brett oder Teile): Höhe, oder null.</summary>
    private float? GroundBelow(Vector3 at)
    {
        if (_cam.GetWorld3D().DirectSpaceState.Ray(at + Vector3.Up * 0.3f, at + Vector3.Down * 6f, FloorLayer) is not { } hit) return null;
        var hp = hit.Position - PhysOrigin;
        if (!OnArea(hp, 0.02f)) return null; // nur die Baufläche (auf jeder Höhe, auch unter Wasser)
        return hp.Y + PhysOrigin.Y;
    }

    /// <summary>Mausrad an einem steckenden Stock: tiefer oder höher, ganz hoch ist er wieder frei.</summary>
    /// <returns>true, wenn das Rad dafür verbraucht wurde.</returns>
    private bool WheelInsert(Piece p, float sign)
    {
        if (!p.IsStick || !p.Stuck) return false;
        float max = Mathf.Min(Gerüst.MaxDepth, Gerüst.MaxDepthShare * p.Length);
        p.Depth = Mathf.Clamp(p.Depth - sign * Gerüst.DepthStep, 0f, max);
        if (p.Depth <= 0.001f) Unstick(p, false);
        else UpdateHole(p);
        _heightShownUntil = Now + 1.5;
        return true;
    }

    private sealed class Dig { public Piece Piece = null!; public Vector3 Move; public double Start; public float Done; public Vector3 Hole, Up; public float Depth; public int Sign; }
    private Dig? _dig;

    /// <summary>
    /// Leertaste: Das untere Ende des gehaltenen Stocks gräbt sich ein (kurze Bewegung entlang des Stocks, etwas Erde). Die
    /// Neigung bleibt, wie man ihn hält. Geht es nicht, steht der Grund kurz am Teil.
    /// </summary>
    private void DigIn(Piece p)
    {
        if (_dig != null) return;
        string? why = DigProblem(p, out var lower, out var up, out int sign, out float ground);
        if (why != null) { Note(p, why); return; }
        float gap = lower.Y - ground;
        var entry = lower - up * (gap / up.Y);        // wo die Verlängerung des Stocks den Boden trifft
        float depth = Mathf.Min(Gerüst.DigDepth, Gerüst.MaxDepthShare * p.Length);
        var tip = entry - up * depth;
        EndBody(p, sign).CollisionMask = PieceLayer; // das Glied im Boden stößt nicht mehr an den Boden
        _dig = new Dig { Piece = p, Move = tip - lower, Start = Now, Hole = entry, Up = up, Depth = depth, Sign = sign };
    }

    /// <summary>Warum sich der Stock nicht eingraben lässt, oder null. Liefert das untere Ende, die Richtung nach oben und den Boden.</summary>
    private string? DigProblem(Piece p, out Vector3 lower, out Vector3 up, out int sign, out float ground)
    {
        lower = up = Vector3.Zero; sign = 0; ground = 0;
        if (!p.IsStick) return p.IsLeaves ? "Blätter legt man nur ab" : "Nur Stöcke und Äste lassen sich eingraben";
        if (p.Stuck) return "Steckt schon: Rad stellt die Tiefe nach";
        // eingegraben wird das Ende, das unten ist, auch das mit der Gabel (Adrian, 23.12.2026: keine unnötige Sperre)
        var a = EndAt(p, -1);
        var b = EndAt(p, 1);
        (lower, sign) = a.Y < b.Y ? (a, -1) : (b, 1);
        up = (sign < 0 ? b - a : a - b).Normalized();
        if (Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(up.Y, -1f, 1f))) < Gerüst.DigMinSlope) return "Liegt zu flach: ein Ende tiefer halten";
        if (GroundBelow(lower) is not { } g) return "Nur auf der Baufläche";
        ground = g;
        if (lower.Y - g > Gerüst.DigReach) return $"Zu hoch ({lower.Y - g:0.0} m): mit dem Rad tiefer halten";
        if (_cam.GetWorld3D().DirectSpaceState.Ray(lower + Vector3.Up * 0.02f, new Vector3(lower.X, g - 0.01f, lower.Z), PieceLayer, RidsOf(BodiesOf(p))) != null) return "Da liegt etwas darunter";
        return null;
    }

    /// <summary>Eingraben als kurze Bewegung; am Ende steckt der Stock.</summary>
    private void StepDig()
    {
        if (_dig is not { } d) return;
        var p = d.Piece;
        if (!_pieces.Contains(p)) { _dig = null; return; }
        float f = Mathf.Clamp((float)((Now - d.Start) / Gerüst.DigTime), 0f, 1f);
        var step = d.Move * (f - d.Done);
        d.Done = f;
        ShiftAll(p, step);
        if (_held == p) { _handY += step.Y; _hand += step; }
        if (f < 1f) return;
        _dig = null;
        p.Stuck = true;
        p.BuriedSign = d.Sign;
        p.Axis0 = d.Up;
        p.Hole = d.Hole;
        p.Depth = d.Depth;
        p.Curr = p.Body.GlobalTransform;
        UpdateHole(p);
        Crumbs(d.Hole);
        _heightShownUntil = Now + 1.5;
        _bpShown = "";
    }

    /// <summary>Etwas aufgeworfene Erde beim Eingraben.</summary>
    private void Crumbs(Vector3 at)
    {
        if (_bpView == null) return;
        var dust = new CpuParticles3D
        {
            OneShot = true, Emitting = true, Amount = 16, Lifetime = 0.6f, Explosiveness = 0.85f,
            Mesh = new BoxMesh { Size = new Vector3(0.035f, 0.035f, 0.035f) },
            Direction = Vector3.Up, Spread = 60f, InitialVelocityMin = 0.5f, InitialVelocityMax = 1.1f, Gravity = new Vector3(0, -6f, 0),
            ScaleAmountMin = 0.6f, ScaleAmountMax = 1.3f, Position = at - PhysOrigin + new Vector3(0, 0.02f, 0),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.3f, 0.19f) },
        };
        _bpView.AddChild(dust);
        GetTree().CreateTimer(1.2).Timeout += dust.QueueFree;
    }

    private Piece? _notePiece;

    /// <summary>Kurzer Hinweis am Teil (etwa warum Eingraben nicht geht).</summary>
    private void Note(Piece p, string text)
    {
        _notePiece = p;
        _noteLabel.Text = text;
        _noteUntil = Now + 2.0;
    }

    /// <summary>Stock kommt aus dem Boden; mit <paramref name="pop"/> springt er dabei das steckende Stück heraus.</summary>
    private void Unstick(Piece p, bool pop)
    {
        if (!p.Stuck) return;
        if (pop && p.Depth > 0)
        {
            var up = -p.BuriedSign * EndBody(p, p.BuriedSign).GlobalBasis.X.Normalized();
            ShiftAll(p, up * (p.Depth + 0.01f) + Vector3.Up * 0.01f);
            p.Curr = p.Body.GlobalTransform;
        }
        p.Stuck = false;
        p.Depth = 0f;
        p.FloorPending = true; // Bodenberührung erst wieder, wenn nichts mehr im Boden steckt
        p.HoleMark?.QueueFree();
        p.HoleMark = null;
        SetSleeping(p, false);
    }

    /// <summary>Loch und etwas aufgeworfene Erde, je tiefer, desto mehr.</summary>
    private void UpdateHole(Piece p)
    {
        if (_bpView == null) return;
        if (p.HoleMark == null)
        {
            p.HoleMark = new Node3D();
            p.HoleMark.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 0.01f, RadialSegments = 12, Rings = 1 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.11f, 0.07f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Name = "Loch",
            });
            p.HoleMark.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.6f, OuterRadius = 1f, Rings = 12, RingSegments = 6 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.4f, 0.29f, 0.18f), Roughness = 1f },
                Name = "Erde",
            });
            _bpView.AddChild(p.HoleMark);
        }
        float s = p.Radius * 1.6f + p.Depth * 0.18f;
        p.HoleMark.Position = p.Hole - PhysOrigin + new Vector3(0, 0.012f, 0);
        p.HoleMark.GetNode<MeshInstance3D>("Loch").Scale = new Vector3(s, 1, s);
        p.HoleMark.GetNode<MeshInstance3D>("Erde").Scale = new Vector3(s * 1.5f, 0.15f + p.Depth * 0.6f, s * 1.5f);
    }

    /// <summary>Boden hält steckende Stöcke: Eintrittspunkt im Loch, Richtung mit begrenztem Moment, sonst schief oder heraus.</summary>
    private void ProcessSockets(float dt)
    {
        foreach (var p in _pieces)
        {
            if (p.FloorPending && !p.Stuck)
            {
                float lowest = BodiesOf(p).Min(b => { var t = b.GlobalTransform; return p.Points.Min(pt => (t * pt).Y); }) - PhysOrigin.Y;
                // Boden unter dem Teil (Felder haben verschiedene Höhen: Wasserbau)
                float ground = (GroundBelow(p.Body.GlobalPosition) is { } g ? g - PhysOrigin.Y : MinFieldY);
                if (lowest > ground - 0.005f) { p.FloorPending = false; foreach (var b in BodiesOf(p)) b.CollisionMask = FloorLayer | PieceLayer; }
            }
            if (!p.Stuck || p.Body.Freeze) continue;
            var body = EndBody(p, p.BuriedSign); // das Glied im Boden (mit der Gabel nach unten das obere Ende der Kette)
            bool held = p == _held;
            if (body.Sleeping && !held)
            {
                // Ganzer Ast schläft: nichts zu tun. Ein Glied wach (eine Bindung zieht daran): Der Boden hält den ganzen Ast
                if (Asleep(p)) continue;
                SetSleeping(p, false);
            }

            var tr = body.GlobalTransform;
            var axis = tr.Basis.X.Normalized();
            var up = -p.BuriedSign * axis;
            var tip = tr * new Vector3(p.BuriedSign * p.Length / 2, 0, 0);
            var entry = tip + up * p.Depth;
            var com = body.GlobalPosition;
            float m = MassOf(p);

            if (held) p.Axis0 = up; // gehalten bestimmt die Hand die Richtung, der Boden hält nur das Loch
            // Kippt er zu weit, fällt er heraus
            float tilt = Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(up.Y, -1f, 1f)));
            if (tilt > Gerüst.FallTilt) { Unstick(p, true); continue; }

            // Eintrittspunkt im Loch halten; reißt er seitlich oder nach oben zu weit aus, ist der Stock heraus. Nach unten
            // ist Spiel: Jede Raste lässt den Stock erst ein Stück tiefer rutschen.
            var err = p.Hole - entry;
            float axial = err.Dot(up);
            float lateral = (err - up * axial).Length();
            float rip = Gerüst.RipBase + Gerüst.RipPerDepth * p.Depth;
            if (lateral > rip || -axial > rip + Gerüst.DepthStep) { Unstick(p, true); continue; }
            // Richtung halten, bis zum Grenzmoment; darüber gibt der Boden nach (der Stock bleibt schief)
            float iEnd = m * p.Length * p.Length / 3f;
            float ka = Mathf.Max(iEnd, Gerüst.TiltInertia) * Gerüst.TiltFrequency * Gerüst.TiltFrequency;
            float cap = Gerüst.TorqueBase + Gerüst.TorquePerDepth2 * p.Depth * p.Depth;
            var e = up.Cross(p.Axis0);
            float sinA = e.Length();
            float ang = Mathf.Asin(Mathf.Min(1f, sinA));
            if (ka * ang > cap && sinA > 1e-5f)
            {
                float keep = cap / ka;
                var perp = (p.Axis0 - up * up.Dot(p.Axis0)).Normalized();
                p.Axis0 = (up * Mathf.Cos(keep) + perp * Mathf.Sin(keep)).Normalized();
                e = up.Cross(p.Axis0);
                sinA = e.Length();
                ang = keep;
            }
            var tiltErr = sinA > 1e-5f ? -e / sinA * ang : Vector3.Zero;
            // Loch und Richtung als weiche Zwangsbedingungen mit implizitem Schritt, gemeinsam in wenigen Durchläufen gelöst:
            // explizite Federkräfte schossen am dünnen Ast in jedem Schritt über (Flattern)
            var sb = new Soft(body);
            // Härte wie bisher (Mindestmasse und -trägheit: ein leichter Ast trägt so viel Last wie ein schwerer), umgerechnet
            // auf die wirksame Masse am Loch und die Trägheit um den Schwerpunkt, mit der die Zwangsbedingung rechnet
            var kHold = sb.KAt(entry);
            float mEff = 3f / Mathf.Max(1e-6f, kHold.Column0.X + kHold.Column1.Y + kHold.Column2.Z);
            float iEff = 2f / Mathf.Max(1e-6f, sb.InvI.Column0.X + sb.InvI.Column1.Y + sb.InvI.Column2.Z - up.Dot(sb.InvI * up));
            float kl = Mathf.Max(m, Gerüst.HoldMass) * Gerüst.HoldFrequency * Gerüst.HoldFrequency;
            var sHold = Softness.Of(Mathf.Sqrt(kl / mEff), Gerüst.Damping, dt);
            var sTilt = Softness.Of(Mathf.Sqrt(ka / iEff), Gerüst.Damping, dt);
            Vector3 accP = Vector3.Zero, accA = Vector3.Zero;
            // biegsamer Ast: der Boden hält die ganze Kette, nicht nur das untere Glied. Gelöst wird am unteren Glied, die
            // Änderung bekommen alle Glieder wie ein starrer Körper (Drehung um das Loch); das Grenzmoment gilt für alle
            float share = p.Chain != null ? Mathf.Clamp(ChainShare(p, body, sb, up), 0.05f, 1f) : 1f;
            var (v0, w0) = (sb.V, sb.W);
            for (int it = 0; it < Gerüst.Iterations; it++)
            {
                SolvePoint(sb, null, entry, p.Hole, Vector3.Zero, sHold, ref accP, float.MaxValue);
                SolveAngle(sb, null, tiltErr, up, sTilt, ref accA, cap * dt * share);
            }
            sb.Write();
            if (p.Chain is { } chain)
            {
                var dW = sb.W - w0;
                var dV = sb.V - v0;
                foreach (var o in chain.Bodies)
                {
                    if (o == body) continue;
                    var oc = new Soft(o);
                    o.AngularVelocity += dW;
                    o.LinearVelocity += dV + dW.Cross(oc.Com - sb.Com);
                }
            }
            var w = body.AngularVelocity;
            var wPerp = w - up * w.Dot(up);
            // um die eigene Achse bremst der Boden (Tempo kürzen ist stabil, ein Bremsmoment am dünnen Stock nicht)
            if (!held) foreach (var b in BodiesOf(p)) { var wb = b.AngularVelocity; b.AngularVelocity = wb - up * (wb.Dot(up) * (1f - Gerüst.SpinKeep)); }
            // fast in Ruhe schluckt der Boden das leise Nachfedern; ein echter Stoß oder Sturz bleibt ungebremst
            if (!held && body.LinearVelocity.Length() < Gerüst.QuietSpeed && body.AngularVelocity.Length() < Gerüst.QuietSpin)
            {
                foreach (var b in BodiesOf(p)) { b.LinearVelocity *= Gerüst.QuietKeep; b.AngularVelocity *= Gerüst.QuietKeep; }
            }

            // ruht er, schläft er bis zum nächsten Stoß: kein Zittern
            if (!held && !_noSleep && body.LinearVelocity.Length() < 0.03f && body.AngularVelocity.Length() < 0.15f)
            {
                if (p.StillSince < 0) p.StillSince = Now;
                else if (Now - p.StillSince > Gerüst.SleepAfter) { SetSleeping(p, true); p.StillSince = -1; }
            }
            else p.StillSince = -1;
        }
    }

    /// <summary>Anteil des unteren Glieds an der Trägheit der ganzen Kette quer zur Achse (um seinen Schwerpunkt).</summary>
    private static float ChainShare(Piece p, RigidBody3D baseBody, Soft baseSoft, Vector3 up)
    {
        var u = up.Cross(Mathf.Abs(up.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
        float Ib(Soft s) => 1f / Mathf.Max(1e-6f, u.Dot(s.InvI * u));
        float own = Ib(baseSoft);
        float all = own;
        foreach (var b in p.Chain!.Bodies)
        {
            if (b == baseBody) continue;
            var s = new Soft(b);
            var d = s.Com - baseSoft.Com;
            all += Ib(s) + b.Mass * (d - u * d.Dot(u)).LengthSquared();
        }
        return own / all;
    }

    private double _allStillSince = -1;

    /// <summary>
    /// Ruhe für den ganzen Bau: Bewegt sich nichts mehr merklich und hält niemand etwas, schlafen alle Teile auf einmal.
    /// Jolt weckt sie bei der nächsten Berührung; bis dahin zittert nichts und nichts kriecht.
    /// </summary>
    private void SettleAll()
    {
        if (_held != null || _noSleep)
        {
            _allStillSince = -1;
            foreach (var p in _pieces) p.RestlessSince = -1;
            return;
        }
        Piece? bad = null;
        float badExcess = -1f;
        foreach (var p in _pieces)
        {
            if (IsStill(p)) { p.RestlessSince = -1; continue; }
            if (p.RestlessSince < 0) p.RestlessSince = Now;
            float excess = Excess(p);
            if (excess > badExcess) { badExcess = excess; bad = p; }
        }
        if (bad != null)
        {
            _allStillSince = -1;
            _restless = RestlessReport(bad);
            return;
        }
        if (_pieces.All(Asleep)) return;
        if (_allStillSince < 0) { _allStillSince = Now; return; }
        if (Now - _allStillSince < Gerüst.AllSleepAfter) return;
        foreach (var p in _pieces) SetSleeping(p, true);
        _settleCount++;
    }

    /// <summary>Grenzen (m/s, rad/s) der Ruheprüfung. Steckende zeigen im Tempo die Korrektur des Lochs je Schritt (ein langer Pfahl mehr), darum gilt für sie die doppelte Grenze.</summary>
    private static (float V, float W) StillLimits(Piece p) => (Gerüst.StillSpeed * (p.Stuck ? 2f : 1f), Gerüst.StillSpin);

    /// <summary>Still genug zum Einschlafen?</summary>
    private bool IsStill(Piece p) => Asleep(p) || p.Body.Freeze || Motion(p) is var m && m.V < StillLimits(p).V && m.W < StillLimits(p).W;

    /// <summary>Wie oft ein Teil die Ruhegrenze überschreitet (1 = genau an der Grenze); Grundlage, das unruhigste Teil zu finden.</summary>
    private static float Excess(Piece p)
    {
        var m = Motion(p);
        var lim = StillLimits(p);
        return Mathf.Max(m.V / lim.V, m.W / lim.W);
    }

    /// <summary>
    /// Diagnose des unruhigsten Teils mit genau den Größen der Ruheprüfung (<see cref="IsStill"/> → <see cref="Motion"/>
    /// über alle Teilkörper, nicht nur den Hauptkörper): Bauteil-ID, unruhigster Teilkörper (0 = Hauptkörper), größte
    /// lineare und Winkelgeschwindigkeit, beide Grenzen und Dauer seit Überschreiten der Grenze.
    /// </summary>
    private string RestlessReport(Piece bad)
    {
        var (v, w) = Motion(bad);
        var (vLim, wLim) = StillLimits(bad);
        var bodies = bad.Chain?.Bodies;
        int n = bodies?.Length ?? 1;
        int worst = 0;
        float worstExcess = -1f;
        for (int i = 0; i < n; i++)
        {
            var b = bodies != null ? bodies[i] : bad.Body;
            float excess = Mathf.Max(b.LinearVelocity.Length() / vLim, b.AngularVelocity.Length() / wLim);
            if (excess > worstExcess) { worstExcess = excess; worst = i; }
        }
        string what = bad.IsFork ? "gabel" : bad.IsStick ? $"stock {bad.Length:0.0}" : "stein";
        return $"{what} steckt {bad.Stuck} Id {bad.Id} teilkörper {worst}/{n} v {v:0.00} (Grenze {vLim:0.00}) w {w:0.00} (Grenze {wLim:0.00}) über Grenze seit {Now - bad.RestlessSince:0.0} s";
    }

    private int _settleCount;
    private string _restless = "";

    // ---------------- Aufrecht halten und gerade stecken ----------------

    private bool _twistActive;     // aufrecht gehaltener Stock: Drehung um die eigene Achse wird gehalten
    private Vector3 _twistRef;     // Soll-Richtung der lokalen z-Achse (waagrecht)

    /// <summary>Hält die Drehung eines aufrecht gehaltenen Stocks fest (Schlafplatz-Versuch).</summary>
    /// <returns>true, solange der Stock aufrecht gehalten wird.</returns>
    private bool UprightHold(Piece h)
    {
        var body = h.Body;
        var ax = body.GlobalBasis.X.Normalized();
        bool upright = h.IsStick && h.Length >= 1f
            && Mathf.RadToDeg(Mathf.Acos(Mathf.Abs(ax.Y))) < Gerüst.MaxInsertTilt;
        var z = Flat(body.GlobalBasis.Z);
        if (!upright || z.Length() < 0.2f) { _twistActive = false; return upright; }
        z = z.Normalized();
        if (!_twistActive) { _twistActive = true; _twistRef = z; }
        var up = ax.Y >= 0 ? ax : -ax;
        float err = z.SignedAngleTo(_twistRef, Vector3.Up);
        var w = body.AngularVelocity;
        float spin = Mathf.Clamp(err * Gerüst.TwistRate, -Gerüst.TwistMaxSpin, Gerüst.TwistMaxSpin);
        body.AngularVelocity = w - up * w.Dot(up) + up * (spin * Mathf.Sign(up.Y));
        return true;
    }

    /// <summary>
    /// Steckender Stock in der Hand: Die Spitze bleibt im Loch, das obere Ende folgt der Maus (die Hand bewegt sich auf einer
    /// Kugel um das Loch). So richtet man ihn aus, ohne ihn versehentlich herauszureißen; heraus geht er mit dem Rad.
    /// </summary>
    private void PivotStuck(Piece h, Vector3 grab, Vector3 way)
    {
        float l = Mathf.Max(0.1f, (grab - h.Hole).Length());
        // Die Maus schiebt einen Zielpunkt waagrecht in der Höhe, in der man den Stock gefasst hat (dieselbe Richtungsregel wie
        // beim freien Teil: rechts ist rechts, hoch ist von der Kamera weg); auf die Kugel um das Loch gebracht ist er die
        // Hand. Beim Fassen (oder Eingraben) beginnt er am Griff: nichts springt.
        if (_pivotFor != h)
        {
            _pivotFor = h;
            _pivotY = grab.Y;
            _pivotAim = grab;
        }
        _pivotAim += way;
        var dir = (_pivotAim with { Y = _pivotY } - h.Hole).Normalized();
        float max = Mathf.DegToRad(Gerüst.MaxPivot);
        if (Mathf.Acos(Mathf.Clamp(dir.Y, -1f, 1f)) > max && Flat(dir).Length() > 1e-4f)
        {
            dir = (Flat(dir).Normalized() * Mathf.Sin(max) + Vector3.Up * Mathf.Cos(max)).Normalized();
            // am Anschlag bleibt das Ziel am Rand stehen: zurück geht es sofort, nicht erst nach dem überzähligen Weg
            if (dir.Y > 0.05f) _pivotAim = h.Hole + dir * ((_pivotY - h.Hole.Y) / dir.Y);
        }
        _hand = h.Hole + dir * l;
        _handY = _hand.Y - PhysOrigin.Y;
    }

    private Piece? _pivotFor;       // für diesen steckenden Stock gilt die Zieh-Ebene
    private float _pivotY;
    private Vector3 _pivotAim;

    // ---------------- Sicht: Durchscheinendes ----------------

    private readonly HashSet<Piece> _seeThrough = new();
    private (Piece?, Vector3, Transform3D, int) _seeKey;

    private bool AnyAwake()
    {
        foreach (var p in _pieces)
            if (!p.Body.Freeze && !Asleep(p)) return true;
        return false;
    }

    /// <summary>Teile zwischen Kamera und gehaltenem (oder überfahrenem) Teil werden durchscheinend.</summary>
    private void UpdateSeeThrough()
    {
        Vector3 target;
        Piece? self = _held ?? _hovered;
        if (_held != null) target = _held.Body.GlobalTransform * _grabLocal;
        else if (_hovered != null && PieceHit(_scriptMouse ?? GetViewport().GetMousePosition()) is { } hit) target = hit.Point;
        else { _seeThrough.Clear(); _seeKey = default; return; }
        // gleiche Stelle, gleicher Blick und nichts in Bewegung: das Ergebnis vom letzten Schritt gilt noch (spart 42 Strahlen)
        var key = (self, (target / 0.002f).Round(), _cam.GlobalTransform, _pieces.Count);
        if (key.Equals(_seeKey) && _held == null && !AnyAwake()) return;
        _seeKey = key;
        _seeThrough.Clear();
        var toCam = _cam.GlobalBasis.Z.Normalized();
        var side = _cam.GlobalBasis.X.Normalized();
        var lift = _cam.GlobalBasis.Y.Normalized();
        var space = _cam.GetWorld3D().DirectSpaceState;
        for (int n = 0; n < 7; n++)
        {
            var off = n == 0 ? Vector3.Zero : (side * Mathf.Cos(n * Mathf.Tau / 6f) + lift * Mathf.Sin(n * Mathf.Tau / 6f)) * Gerüst.SeeRadius;
            var from = target + off + toCam * 0.04f;
            var exclude = new List<Rid>();
            if (self != null) foreach (var b in BodiesOf(self)) exclude.Add(b.GetRid());
            for (int k = 0; k < 6; k++)
            {
                if (space.Ray(from, from + toCam * 30f, PieceLayer, exclude) is not { } h) break;
                var col = h.Collider;
                var p = _pieces.FirstOrDefault(x => x.Body == col || x.Chain != null && x.Chain.Bodies.Contains(col));
                if (p == null) break;
                _seeThrough.Add(p);
                foreach (var b in BodiesOf(p)) exclude.Add(b.GetRid());
            }
        }
    }

    private void ApplySeeThrough(Piece p)
    {
        bool see = _seeThrough.Contains(p);
        if (see == p.SeeThrough) return;
        p.SeeThrough = see;
        p.Mat.Transparency = see ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled;
        p.Mat.AlbedoColor = p.Mat.AlbedoColor with { A = see ? Gerüst.SeeThrough : 1f };
        if (p.View.GetChildCount() > 1) p.View.GetChild<MeshInstance3D>(1).Visible = !see;
    }

    // ---------------- Anzeige ----------------

    /// <summary>Was man gerade tun kann (knapp, ohne Regelliste).</summary>
    private string SchlafplatzText()
    {
        int stuck = _pieces.Count(p => p.Stuck);
        string head = stuck > 0 ? $"{stuck} Äste stecken im Boden" + (_lashings.Count > 0 ? $", {_lashings.Count} Bindungen." : ".") : "Bau, was du magst.";
        string now;
        if (_held is { } h)
        {
            if (h.Stuck) now = $"Steckt {h.Depth * 100:0} cm. Maus: ausrichten · Rad: tiefer/höher, ganz hoch: heraus · Umschalt+Rad: drehen";
            else if (h.IsStick && SpaceAction(h).Action == "binden") now = "Leertaste: mit Bast an den anderen Ast binden · Rad: heben/senken";
            else if (h.IsStick && SpaceAction(h).Action == "eingraben") now = "Leertaste: eingraben";
            else if (h.IsStick) now = "An einen Ast halten: Leertaste bindet · unteres Ende über den Boden: Leertaste gräbt ein · Rad: heben/senken · Umschalt+Rad: drehen";
            else now = "Maus: waagrecht schieben · Rad: heben/senken · Umschalt+Rad: drehen · Strg+Rad: kippen";
            now += "\nAuf den Baukasten ziehen: weglegen";
        }
        else now = "Teil aus dem Baukasten aufs Feld ziehen. Klick neben die Fläche: Feld dazu. Q/E dreht die Sicht, mittlere Maustaste ziehen auch frei." + (_lashings.Count > 0 ? "\nRechtsklick auf eine Bindung: lösen" : "") + RowHint();
        if (_row != null) now = "Ziehen: Reihe fortsetzen · Loslassen: setzen · Rechtsklick oder Esc: abbrechen";
        return head + "\n" + now;
    }

    /// <summary>Tiefe am Loch: „steckt 20 cm“, solange man den Stock hält oder überfährt.</summary>
    private bool ShowDepth()
    {
        var p = _held ?? _hovered;
        if (p is not { Stuck: true }) return false;
        _heightLabel.Text = $"steckt {p.Depth * 100:0} cm";
        _heightLabel.Position = p.Hole - PhysOrigin + new Vector3(0, 0.22f, 0);
        _heightLabel.Visible = true;
        return true;
    }
}
