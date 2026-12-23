using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;

namespace Kringelheim.Game;

/// <summary>
/// Versuch „Schlafplatz“, Schritt 1 aus docs/plan-schlafplatz-und-haus.md: Stöcke einstecken, Stangen in Astgabeln auflegen,
/// Stangen anlehnen. Frage: Bekommt man leicht ein stabiles Gerüst hin, und fällt ein schlechtes lustig um?
/// Einstecken: Ein senkrecht gehaltener Stock, dessen Spitze den Boden berührt, dringt mit dem Mausrad je Raste ein Stück in
/// den Boden. Der Boden hält ihn wie eine weiche Fassung: eine Feder hält den Eintrittspunkt im Loch und die Richtung, aber
/// nur bis zu einer Grenze, die mit der Tiefe wächst. Mehr Last drückt ihn schief, kippt er zu weit, fällt er heraus.
/// Nur Darstellung und Gefühl: Die Simulation kennt den Versuch nicht.
/// </summary>
public partial class Observer
{
    private enum BauArt { Feuerstelle, Schlafplatz }

    /// <summary>Alle Stellgrößen des Gerüstbaus an einer Stelle.</summary>
    private static class Gerüst
    {
        /// <summary>So tief dringt ein Stock je Mausrad-Raste ein (m).</summary>
        public static float DepthStep = 0.05f;
        /// <summary>Tiefste Steckung (m) und höchstens dieser Anteil der Stocklänge.</summary>
        public static float MaxDepth = 0.4f, MaxDepthShare = 0.3f;
        /// <summary>Einstecken geht nur, wenn der Stock höchstens so schräg steht (Grad gegen die Senkrechte) …</summary>
        public static float MaxInsertTilt = 35f;
        /// <summary>… und seine Spitze höchstens so hoch über dem Boden ist (m).</summary>
        public static float TouchGap = 0.07f;
        /// <summary>Umschalt+Rad an einem aufrecht gehaltenen Stock: so viel Grad dreht eine Raste ihn um die eigene Achse.</summary>
        public static float TwistStep = 20f;
        /// <summary>Drehung halten: so schnell (1/s) holt der Stock einen Winkelfehler um die eigene Achse auf, höchstens TwistMaxSpin rad/s.</summary>
        public static float TwistRate = 8f, TwistMaxSpin = 4f;
        /// <summary>Strg+Rad an einem steckenden Stock: so viel Grad Schräge je Raste, höchstens MaxLean.</summary>
        public static float LeanStep = 5f, MaxLean = 35f;
        /// <summary>Steckend gerade führen: Liegt die Maus näher als GuideNear (m) an der Stelle über dem Loch, führt die Hand
        /// ganz dorthin; ab GuideFar folgt sie wieder der Maus (dann kann man ihn umdrücken oder herausreißen).</summary>
        public static float GuideNear = 0.35f, GuideFar = 0.75f;
        /// <summary>Hilfe beim Aufrichten: Anteil, um den der Boden die Richtung beim Einstecken und je weiterer Raste zur Senkrechten zieht.</summary>
        public static float StraightenOnInsert = 0.5f, StraightenPerStep = 0.25f;
        /// <summary>Eigenfrequenz (1/s), mit der der Boden den Eintrittspunkt im Loch hält.</summary>
        public static float HoldFrequency = 30f;
        /// <summary>Eigenfrequenz (1/s), mit der der Boden die Richtung hält (bezogen aufs Kippen um das Loch).</summary>
        public static float TiltFrequency = 28f;
        /// <summary>Mindestmasse (kg) und Mindest-Trägheit (kg·m²) für die Härte der Fassung: auch ein leichter Stock trägt Last.</summary>
        public static float HoldMass = 8f, TiltInertia = 5f;
        /// <summary>Dämpfungsgrad beider Federn.</summary>
        public static float Damping = 0.5f; // mehr wird bei der harten Fassung instabil (explizite Kraft je Physikschritt)
        /// <summary>Größtes Moment (Nm), das der Boden hält: Grund + Faktor · Tiefe². Mehr drückt den Stock schief.</summary>
        public static float TorqueBase = 1.5f, TorquePerDepth2 = 2600f;
        /// <summary>Herausreißen: Weicht der Eintrittspunkt weiter als Grund + Faktor · Tiefe aus dem Loch, ist der Stock heraus.</summary>
        public static float RipBase = 0.04f, RipPerDepth = 0.25f;
        /// <summary>Kippt ein steckender Stock weiter als das (Grad gegen die Senkrechte), fällt er heraus.</summary>
        public static float FallTilt = 68f;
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
    private BauArt _bpArt = BauArt.Feuerstelle;
    private Label _bpTitle = null!;

