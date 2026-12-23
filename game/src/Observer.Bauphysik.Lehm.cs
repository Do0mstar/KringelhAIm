using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Lehm mit Stroh (Adrian, 23.12.2026: Wände und Böden „mit Lehm und Stroh auffüllen“, „mit Lehm Oberflächen machen“):
/// Die Kachel „Lehm“ im Baukasten gibt beim Anklicken einen Pinsel, beim Herausziehen einen Klumpen (rund 25 cm, bleibt
/// liegen, bindet nichts). Mit dem Pinsel streicht man bei gehaltener linker Taste eine dünne, unebene Schicht auf die Teile
/// unter der Maus, von der Seite, von der man streicht. Lücken bis <see cref="Lehm.MaxGap"/> überbrückt der Lehm, wenn beide
/// Seiten tragen; sonst tropft ein Klecks herunter. Nachbarzellen wachsen zu einer Fläche zusammen: ein Körper, ein Netz,
/// wenige Kästen zur Kollision. Fertig gestrichen hängt die Fläche weich an den Teilen, die sie berührt (Haftstellen), und
/// verbindet sie so; sie wiegt <see cref="Lehm.AreaMass"/> je m², hält Regen ab und fängt Wind. Fällt der Bau, bricht sie in
/// höchstens <see cref="Lehm.MaxChunks"/> Brocken, der Rest zerbröselt. Rechtsklick ins Leere, Esc oder die Kachel legen den
/// Pinsel weg; Umschalt + Rechtsklick kratzt Lehm ab. Streichen bewegt nichts am Bau.
/// Nicht dabei: Trocknen, Risse, Aufweichen, Verbrauch aus dem Lager. Die Fläche (Zellen in einer Ebene, Netz, Kästen,
/// Haftstellen, Bruch) ist allgemein gehalten, damit das Blätterdach sie mitbenutzen kann.
/// </summary>
public partial class Observer
{
    /// <summary>Stellgrößen des Lehms.</summary>
    private static class Lehm
    {
        /// <summary>Rastermaß (m) der Zellen einer Fläche.</summary>
        public static float Cell = 0.1f;
        /// <summary>Dicke (m) der Schicht und Unebenheit (m) der Oberseite.</summary>
        public static float Thick = 0.035f, Bump = 0.008f;
        /// <summary>Halbmesser (m) des Pinsels.</summary>
        public static float Brush = 0.13f;
        /// <summary>So nah (m) hinter einer Zelle muss ein Teil liegen, damit es sie trägt.</summary>
        public static float Reach = 0.06f;
        /// <summary>Lücke (m), die der Lehm überbrückt, wenn auf beiden Seiten etwas trägt.</summary>
        public static float MaxGap = 0.25f;
        /// <summary>So nah (m) an der Ebene einer Fläche und so gleich gerichtet streicht man an ihr weiter.</summary>
        public static float PlaneSnap = 0.12f, NormalSnap = 0.85f;
        /// <summary>Gewicht (kg je m²).</summary>
        public static float AreaMass = 15f;
        /// <summary>Kantenlänge (Zellen) der Kästen zur Kollision.</summary>
        public static int Tile = 3;
        /// <summary>Haftstellen: Eigenfrequenz (1/s), Dämpfungsgrad, Grenzkraft (N), so weit gedehnt (m) reißt sie, und so lange (s).</summary>
        public static float AnchorFreq = 60f, AnchorDamp = 1f, AnchorForce = 3000f, BreakStretch = 0.06f, BreakHold = 0.15f;
        /// <summary>Boden: liegt mit seinem Gewicht auf den Teilen darunter (Kontakt), die Haftstellen kleben nur weich.</summary>
        public static float FloorAnchorFreq = 8f, FloorBreakStretch = 0.04f;
        /// <summary>Die Kästen beginnen so weit (m) über der Unterseite: ein Boden liegt auf, ohne die Stöcke darunter wegzustoßen.</summary>
        public static float ShapeLift = 0.012f;
        /// <summary>Haftstellen je tragendem Teil.</summary>
        public static int AnchorsPerCarrier = 3;
        /// <summary>Hat eine Fläche weniger als diesen Anteil ihrer Haftstellen, bricht sie.</summary>
        public static float BreakShare = 0.5f;
        /// <summary>Klumpen: Halbmesser (m) und Dichte (kg/m³).</summary>
        public static float LumpRadius = 0.12f, LumpDensity = 1700f;
        /// <summary>So viele Brocken höchstens beim Bruch, der Rest zerbröselt ohne Physik.</summary>
        public static int MaxChunks = 12;
        /// <summary>Luftwiderstand einer Fläche (wie eine Platte).</summary>
        public static float WindDrag = 1.2f;
        /// <summary>Höchstens so oft (s) tropft beim Streichen ein Klecks.</summary>
        public static double DripEvery = 0.15;
        public static Color Color = new(0.56f, 0.40f, 0.26f), Straw = new(0.85f, 0.73f, 0.42f);
    }

    /// <summary>Eine Zelle der Fläche: was sie trägt (ein Körper, der Boden oder nichts: überbrückt).</summary>
    private readonly record struct ClayCell(Piece? Carrier, RigidBody3D? Body, bool Ground)
    {
        public bool Carried => Ground || Body != null;
    }

    private sealed class ClayAnchor
    {
        public Piece P = null!;
        public RigidBody3D B = null!;
        public Vector3 OnClay, OnCarrier;   // örtlich je Körper
        public double OverSince = -1;
    }

    /// <summary>Eine gestrichene Fläche. Der Körper liegt in der Ebene: x und z in der Fläche, y zeigt zur gestrichenen Seite.</summary>
    private sealed class Clay
    {
        public readonly Dictionary<Vector2I, ClayCell> Cells = new();
        public readonly List<ClayAnchor> Anchors = new();
        public readonly HashSet<RigidBody3D> Excepted = new(); // Körper, die die Fläche nicht stößt
        public int AnchorsAtStart;
        public int Seed;
        public bool Painting;          // wird gerade gestrichen: fest, nichts bewegt sich
        public bool Floor;             // liegt waagrecht oben auf: trägt über Kontakt
        public bool MeshDirty, ShapesDirty;
        public double MeshAt;
        public float FastSince = -1;
    }