    /// <summary>Läuft gerade der Schlafplatz-Versuch?</summary>
    public bool BauHausAktiv => _bp != null && _bpArt == BauArt.Schlafplatz;

    // ---------------- Teile ----------------

    /// <summary>
    /// Stock aus geraden Stücken (Schaft, bei der Astgabel zwei Zinken): Jedes Stück ist ein sechskantiges Prisma, im Mesh und
    /// als eigene Kollisionsform. Der Schaft liegt entlang x von −len/2 bis +len/2.
    /// </summary>
    private Piece MakeRod(float len, float r, float mass, (Vector3 From, Vector3 To, float R)[] extra, Color color, float linearDamp = 0.3f, float angularDamp = 1.5f)
    {
        var body = new RigidBody3D
        {
            Mass = mass, ContinuousCd = true, ContactMonitor = true, MaxContactsReported = 4, CanSleep = true,
            LinearDamp = linearDamp, AngularDamp = angularDamp,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.9f, Bounce = 0.02f },
        };
        var segs = new List<(Vector3 From, Vector3 To, float R)> { (new Vector3(-len / 2, 0, 0), new Vector3(len / 2, 0, 0), r) };
        segs.AddRange(extra);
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
            mesh.AppendFrom(BauTeile.Stick(l, sr), 0, new Transform3D(basis, mid));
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
        p.Length = len;
        p.Radius = r;
        p.IsFork = extra.Length > 0;
        return p;
    }

    /// <summary>Stock mit Astgabel: Schaft etwa 1,45 m, oben zwei Zinken, in deren Kerbe eine Stange liegen bleibt.</summary>
    private Piece MakeFork(Random rng)
    {
        float len = 1.4f + 0.1f * (float)rng.NextDouble();
        const float r = 0.04f, prong = 0.28f, pr = 0.028f;
        float spread = Mathf.DegToRad(34f + 6f * (float)rng.NextDouble());
        var crotch = new Vector3(len / 2 - 0.04f, 0, 0);
        var up = new Vector3(Mathf.Cos(spread), Mathf.Sin(spread), 0);
        var down = new Vector3(Mathf.Cos(spread), -Mathf.Sin(spread), 0);
        float mass = Mathf.Pi * r * r * len * 600f + 2f * Mathf.Pi * pr * pr * prong * 600f;
        return MakeRod(len, r, mass, new[] { (crotch, crotch + up * prong, pr), (crotch, crotch + down * prong, pr) }, new Color(0.45f, 0.3f, 0.16f));
    }

    /// <summary>Gerade Stange (Holz, frisch geschnitten: etwa 600 kg/m³).</summary>
    private Piece MakePole(float len, float r, Random rng)
    {
        float shade = 0.9f + 0.2f * (float)rng.NextDouble();
        return MakeRod(len, r, Mathf.Pi * r * r * len * 600f, Array.Empty<(Vector3, Vector3, float)>(), new Color(0.42f * shade, 0.27f * shade, 0.14f * shade));
    }

    /// <summary>Teile des Schlafplatzes auf dem Brett: 8 lange Stangen, 4 Astgabeln, 6 kurze Stöcke, 6 Steine.</summary>
    private void LayOutSchlafplatz(Basis padBasis, Vector3 padCenter, Random rng, string[] stoneColors)
    {
        var right = padBasis.X;
        var fwd = padBasis.Z;
        var along = new Basis(fwd, Vector3.Up, -right); // Stab entlang der Brett-Tiefe, rechtshändig
        void Put(Piece piece, Basis b, float x, float y, float z)
        {
            piece.Slot = new Transform3D(b, padCenter + right * x + fwd * z + Vector3.Up * (PadTop + y));
            _bp!.AddChild(piece.Body);
            _bpView!.AddChild(piece.View);
            _pieces.Add(piece);
        }
        for (int i = 0; i < 8; i++) Put(MakePole(2.5f, 0.042f, rng), along, -1.45f + i * 0.13f, 0.05f, 0f);
        // Gabeln flach hinlegen: Zinken waagrecht (lokal y entlang „rechts“)
        var flat = new Basis(fwd, right, Vector3.Up);
        for (int i = 0; i < 4; i++) Put(MakeFork(rng), flat, -0.32f + i * 0.36f, 0.05f, -0.55f);
        for (int i = 0; i < 6; i++) Put(MakePole(1.2f, 0.035f, rng), new Basis(right, Vector3.Up, fwd), 0.1f, 0.04f, 0.5f + i * 0.14f);
        for (int i = 0; i < 6; i++)
        {
            var stone = MakeStone(rng, new Color(stoneColors[i % stoneColors.Length]));
            Put(stone, padBasis, 1.2f, 0.12f, -1.15f + i * 0.46f);
        }
    }

    // ---------------- Einstecken ----------------

    /// <summary>Enden des Schafts in der Welt; bei der Astgabel nur das untere (die Gabel steckt man nicht in den Boden).</summary>
    private static IEnumerable<(Vector3 Pos, int Sign)> InsertEnds(Piece p)
    {
        var tr = p.Body.GlobalTransform;
        yield return (tr * new Vector3(-p.Length / 2, 0, 0), -1);
        if (!p.IsFork) yield return (tr * new Vector3(p.Length / 2, 0, 0), 1);
    }