    private bool _brush;               // Pinsel in der Hand
    private PhysicsRayQueryParameters3D? _aimQuery;
    private bool _painting, _scraping;
    private Piece? _strokeClay;        // Fläche des laufenden Strichs
    private double _dripAt;
    private MeshInstance3D? _brushMark;
    private readonly List<Node3D> _drips = new();

    // ---------------- Teile ----------------

    /// <summary>Lehmklumpen: weich, schwer, rollt nicht und springt nicht.</summary>
    private Piece MakeLump(Random rng)
    {
        float r = Lehm.LumpRadius * (0.9f + 0.2f * (float)rng.NextDouble());
        var pts = new List<Vector3>();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var sphere = new SphereMesh { Radius = r, Height = r * 1.7f, RadialSegments = 10, Rings = 6 };
        var arr = sphere.GetMeshArrays();
        var verts = (Vector3[])arr[(int)Mesh.ArrayType.Vertex];
        var idx = (int[])arr[(int)Mesh.ArrayType.Index];
        // etwas zerknautscht: jede Ecke ein wenig rein oder raus, gleiche Stellen gleich
        var bent = verts.Select(v => v * (1f + 0.12f * Noise3(v * 9f, rng.Next() & 0xff))).ToArray();
        foreach (var v in bent) pts.Add(v);
        st.SetColor(Lehm.Color);
        foreach (int i in idx) { st.SetColor(Lehm.Color * (0.92f + 0.08f * Noise3(bent[i] * 20f, 7))); st.AddVertex(bent[i]); }
        st.GenerateNormals();
        var mesh = st.Commit();
        AddStraw(mesh, bent, rng, 6);
        float mass = 4f / 3f * Mathf.Pi * r * r * r * 0.85f * Lehm.LumpDensity;
        var body = new RigidBody3D
        {
            Mass = mass, ContinuousCd = true, ContactMonitor = true, MaxContactsReported = 4, CanSleep = true,
            LinearDamp = 0.5f, AngularDamp = 6f,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = 1f, Bounce = 0f, Rough = true },
        };
        var hull = pts.Distinct().ToArray();
        body.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = hull } });
        var p = Finish(body, mesh, ClayMaterial(), hull, false);
        p.IsLump = true;
        p.Radius = r;
        return p;
    }

    private static StandardMaterial3D ClayMaterial() => new()
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, AlbedoColor = Colors.White, Roughness = 1f, Metallic = 0f,
    };

    /// <summary>Einfache feste Störung in [−1, 1] aus einem Punkt (kein Zufallsstrom, gleiche Stelle gleicher Wert).</summary>
    private static float Noise3(Vector3 v, int seed)
    {
        int h = (int)Mathf.Floor(v.X * 13.1f) * 73856093 ^ (int)Mathf.Floor(v.Y * 17.3f) * 19349663 ^ (int)Mathf.Floor(v.Z * 11.7f) * 83492791 ^ seed * 2654435;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0xffff) / 32767.5f - 1f;
    }

    /// <summary>Weiche Störung in [−1, 1] über ein Gitter mit Abstand 1 (bilinear, sanft verblendet).</summary>
    private static float Smooth(float x, float z, int seed)
    {
        int x0 = Mathf.FloorToInt(x), z0 = Mathf.FloorToInt(z);
        float fx = x - x0, fz = z - z0;
        fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
        float N(int a, int b) => Noise3(new Vector3(a + 0.5f, 0.5f, b + 0.5f) / 13.1f, seed);
        return Mathf.Lerp(Mathf.Lerp(N(x0, z0), N(x0 + 1, z0), fx), Mathf.Lerp(N(x0, z0 + 1), N(x0 + 1, z0 + 1), fx), fz);
    }

    /// <summary>Halme auf die Oberfläche legen: dünne, helle Streifen (sichtbares Stroh).</summary>
    private static void AddStraw(ArrayMesh mesh, Vector3[] surface, Random rng, int count)
    {
        if (surface.Length == 0) return;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int k = 0; k < count; k++)
        {
            var at = surface[rng.Next(surface.Length)];
            var n = at.Normalized();
            var t = n.Cross(new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f)).Normalized();
            if (t.LengthSquared() < 0.5f) continue;
            StrawQuad(st, at + n * 0.003f, t, n, 0.05f + 0.04f * (float)rng.NextDouble(), Lehm.Straw * (0.9f + 0.2f * (float)rng.NextDouble()));
        }
        st.GenerateNormals();
        st.Commit(mesh);
    }

    private static void StrawQuad(SurfaceTool st, Vector3 mid, Vector3 along, Vector3 up, float len, Color c)
    {
        var side = along.Cross(up).Normalized() * 0.0025f;
        var a = mid - along * (len / 2f); var b = mid + along * (len / 2f);
        st.SetColor(c);
        st.AddVertex(a - side); st.AddVertex(b - side); st.AddVertex(b + side);
        st.AddVertex(a - side); st.AddVertex(b + side); st.AddVertex(a + side);
    }

    // ---------------- Pinsel ----------------

    private void ToggleBrush()
    {
        _brush = !_brush;
        if (!_brush) PutBrushAway();
        _bpShown = "";
        UpdateKitHighlight();
    }

    private void PutBrushAway()
    {
        if (_painting || _scraping) EndStroke();
        _brush = false;
        if (_brushMark != null) _brushMark.Visible = false;
        _bpShown = "";
        UpdateKitHighlight();
    }

    private void UpdateKitHighlight()
    {
        foreach (var s in _kit.Where(s => s.Art.Id == "lehm"))
            if (s.Box.GetThemeStylebox("panel") is StyleBoxFlat sb)
            {
                var copy = (StyleBoxFlat)sb.Duplicate();
                copy.BorderColor = _brush ? new Color(0.85f, 0.45f, 0.1f) : new Color(0.45f, 0.32f, 0.2f);
                copy.SetBorderWidthAll(_brush ? 4 : 2);
                s.Box.AddThemeStyleboxOverride("panel", copy);
            }
    }

    private static string LehmText(bool brush) => brush
        ? "[b]Lehm-Pinsel[/b]: linke Taste halten und über die Teile streichen. Umschalt + Rechtsklick kratzt ab. " +
          "Rechtsklick ins Leere, Esc oder die Kachel legen ihn weg.\n"
        : "";

    /// <returns>true, wenn der Pinsel das Ereignis nimmt.</returns>
    private bool HandleBrush(InputEvent e)
    {
        if (!_brush) return false;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                BeginStroke(false);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                if (_painting) EndStroke();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } rb when rb.ShiftPressed:
                BeginStroke(true);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false } when _scraping:
                EndStroke();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } rb2:
                if (PieceHit(rb2.Position) == null) { PutBrushAway(); return true; }
                return false;
        }
        return false;
    }

    private void BeginStroke(bool scrape)
    {
        _painting = !scrape;
        _scraping = scrape;
        _strokeClay = null;
    }

    private void EndStroke()
    {
        _painting = _scraping = false;
        foreach (var p in _pieces.Where(p => p.Clay is { Painting: true }).ToList()) SetClay(p);
        _strokeClay = null;
    }

    /// <summary>Je Physikschritt: streichen oder kratzen, wo die Maus ist; Haftstellen; Bruch.</summary>
    private void ProcessClay(float dt)
    {
        if (_brush)
        {
            var mouse = _scriptMouse ?? GetViewport().GetMousePosition();
            var (from, dir) = PhysRay(mouse);
            var aim = Aim(from, dir);
            ShowBrush(aim);
            if (aim is { } a)
            {
                if (_painting) PaintAt(a.Point, a.Normal, a.Piece, from, dir);
                else if (_scraping) ScrapeAt(a.Point);
            }
        }
        for (int i = 0; i < _pieces.Count; i++)
        {
            var p = _pieces[i];
            if (p.Clay is not { } c) continue;
            if (c.MeshDirty && Now - c.MeshAt > 0.05) { c.MeshAt = Now; RebuildClay(p); }
        }
        SolveAnchors(dt);
    }

    private (Vector3 Point, Vector3 Normal, Piece? Piece, RigidBody3D? Body)? Aim(Vector3 from, Vector3 dir)
    {
        _aimQuery ??= new PhysicsRayQueryParameters3D { CollisionMask = FloorLayer | PieceLayer };
        _aimQuery.From = from;
        _aimQuery.To = from + dir * 400f;
        var hit = _cam.GetWorld3D().DirectSpaceState.IntersectRay(_aimQuery);
        if (hit.Count == 0) return null;
        var col = hit["collider"].AsGodotObject();
        var body = col as RigidBody3D;
        var p = body == null ? null : PieceOfBody(body);
        if (body != null && p == null) return null;
        return ((Vector3)hit["position"], ((Vector3)hit["normal"]).Normalized(), p, body);
    }

    private Piece? PieceOfBody(GodotObject col)
    {
        foreach (var x in _pieces)
            if (x.Body == col || x.Chain != null && x.Chain.Bodies.Contains(col)) return x;
        return null;
    }

    private void ShowBrush((Vector3 Point, Vector3 Normal, Piece? Piece, RigidBody3D? Body)? aim)
    {
        if (_bpView == null) return;
        if (_brushMark == null || !IsInstanceValid(_brushMark))
        {
            _brushMark = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = Lehm.Brush * 0.86f, OuterRadius = Lehm.Brush, Rings = 24, RingSegments = 4 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.6f, 0.25f, 0.8f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, NoDepthTest = true },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _bpView.AddChild(_brushMark);
        }
        if (aim is not { } a) { _brushMark.Visible = false; return; }
        var n = a.Normal;
        var x = Mathf.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up.Cross(n).Normalized();
        _brushMark.Transform = new Transform3D(new Basis(x, n, x.Cross(n)), a.Point - PhysOrigin + n * 0.01f);
        _brushMark.Visible = true;
    }

    // ---------------- Streichen ----------------

    /// <summary>Ebene einer neuen Fläche: Boden waagrecht, Wand senkrecht zur Blickrichtung (glatt über runde Äste).</summary>
    private static Basis PlaneFor(Vector3 hitNormal, Vector3 rayDir, Piece? on)
    {
        Vector3 n;
        // auf einen liegenden Stock von oben gestrichen: Boden, auch wenn der Pinsel seine Flanke trifft
        bool lying = on is { IsStick: true } && Mathf.Abs(on.Body.GlobalBasis.X.Normalized().Y) < 0.7f && rayDir.Y < -0.3f;
        if (lying) hitNormal = Vector3.Up;
        // von oben auf einen runden Stock getroffen zählt noch als Boden (sonst würde die Flanke eine Wand)
        if (Mathf.Abs(hitNormal.Y) > 0.45f) n = Vector3.Up * Mathf.Sign(hitNormal.Y);
        else
        {
            n = new Vector3(-rayDir.X, 0, -rayDir.Z);
            if (n.LengthSquared() < 1e-4f) n = new Vector3(hitNormal.X, 0, hitNormal.Z);
            n = n.Normalized();
        }
        // das Raster liegt quer zum Blick: gerade Ränder sehen gerade aus, nicht wie ein Sägezahn
        var view = new Vector3(-rayDir.X, 0, -rayDir.Z);
        var u = Mathf.Abs(n.Y) > 0.9f
            ? (view.LengthSquared() > 1e-4f ? Vector3.Up.Cross(view.Normalized()) * Mathf.Sign(n.Y) : Vector3.Right)
            : Vector3.Up.Cross(n).Normalized();
        return new Basis(u, n, u.Cross(n)).Orthonormalized();
    }

    private void PaintAt(Vector3 point, Vector3 normal, Piece? onPiece, Vector3 rayFrom, Vector3 rayDir)
    {
        // Ziel: die angestrichene Fläche selbst, die des laufenden Strichs oder eine passende in der Nähe; sonst eine neue
        Piece? target = onPiece?.Clay != null ? onPiece : null;
        // im laufenden Strich bleibt der Pinsel in der Ebene der Fläche: durch eine Lücke träfe er sonst den Boden dahinter
        if (_strokeClay != null && _pieces.Contains(_strokeClay) && (target == null || target == _strokeClay))
        {
            var t = _strokeClay.Body.GlobalTransform;
            var n = t.Basis.Y.Normalized();
            float denom = rayDir.Dot(n);
            float s = Mathf.Abs(denom) > 0.15f ? (t.Origin - rayFrom).Dot(n) / denom : -1f;
            if (s > 0f && (point - rayFrom).Length() > s - Lehm.PlaneSnap) { point = rayFrom + rayDir * s; target = _strokeClay; }
        }
        var planeOf = PlaneFor(normal, rayDir, onPiece);
        if (target == null)
            foreach (var p in _pieces.Where(p => p.Clay != null).OrderBy(p => p == _strokeClay ? 0 : 1))
            {
                var t = p.Body.GlobalTransform;
                var local = t.AffineInverse() * point;
                // im laufenden Strich bleibt es dieselbe Fläche, auch wenn der Pinsel die Flanke eines runden Asts trifft
                if (p != _strokeClay && t.Basis.Y.Normalized().Dot(planeOf.Y) < Lehm.NormalSnap || Mathf.Abs(local.Y) > Lehm.PlaneSnap + Lehm.Thick) continue;
                var cell = CellOf(local);
                if (p.Clay!.Cells.Keys.Any(k => (k - cell).LengthSquared() <= 16)) { target = p; break; }
            }
        if (target == null)
        {
            if (onPiece?.Clay != null) return;
            target = NewClay(new Transform3D(planeOf, point + planeOf.Y * (Lehm.Thick / 2f)));
        }
        _strokeClay = target;
        var c = target.Clay!;
        if (!c.Painting) { c.Painting = true; SetFrozen(target, true); }
        var tf = target.Body.GlobalTransform;
        var at = tf.AffineInverse() * point;
        var center = CellOf(at);
        int r = Mathf.CeilToInt(Lehm.Brush / Lehm.Cell);
        var fresh = new List<Vector2I>();
        for (int i = -r; i <= r; i++)
            for (int j = -r; j <= r; j++)
            {
                var k = center + new Vector2I(i, j);
                if (c.Cells.ContainsKey(k)) continue;
                var mid = new Vector3(k.X * Lehm.Cell, 0, k.Y * Lehm.Cell);
                if (new Vector2(mid.X - at.X, mid.Z - at.Z).Length() > Lehm.Brush) continue;
                fresh.Add(k);
            }
        if (fresh.Count == 0) return;
        // erst was trägt, dann was eine Lücke überbrückt; der Rest tropft
        var carried = new Dictionary<Vector2I, ClayCell>();
        var loose = new List<Vector2I>();
        var space = _cam.GetWorld3D().DirectSpaceState;
        foreach (var k in fresh)
        {
            // nicht in die Erde: Zellen unter dem Boden bleiben weg (der Boden stieße die Fläche sonst weg)
            if (space.IntersectPoint(new PhysicsPointQueryParameters3D { Position = tf * new Vector3(k.X * Lehm.Cell, 0f, k.Y * Lehm.Cell), CollisionMask = FloorLayer }, 1).Count > 0) continue;
            var cell = CarrierAt(target, tf, k);
            if (cell.Carried) carried[k] = cell; else loose.Add(k);
        }
        foreach (var (k, cell) in carried) c.Cells[k] = cell;
        bool changed = carried.Count > 0;
        for (int pass = 0; pass < 3 && loose.Count > 0; pass++)
            foreach (var k in loose.ToList())
                if (Bridged(c, k)) { c.Cells[k] = new ClayCell(null, null, false); loose.Remove(k); changed = true; }
        if (loose.Count > 0 && Now >= _dripAt)
        {
            _dripAt = Now + Lehm.DripEvery;
            Drip(tf * new Vector3(loose[0].X * Lehm.Cell, 0, loose[0].Y * Lehm.Cell));
        }
        if (changed)
        {
            c.MeshDirty = c.ShapesDirty = true;
            ExceptCarriers(target);
        }
        if (c.Cells.Count == 0 && !changed) { RemovePiece(target); _strokeClay = null; }
    }

    private static Vector2I CellOf(Vector3 local) => new(Mathf.RoundToInt(local.X / Lehm.Cell), Mathf.RoundToInt(local.Z / Lehm.Cell));

    /// <summary>Was hinter der Zelle liegt und sie trägt (Kugel knapp hinter der Schicht).</summary>
    private ClayCell CarrierAt(Piece clay, Transform3D tf, Vector2I k)
    {
        var back = tf * new Vector3(k.X * Lehm.Cell, -Lehm.Thick / 2f - Lehm.Reach * 0.5f, k.Y * Lehm.Cell);
        var q = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = Lehm.Reach }, Transform = new Transform3D(Basis.Identity, back),
            CollisionMask = FloorLayer | PieceLayer, Exclude = ClayRids(),
        };
        ClayCell best = default;
        foreach (var hit in _cam.GetWorld3D().DirectSpaceState.IntersectShape(q, 8))
        {
            var col = hit["collider"].AsGodotObject();
            if (col is RigidBody3D b && PieceOfBody(b) is { } p && p.Clay == null) return new ClayCell(p, b, false);
            if (col is StaticBody3D) best = new ClayCell(null, null, true);
        }
        return best;
    }

    private Godot.Collections.Array<Rid> ClayRids()
    {
        var a = new Godot.Collections.Array<Rid>();
        foreach (var p in _pieces) if (p.Clay != null) a.Add(p.Body.GetRid());
        return a;
    }

    /// <summary>Überbrückt: in beiden Richtungen einer Achse liegt binnen <see cref="Lehm.MaxGap"/> eine getragene Zelle.</summary>
    private static bool Bridged(Clay c, Vector2I k)
    {
        int n = Mathf.FloorToInt(Lehm.MaxGap / Lehm.Cell + 0.01f);
        bool Side(Vector2I d)
        {
            for (int s = 1; s <= n; s++)
                if (c.Cells.TryGetValue(k + d * s, out var cell)) { if (cell.Carried) return true; }
                else if (s == 1) return false; // die Nachbarzelle fehlt: hier hält nichts
            return false;
        }
        return Side(Vector2I.Right) && Side(Vector2I.Left) || Side(Vector2I.Down) && Side(Vector2I.Up);
    }

    private Piece NewClay(Transform3D world)
    {
        var body = new RigidBody3D
        {
            Mass = 1f, CanSleep = true, ContactMonitor = true, MaxContactsReported = 4, Freeze = true,
            FreezeMode = RigidBody3D.FreezeModeEnum.Kinematic, LinearDamp = 0.4f, AngularDamp = 1.5f,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.9f, Bounce = 0f, Rough = true },
        };
        var p = Finish(body, new ArrayMesh(), ClayMaterial(), new[] { Vector3.Zero }, false, new ArrayMesh());
        p.Kind = "lehmflaeche";
        p.Clay = new Clay { Seed = p.Id * 7919, Painting = true };
        body.Transform = new Transform3D(world.Basis, world.Origin - PhysOrigin);
        p.Prev = p.Curr = world;
        _bp!.AddChild(body);
        _bpView!.AddChild(p.View);
        _pieces.Add(p);
        return p;
    }

    private static void SetFrozen(Piece p, bool frozen) { foreach (var b in BodiesOf(p)) b.Freeze = frozen; }

    /// <summary>Die Fläche stößt die Teile nicht, an denen sie hängt oder durch die sie geht: Streichen bewegt nichts.</summary>
    private void ExceptCarriers(Piece clay)
    {
        var space = _cam.GetWorld3D().DirectSpaceState;
        var others = new HashSet<RigidBody3D>(clay.Clay!.Cells.Values.Where(c => c.Body != null).Select(c => c.Body!));
        foreach (var shape in clay.Body.GetChildren().OfType<CollisionShape3D>())
        {
            var q = new PhysicsShapeQueryParameters3D { Shape = shape.Shape, Transform = shape.GlobalTransform, CollisionMask = PieceLayer, Margin = 0.01f };
            foreach (var hit in space.IntersectShape(q, 32))
                if (hit["collider"].AsGodotObject() is RigidBody3D b && b != clay.Body) others.Add(b);
        }
        foreach (var b in others)
            if (IsInstanceValid(b) && clay.Clay.Excepted.Add(b)) { clay.Body.AddCollisionExceptionWith(b); b.AddCollisionExceptionWith(clay.Body); }
    }

    private void ScrapeAt(Vector3 point)
    {
        foreach (var p in _pieces.Where(p => p.Clay != null).ToList())
        {
            var tf = p.Body.GlobalTransform;
            var at = tf.AffineInverse() * point;
            if (Mathf.Abs(at.Y) > Lehm.PlaneSnap + Lehm.Thick) continue;
            var c = p.Clay!;
            var gone = c.Cells.Keys.Where(k => new Vector2(k.X * Lehm.Cell - at.X, k.Y * Lehm.Cell - at.Z).Length() <= Lehm.Brush).ToList();
            if (gone.Count == 0) continue;
            foreach (var k in gone) c.Cells.Remove(k);
            c.Anchors.RemoveAll(a => gone.Contains(CellOf(a.OnClay)));
            if (c.Cells.Count == 0) { RemovePiece(p); continue; }
            if (!c.Painting) { c.Painting = true; SetFrozen(p, true); }
            c.MeshDirty = c.ShapesDirty = true;
        }
    }

    /// <summary>Fertig gestrichen: Kästen, Gewicht, Haftstellen; danach hängt die Fläche weich an ihren Teilen.</summary>
    private void SetClay(Piece p)
    {
        var c = p.Clay!;
        RebuildClay(p);
        c.Painting = false;
        float area = c.Cells.Count * Lehm.Cell * Lehm.Cell;
        p.Body.Mass = Mathf.Max(0.3f, area * Lehm.AreaMass);
        ExceptCarriers(p);
        // ein Boden liegt auf den Teilen darunter: mit ihnen stößt er sich (so trägt er auch einen Stein); eine Wand hängt nur an ihren Haftstellen
        c.Floor = p.Body.GlobalBasis.Y.Normalized().Y > 0.7f;
        if (c.Floor)
            foreach (var b in c.Cells.Values.Where(x => x.Body != null).Select(x => x.Body!).Distinct())
                if (c.Excepted.Remove(b)) { p.Body.RemoveCollisionExceptionWith(b); b.RemoveCollisionExceptionWith(p.Body); }
        // Haftstellen: je tragendem Körper bis zu drei Zellen, möglichst weit auseinander
        c.Anchors.Clear();
        var tf = p.Body.GlobalTransform;
        foreach (var g in c.Cells.Where(kv => kv.Value.Body != null).GroupBy(kv => kv.Value.Body!))
        {
            var cells = g.Select(kv => kv.Key).ToList();
            var pick = new List<Vector2I> { cells[0] };
            while (pick.Count < Math.Min(Lehm.AnchorsPerCarrier, cells.Count))
                pick.Add(cells.OrderByDescending(k => pick.Min(q => (k - q).LengthSquared())).First());
            foreach (var k in pick.Distinct())
            {
                var onClay = new Vector3(k.X * Lehm.Cell, -Lehm.Thick / 2f, k.Y * Lehm.Cell);
                var world = tf * onClay;
                c.Anchors.Add(new ClayAnchor { P = c.Cells[k].Carrier!, B = g.Key, OnClay = onClay, OnCarrier = g.Key.GlobalTransform.AffineInverse() * world });
            }
        }
        c.AnchorsAtStart = c.Anchors.Count;
        SetFrozen(p, false);
        _allStillSince = -1;
    }

    /// <summary>Haftstellen als weiche Punktfedern (wie die Bindung); zu weit gedehnt reißen sie, zu wenige: die Fläche bricht.</summary>
    private void SolveAnchors(float dt)
    {
        List<Piece>? broken = null;
        foreach (var p in _pieces)
        {
            if (p.Clay is not { Painting: false } c || p.Body.Freeze) continue;
            // schnell unterwegs (der Bau fällt): bricht
            if (p.Body.LinearVelocity.Length() > 1.6f) { if (c.FastSince < 0) c.FastSince = (float)Now; else if (Now - c.FastSince > 0.1) { (broken ??= new()).Add(p); } }
            else c.FastSince = -1;
            if (c.Anchors.Count == 0) continue;
            var s = Softness.Of(c.Floor ? Lehm.FloorAnchorFreq : Lehm.AnchorFreq, Lehm.AnchorDamp, dt);
            float breakAt = c.Floor ? Lehm.FloorBreakStretch : Lehm.BreakStretch;
            var sa = new Soft(p.Body);
            var others = new Dictionary<RigidBody3D, Soft>();
            var accs = new Vector3[c.Anchors.Count];
            bool any = false;
            for (int it = 0; it < 2; it++)
                for (int i = c.Anchors.Count - 1; i >= 0; i--)
                {
                    var a = c.Anchors[i];
                    if (!IsInstanceValid(a.B) || !_pieces.Contains(a.P)) { c.Anchors.RemoveAt(i); continue; }
                    if (p.Body.Sleeping && (a.B.Sleeping || a.B.Freeze)) continue;
                    var wa = p.Body.GlobalTransform * a.OnClay;
                    var wb = a.B.GlobalTransform * a.OnCarrier;
                    if (it == 0)
                    {
                        if (wa.DistanceTo(wb) > breakAt)
                        {
                            if (a.OverSince < 0) a.OverSince = Now;
                            else if (Now - a.OverSince > Lehm.BreakHold) { c.Anchors.RemoveAt(i); continue; }
                        }
                        else a.OverSince = -1;
                    }
                    if (!others.TryGetValue(a.B, out var sb)) others[a.B] = sb = new Soft(a.B);
                    SolvePoint(sa, sb, wa, wb, Vector3.Zero, s, ref accs[Math.Min(i, accs.Length - 1)], Lehm.AnchorForce * dt);
                    any = true;
                }
            if (any)
            {
                sa.Write();
                foreach (var sb in others.Values) sb.Write();
            }
            // eine Wand ohne genug Haftstellen fällt; ein Boden liegt auf und bricht erst, wenn er fällt
            if (c.AnchorsAtStart > 0 && c.Anchors.Count < c.AnchorsAtStart * Lehm.BreakShare && !c.Floor && !OnGround(c)) { (broken ??= new()).Add(p); }
        }
        if (broken != null) foreach (var p in broken.Distinct()) Crumble(p);
    }

    private static bool OnGround(Clay c) => c.Cells.Values.Count(x => x.Ground) > c.Cells.Count / 3;

    // ---------------- Netz und Kästen ----------------

    private void RebuildClay(Piece p)
    {
        var c = p.Clay!;
        c.MeshDirty = false;
        float h = Lehm.Thick / 2f, s = Lehm.Cell / 2f;
        // sanfte Wellen über einige Zellen statt Zacken je Ecke (flach von der Seite gesehen sonst ein Sägeblatt)
        float Top(int ci, int cj) => h + Lehm.Bump * (0.8f * Smooth(ci / 3f, cj / 3f, c.Seed) + 0.2f * Smooth(ci / 1.3f, cj / 1.3f, c.Seed + 1));
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new Random(c.Seed);
        var tops = new List<Vector3>();
        foreach (var (k, _) in c.Cells.OrderBy(kv => kv.Key.X).ThenBy(kv => kv.Key.Y))
        {
            float x = k.X * Lehm.Cell, z = k.Y * Lehm.Cell;
            // Eckhöhen aus den Ecken (Nachbarn teilen sie): eine zusammenhängende, unebene Haut
            var a = new Vector3(x - s, Top(k.X, k.Y), z - s);
            var b = new Vector3(x + s, Top(k.X + 1, k.Y), z - s);
            var cc = new Vector3(x + s, Top(k.X + 1, k.Y + 1), z + s);
            var d = new Vector3(x - s, Top(k.X, k.Y + 1), z + s);
            var col = Lehm.Color * (0.95f + 0.05f * Smooth(k.X / 4f, k.Y / 4f, c.Seed + 2));
            col.A = 1f;
            st.SetColor(col);
            st.AddVertex(a); st.AddVertex(b); st.AddVertex(cc);
            st.AddVertex(a); st.AddVertex(cc); st.AddVertex(d);
            // Unterseite flach
            st.AddVertex(new Vector3(x - s, -h, z - s)); st.AddVertex(new Vector3(x + s, -h, z + s)); st.AddVertex(new Vector3(x + s, -h, z - s));
            st.AddVertex(new Vector3(x - s, -h, z - s)); st.AddVertex(new Vector3(x - s, -h, z + s)); st.AddVertex(new Vector3(x + s, -h, z + s));
            // Ränder, wo kein Nachbar ist
            void Edge(Vector3 p0, Vector3 p1)
            {
                var q0 = p0 with { Y = -h }; var q1 = p1 with { Y = -h };
                st.AddVertex(p0); st.AddVertex(q1); st.AddVertex(p1);
                st.AddVertex(p0); st.AddVertex(q0); st.AddVertex(q1);
            }
            if (!c.Cells.ContainsKey(k + new Vector2I(0, -1))) Edge(b, a);
            if (!c.Cells.ContainsKey(k + new Vector2I(1, 0))) Edge(cc, b);
            if (!c.Cells.ContainsKey(k + new Vector2I(0, 1))) Edge(d, cc);
            if (!c.Cells.ContainsKey(k + new Vector2I(-1, 0))) Edge(a, d);
            tops.Add(new Vector3(x, Top(k.X, k.Y), z));
        }
        st.GenerateNormals();
        var mesh = st.Commit();
        // Stroh: zwei Halme je Zelle, flach auf der Oberseite
        if (tops.Count > 0)
        {
            var sw = new SurfaceTool();
            sw.Begin(Mesh.PrimitiveType.Triangles);
            foreach (var t in tops)
                for (int n = 0; n < (rng.NextDouble() < 0.6 ? 1 : 0); n++) // nicht zu viel: Lehm mit Stroh, kein Strohteppich
                {
                    float ang = (float)rng.NextDouble() * Mathf.Tau;
                    var along = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                    var off = new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * Lehm.Cell * 0.7f;
                    StrawQuad(sw, t + off + Vector3.Up * 0.002f, along, Vector3.Up, 0.05f + 0.05f * (float)rng.NextDouble(), Lehm.Straw * (0.85f + 0.25f * (float)rng.NextDouble()));
                }
            sw.GenerateNormals();
            sw.Commit(mesh);
        }
        var mi = p.View.GetChild<MeshInstance3D>(0);
        mi.Mesh = mesh;
        mi.MaterialOverride = p.Mat;
        // Eckpunkte für Rand, Erkennung und Baukasten: die vier Ecken des Rahmens
        var keys = c.Cells.Keys.ToList();
        if (keys.Count > 0)
        {
            float x0 = keys.Min(k => k.X) * Lehm.Cell - s, x1 = keys.Max(k => k.X) * Lehm.Cell + s;
            float z0 = keys.Min(k => k.Y) * Lehm.Cell - s, z1 = keys.Max(k => k.Y) * Lehm.Cell + s;
            p.Points = new[] { new Vector3(x0, -h, z0), new Vector3(x1, h, z0), new Vector3(x1, -h, z1), new Vector3(x0, h, z1) };
        }
        if (c.ShapesDirty) { RebuildClayShapes(p); ExceptCarriers(p); }
    }

    /// <summary>Kästen zur Kollision: je Kachel aus <see cref="Lehm.Tile"/>² Zellen einer um das, was darin ist.</summary>
    private void RebuildClayShapes(Piece p)
    {
        var c = p.Clay!;
        c.ShapesDirty = false;
        foreach (var old in p.Body.GetChildren().OfType<CollisionShape3D>()) { p.Body.RemoveChild(old); old.QueueFree(); }
        foreach (var tile in c.Cells.Keys.GroupBy(k => new Vector2I(Mathf.FloorToInt(k.X / (float)Lehm.Tile), Mathf.FloorToInt(k.Y / (float)Lehm.Tile))))
        {
            int x0 = tile.Min(k => k.X), x1 = tile.Max(k => k.X), z0 = tile.Min(k => k.Y), z1 = tile.Max(k => k.Y);
            var size = new Vector3((x1 - x0 + 1) * Lehm.Cell, Lehm.Thick - Lehm.ShapeLift, (z1 - z0 + 1) * Lehm.Cell);
            var mid = new Vector3((x0 + x1) / 2f * Lehm.Cell, Lehm.ShapeLift / 2f, (z0 + z1) / 2f * Lehm.Cell);
            p.Body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = mid });
        }
    }

    // ---------------- Tropfen und Bruch ----------------

    /// <summary>Ein Klecks fällt herunter und bleibt kurz liegen (nur Bild, keine Physik).</summary>
    private void Drip(Vector3 world)
    {
        if (_bpView == null) return;
        var space = _cam.GetWorld3D().DirectSpaceState;
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(world, world + Vector3.Down * 20f, FloorLayer | PieceLayer, ClayRids()));
        var to = hit.Count > 0 ? (Vector3)hit["position"] : world + Vector3.Down;
        var blob = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.025f, Height = 0.05f, RadialSegments = 6, Rings = 3 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Lehm.Color, Roughness = 1f },
            Position = world - PhysOrigin,
        };
        _bpView.AddChild(blob);
        _drips.Add(blob);
        float fall = Mathf.Sqrt(2f * Mathf.Max(0.01f, world.Y - to.Y) / 9.8f);
        var tw = blob.CreateTween();
        tw.TweenProperty(blob, "position", to - PhysOrigin + Vector3.Up * 0.01f, fall).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.TweenProperty(blob, "scale", new Vector3(1.6f, 0.4f, 1.6f), 0.08f);
        tw.TweenInterval(3.0);
        tw.TweenCallback(Callable.From(() => { _drips.Remove(blob); blob.QueueFree(); }));
    }

    /// <summary>
    /// Die Fläche bricht: Kacheln werden zu Brocken (höchstens <see cref="Lehm.MaxChunks"/>, die größten), der Rest
    /// zerbröselt ohne Physik.
    /// </summary>
    private void Crumble(Piece p)
    {
        var c = p.Clay!;
        var tf = p.Body.GlobalTransform;
        var v = p.Body.LinearVelocity;
        var tiles = c.Cells.Keys.GroupBy(k => new Vector2I(Mathf.FloorToInt(k.X / (float)Lehm.Tile), Mathf.FloorToInt(k.Y / (float)Lehm.Tile)))
            .OrderByDescending(g => g.Count()).ToList();
        int made = 0;
        var crumbs = new List<Vector3>();
        foreach (var t in tiles)
        {
            int x0 = t.Min(k => k.X), x1 = t.Max(k => k.X), z0 = t.Min(k => k.Y), z1 = t.Max(k => k.Y);
            var mid = new Vector3((x0 + x1) / 2f * Lehm.Cell, 0, (z0 + z1) / 2f * Lehm.Cell);
            if (made < Lehm.MaxChunks && t.Count() >= 2)
            {
                var size = new Vector3((x1 - x0 + 1) * Lehm.Cell, Lehm.Thick, (z1 - z0 + 1) * Lehm.Cell);
                var chunk = MakeChunk(size, t.Count(), new Random(c.Seed + made));
                var at = new Transform3D(tf.Basis, tf * mid);
                chunk.Body.Transform = new Transform3D(at.Basis, at.Origin - PhysOrigin);
                chunk.Prev = chunk.Curr = at;
                _bp!.AddChild(chunk.Body);
                _bpView!.AddChild(chunk.View);
                _pieces.Add(chunk);
                chunk.Body.LinearVelocity = v;
                made++;
            }
            else crumbs.Add(tf * mid);
        }
        if (crumbs.Count > 0 && _bpView != null)
        {
            var dust = new CpuParticles3D
            {
                OneShot = true, Emitting = true, Amount = Math.Min(200, crumbs.Count * 6), Lifetime = 1.2f, Explosiveness = 0.95f,
                Mesh = new BoxMesh { Size = new Vector3(0.03f, 0.02f, 0.03f) }, Direction = Vector3.Down, Spread = 60f,
                InitialVelocityMin = 0.2f, InitialVelocityMax = 0.8f, Gravity = new Vector3(0, -9.8f, 0),
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Points, EmissionPoints = crumbs.Select(w => w - PhysOrigin).ToArray(),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = Lehm.Color, Roughness = 1f },
            };
            _bpView.AddChild(dust);
            GetTree().CreateTimer(1.5).Timeout += dust.QueueFree;
        }
        LastCrumble = (made, crumbs.Count);
        RemovePiece(p);
    }

    private (int Chunks, int Crumbs) LastCrumble;

    private Piece MakeChunk(Vector3 size, int cells, Random rng)
    {
        var mesh = new BoxMesh { Size = size };
        var arr = new ArrayMesh();
        var verts = mesh.GetMeshArrays()[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var idx = mesh.GetMeshArrays()[(int)Mesh.ArrayType.Index].AsInt32Array();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (int i in idx) { st.SetColor(Lehm.Color * (0.9f + 0.1f * Noise3(verts[i] * 30f, 3))); st.AddVertex(verts[i]); }
        st.GenerateNormals();
        st.Commit(arr);
        AddStraw(arr, verts, rng, 3);
        var body = new RigidBody3D
        {
            Mass = Mathf.Max(0.2f, cells * Lehm.Cell * Lehm.Cell * Lehm.AreaMass), ContinuousCd = true, ContactMonitor = true, MaxContactsReported = 4,
            CanSleep = true, LinearDamp = 0.3f, AngularDamp = 2f,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.9f, Bounce = 0f },
        };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        var half = size / 2f;
        var pts = new[] { -half, half, new Vector3(half.X, -half.Y, -half.Z), new Vector3(-half.X, half.Y, half.Z) };
        var p = Finish(body, arr, ClayMaterial(), pts, false);
        p.IsLump = true;
        p.Kind = "lehmbrocken";
        p.Radius = Mathf.Max(half.X, half.Z);
        return p;
    }

    // ---------------- Für die Simulation und den Wind ----------------

    /// <summary>Klumpen und Fläche als eigene Teilarten; sonst null.</summary>
    private CraftPart? ClayPart(Piece p)
    {
        var tr = p.Body.GlobalTransform;
        if (p.IsLump)
            return CraftPart.Clay(p.Id, N(tr.Origin - PhysOrigin), p.Radius);
        if (p.Clay is not { } c || c.Cells.Count == 0) return null;
        var min = p.Points.Aggregate((x, y) => x.Min(y));
        var max = p.Points.Aggregate((x, y) => x.Max(y));
        var half = (max - min) / 2f;
        return CraftPart.ClayLayer(p.Id, N(tr * ((min + max) / 2f) - PhysOrigin), N(tr.Basis.X * half.X), N(tr.Basis.Z * half.Z),
            Lehm.Thick / 2f, ClayOutline(p).Select(v => N(tr * v - PhysOrigin)).ToList());
    }

    /// <summary>Umriss der Fläche (örtlich, in der Mittelebene): die äußeren Ecken der Zellen, im Kreis um die Mitte geordnet.</summary>
    private static List<Vector3> ClayOutline(Piece p)
    {
        var c = p.Clay!;
        float s = Lehm.Cell / 2f;
        var corners = new HashSet<Vector2I>();
        foreach (var k in c.Cells.Keys)
            foreach (var (dx, dz) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
            {
                var corner = new Vector2I(k.X * 2 - 1 + dx * 2, k.Y * 2 - 1 + dz * 2);
                // außen: nicht alle vier Zellen um die Ecke sind gestrichen
                int around = 0;
                foreach (var (ax, az) in new[] { (0, 0), (-1, 0), (0, -1), (-1, -1) })
                    if (c.Cells.ContainsKey(new Vector2I(k.X + dx + ax, k.Y + dz + az))) around++;
                if (around < 4) corners.Add(corner);
            }
        var pts = corners.Select(v => new Vector3(v.X * s, 0, v.Y * s)).ToList();
        if (pts.Count == 0) return pts;
        var mid = pts.Aggregate(Vector3.Zero, (a, b) => a + b) / pts.Count;
        return pts.OrderBy(v => Mathf.Atan2(v.Z - mid.Z, v.X - mid.X)).ToList();
    }

    /// <summary>Wind auf eine Fläche: wie auf eine Platte, quer zur Fläche.</summary>
    private (Vector3 Force, Vector3 At)? ClayWind(Piece p, RigidBody3D b, Vector3 wind)
    {
        if (p.Clay is not { } c) return null;
        var tf = b.GlobalTransform;
        var n = tf.Basis.Y.Normalized();
        var rel = wind - b.LinearVelocity;
        float vn = rel.Dot(n);
        float area = c.Cells.Count * Lehm.Cell * Lehm.Cell;
        var f = n * (0.5f * Wind.Air * Lehm.WindDrag * area * vn * Mathf.Abs(vn));
        var mid = c.Cells.Keys.Aggregate(Vector3.Zero, (a, k) => a + new Vector3(k.X * Lehm.Cell, 0, k.Y * Lehm.Cell)) / Mathf.Max(1, c.Cells.Count);
        return (f, tf * mid);
    }

    /// <summary>Gestrichene Fläche (m²) aller Flächen.</summary>
    private float ClayArea() => _pieces.Where(p => p.Clay != null).Sum(p => p.Clay!.Cells.Count) * Lehm.Cell * Lehm.Cell;
}