    /// <summary>Boden unter einem Punkt (nur das Feld, nicht Brett oder Teile): Höhe, oder null.</summary>
    private float? GroundBelow(Vector3 at)
    {
        var q = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 0.3f, at + Vector3.Down * 0.6f, FloorLayer);
        var hit = _cam.GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count == 0) return null;
        var hp = (Vector3)hit["position"] - PhysOrigin;
        if (new Vector2(hp.X, hp.Z).Length() > WorkRadius + 0.02f || hp.Y < -0.02f) return null; // nur die Baufläche
        return hp.Y + PhysOrigin.Y;
    }

    /// <summary>Kann der gehaltene Stock jetzt eingesteckt werden? Liefert das untere Ende und den Boden darunter.</summary>
    private (Vector3 End, int Sign, float Ground)? InsertSpot(Piece p)
    {
        if (!p.IsStick || p.Length < 1f || p.Stuck) return null;
        var ends = InsertEnds(p).ToList();
        var tr = p.Body.GlobalTransform;
        var a = tr * new Vector3(-p.Length / 2, 0, 0);
        var b = tr * new Vector3(p.Length / 2, 0, 0);
        var (lower, sign) = a.Y < b.Y ? (a, -1) : (b, 1);
        if (!ends.Any(e => e.Sign == sign)) return null;
        var up = (sign < 0 ? b - a : a - b).Normalized();
        if (Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(up.Y, -1f, 1f))) > Gerüst.MaxInsertTilt) return null;
        if (GroundBelow(lower) is not { } g) return null;
        return lower.Y - g <= Gerüst.TouchGap ? (lower, sign, g) : null;
    }

    /// <summary>Mausrad am gehaltenen Stock: steckt er oder kann er stecken, geht er tiefer oder kommt heraus.</summary>
    /// <returns>true, wenn das Rad dafür verbraucht wurde.</returns>
    private bool WheelInsert(Piece p, float sign)
    {
        if (_bpArt != BauArt.Schlafplatz || !p.IsStick) return false;
        if (p.Stuck)
        {
            float max = Mathf.Min(Gerüst.MaxDepth, Gerüst.MaxDepthShare * p.Length);
            float before = p.Depth;
            p.Depth = Mathf.Clamp(p.Depth - sign * Gerüst.DepthStep, 0f, max);
            if (sign < 0) p.Axis0 = p.Axis0.Lerp(Vector3.Up, Gerüst.StraightenPerStep).Normalized(); // tiefer drücken richtet etwas auf
            _handY = Mathf.Clamp(_handY + (before - p.Depth), Griff.MinHand, Griff.MaxHand);
            if (p.Depth <= 0.001f) Unstick(p, false);
            else UpdateHole(p);
            _heightShownUntil = Now + 1.5;
            return true;
        }
        if (sign > 0 || InsertSpot(p) is not { } spot) return false;
        var tr = p.Body.GlobalTransform;
        var other = tr * new Vector3(-spot.Sign * p.Length / 2, 0, 0);
        p.Stuck = true;
        p.BuriedSign = spot.Sign;
        // sanfte Hilfe: Der Boden richtet den Stock beim Einstecken halb auf (die Hand hält ihn, bis man loslässt)
        p.Axis0 = (other - spot.End).Normalized().Lerp(Vector3.Up, Gerüst.StraightenOnInsert).Normalized();
        p.Hole = new Vector3(spot.End.X, spot.Ground, spot.End.Z);
        // Spitze sitzt auf dem Boden: der Eintrittspunkt liegt so weit über der Spitze, wie sie schon eingedrungen ist
        p.Depth = Gerüst.DepthStep + Mathf.Max(0f, spot.Ground - spot.End.Y);
        p.Body.CollisionMask = PieceLayer; // der Teil im Boden stößt nicht mehr an den Boden
        _plantLean = Vector3.Zero; // die Hand richtet ihn auf, solange man nichts anderes einstellt
        _handY = Mathf.Clamp(_handY - Gerüst.DepthStep, Griff.MinHand, Griff.MaxHand);
        UpdateHole(p);
        _heightShownUntil = Now + 1.5;
        return true;
    }

    /// <summary>Stock kommt aus dem Boden; mit <paramref name="pop"/> springt er dabei das steckende Stück heraus.</summary>
    private void Unstick(Piece p, bool pop)
    {
        if (!p.Stuck) return;
        if (pop && p.Depth > 0)
        {
            var tr = p.Body.GlobalTransform;
            var up = -p.BuriedSign * tr.Basis.X.Normalized();
            p.Body.GlobalPosition += up * (p.Depth + 0.01f) + Vector3.Up * 0.01f;
            p.Curr = p.Body.GlobalTransform;
        }
        p.Stuck = false;
        p.Depth = 0f;
        p.FloorPending = true; // Bodenberührung erst wieder, wenn nichts mehr im Boden steckt
        p.HoleMark?.QueueFree();
        p.HoleMark = null;
        p.Body.Sleeping = false;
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
                var tr0 = p.Body.GlobalTransform;
                float lowest = p.Points.Min(pt => (tr0 * pt).Y) - PhysOrigin.Y;
                if (lowest > -0.005f) { p.FloorPending = false; p.Body.CollisionMask = FloorLayer | PieceLayer; }
            }
            if (!p.Stuck || p.Body.Freeze) continue;
            var body = p.Body;
            bool held = p == _held;
            if (body.Sleeping && !held) continue;

            var tr = body.GlobalTransform;
            var axis = tr.Basis.X.Normalized();
            var up = -p.BuriedSign * axis;
            var tip = tr * new Vector3(p.BuriedSign * p.Length / 2, 0, 0);
            var entry = tip + up * p.Depth;
            var com = body.GlobalPosition;
            float m = body.Mass;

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
            // Federhärte nach einer Mindestmasse: Die Last der anderen Teile hängt nicht vom Gewicht des Stocks ab
            float wl = Gerüst.HoldFrequency;
            float kl = Mathf.Max(m, Gerüst.HoldMass) * wl * wl;
            var vEntry = body.LinearVelocity + body.AngularVelocity.Cross(entry - com);
            var force = kl * err - 2f * Gerüst.Damping * Mathf.Sqrt(kl * m) * vEntry;
            body.ApplyForce(force, entry - com);

            // Richtung halten, bis zum Grenzmoment; darüber gibt der Boden nach (der Stock bleibt schief)
            float iEnd = m * p.Length * p.Length / 3f;
            float wa = Gerüst.TiltFrequency;
            float ka = Mathf.Max(iEnd, Gerüst.TiltInertia) * wa * wa;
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
            var torque = sinA > 1e-5f ? e / sinA * (ka * ang) : Vector3.Zero;
            var w = body.AngularVelocity;
            var wPerp = w - up * w.Dot(up);
            var damp = -2f * Gerüst.Damping * Mathf.Sqrt(ka * iEnd) * wPerp;
            if (damp.Length() > cap) damp = damp.Normalized() * cap;
            body.ApplyTorque(torque + damp);
            // um die eigene Achse bremst der Boden (Tempo kürzen ist stabil, ein Bremsmoment am dünnen Stock nicht)
            if (!held) body.AngularVelocity = wPerp + up * (w.Dot(up) * Gerüst.SpinKeep);
            // fast in Ruhe schluckt der Boden das leise Nachfedern; ein echter Stoß oder Sturz bleibt ungebremst
            if (!held && body.LinearVelocity.Length() < Gerüst.QuietSpeed && body.AngularVelocity.Length() < Gerüst.QuietSpin)
            {
                body.LinearVelocity *= Gerüst.QuietKeep;
                body.AngularVelocity *= Gerüst.QuietKeep;
            }

            // ruht er, schläft er bis zum nächsten Stoß: kein Zittern
            if (!held && body.LinearVelocity.Length() < 0.03f && body.AngularVelocity.Length() < 0.15f)
            {
                if (p.StillSince < 0) p.StillSince = Now;
                else if (Now - p.StillSince > Gerüst.SleepAfter) { body.Sleeping = true; p.StillSince = -1; }
            }
            else p.StillSince = -1;
        }
    }

    private double _allStillSince = -1;

    /// <summary>
    /// Ruhe für den ganzen Bau: Bewegt sich nichts mehr merklich und hält niemand etwas, schlafen alle Teile auf einmal.
    /// Jolt weckt sie bei der nächsten Berührung; bis dahin zittert nichts und nichts kriecht.
    /// </summary>
    private void SettleAll()
    {
        if (_bpArt != BauArt.Schlafplatz || _held != null) { _allStillSince = -1; return; }
        bool still = _pieces.All(p => p.Body.Sleeping || p.Body.Freeze || (p.Body.LinearVelocity.Length() < Gerüst.StillSpeed && p.Body.AngularVelocity.Length() < Gerüst.StillSpin));
        if (!still)
        {
            _allStillSince = -1;
            var bad = _pieces.First(p => !(p.Body.Sleeping || p.Body.Freeze || (p.Body.LinearVelocity.Length() < Gerüst.StillSpeed && p.Body.AngularVelocity.Length() < Gerüst.StillSpin)));
            _restless = $"{(bad.IsFork ? "gabel" : bad.IsStick ? $"stock {bad.Length:0.0}" : "stein")} steckt {bad.Stuck} v {bad.Body.LinearVelocity.Length():0.00} w {bad.Body.AngularVelocity.Length():0.00}";
            return;
        }
        if (_pieces.All(p => p.Body.Sleeping)) return;
        if (_allStillSince < 0) { _allStillSince = Now; return; }
        if (Now - _allStillSince < Gerüst.AllSleepAfter) return;
        foreach (var p in _pieces) p.Body.Sleeping = true;
        _settleCount++;
    }

    private int _settleCount;
    private string _restless = "";

    // ---------------- Aufrecht halten und gerade stecken ----------------

    private bool _twistActive;     // aufrecht gehaltener Stock: Drehung um die eigene Achse wird gehalten
    private Vector3 _twistRef;     // Soll-Richtung der lokalen z-Achse (waagrecht)
    private Vector3 _plantLean;    // gewollte Schräge eines steckenden Stocks: waagrechter Versatz je Meter Höhe

    /// <summary>Hält die Drehung eines aufrecht gehaltenen Stocks fest (Schlafplatz-Versuch).</summary>
    /// <returns>true, solange der Stock aufrecht gehalten wird.</returns>
    private bool UprightHold(Piece h)
    {
        var body = h.Body;
        var ax = body.GlobalBasis.X.Normalized();
        bool upright = _bpArt == BauArt.Schlafplatz && h.IsStick && h.Length >= 1f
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
    /// Steckender Stock in der Hand: Die Hand führt ihn gerade über das Loch (oder so schräg, wie mit Strg+Rad eingestellt),
    /// solange die Maus in der Nähe bleibt. Zieht man weiter weg, folgt die Hand der Maus und drückt ihn um.
    /// </summary>
    private void GuideStuck(Piece h, Vector3 grab)
    {
        float along = (grab - h.Hole).Length();
        var dir = (Vector3.Up + _plantLean).Normalized();
        var straight = h.Hole + dir * along;
        float dist = Flat(_hand - straight).Length();
        float w = 1f - Mathf.SmoothStep(Gerüst.GuideNear, Gerüst.GuideFar, dist);
        _hand = new Vector3(Mathf.Lerp(_hand.X, straight.X, w), _hand.Y, Mathf.Lerp(_hand.Z, straight.Z, w));
    }

    /// <summary>Strg+Rad an einem steckenden Stock: gezielt schräg stellen, in Blickrichtung oder zurück.</summary>
    private void LeanStuck(float sign)
    {
        var fwd = Flat(-_cam.GlobalBasis.Z).Normalized();
        var lean = _plantLean + fwd * (sign * Mathf.Tan(Mathf.DegToRad(Gerüst.LeanStep)));
        float max = Mathf.Tan(Mathf.DegToRad(Gerüst.MaxLean));
        _plantLean = lean.Length() > max ? lean.Normalized() * max : lean;
        _heightShownUntil = Now + 1.5;
    }

    // ---------------- Sicht: Durchscheinendes ----------------

    private readonly HashSet<Piece> _seeThrough = new();

    /// <summary>Teile zwischen Kamera und gehaltenem (oder überfahrenem) Teil werden durchscheinend.</summary>
    private void UpdateSeeThrough()
    {
        _seeThrough.Clear();
        if (_bpArt != BauArt.Schlafplatz) return;
        Vector3 target;
        Piece? self = _held ?? _hovered;
        if (_held != null) target = _held.Body.GlobalTransform * _grabLocal;
        else if (_hovered != null && PieceHit(_scriptMouse ?? GetViewport().GetMousePosition()) is { } hit) target = hit.Point;
        else return;
        var toCam = _cam.GlobalBasis.Z.Normalized();
        var side = _cam.GlobalBasis.X.Normalized();
        var lift = _cam.GlobalBasis.Y.Normalized();
        var space = _cam.GetWorld3D().DirectSpaceState;
        for (int n = 0; n < 7; n++)
        {
            var off = n == 0 ? Vector3.Zero : (side * Mathf.Cos(n * Mathf.Tau / 6f) + lift * Mathf.Sin(n * Mathf.Tau / 6f)) * Gerüst.SeeRadius;
            var from = target + off + toCam * 0.04f;
            var exclude = new Godot.Collections.Array<Rid>();
            if (self != null) exclude.Add(self.Body.GetRid());
            for (int k = 0; k < 6; k++)
            {
                var q = PhysicsRayQueryParameters3D.Create(from, from + toCam * 30f, PieceLayer);
                q.Exclude = exclude;
                var h = space.IntersectRay(q);
                if (h.Count == 0) break;
                var col = h["collider"].AsGodotObject();
                var p = _pieces.FirstOrDefault(x => x.Body == col);
                if (p == null) break;
                _seeThrough.Add(p);
                exclude.Add(p.Body.GetRid());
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
        string head = stuck > 0 ? $"{stuck} Stöcke stecken im Boden." : "Bau dir ein Gerüst aus Stöcken, Gabeln und Stangen.";
        string now;
        if (_held is { } h)
        {
            if (h.Stuck) now = $"Steckt {h.Depth * 100:0} cm tief. Rad runter: tiefer · Rad hoch: herausziehen · loslassen: stehen lassen";
            else if (InsertSpot(h) != null) now = "Spitze am Boden: Rad runter steckt den Stock ein";
            else if (h.IsStick && h.Length >= 1f) now = "Stock senkrecht über den Boden halten und mit dem Rad absenken, dann steckt er · Umschalt+Rad: drehen";
            else now = "Rad: heben/senken · Umschalt+Rad: drehen · Strg+Rad: kippen";
        }
        else now = "Linke Maustaste halten: greifen. Q/E dreht die Sicht.";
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
