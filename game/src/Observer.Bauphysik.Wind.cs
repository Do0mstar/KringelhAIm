using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Windprobe (Plan Schlafplatz und Haus, Schritt 2): Knopf in der Tafel. Der Wind bläst in Stufen von einer Brise bis zum
/// Sturm, quer durchs Bild von links nach rechts. Jedes Teil spürt Luftwiderstand nach seiner Fläche zum Wind; flach
/// liegende Blätter bekommen dazu Auftrieb und fliegen davon, wenn nichts auf ihnen liegt. Hinter anderen Teilen ist es
/// windstiller. Starre Hölzer biegen sich, färben sich und brechen. Am Ende steht in der Tafel, was gebrochen, weggeweht, verschoben oder gekippt ist. Nur Schau: nichts wird gespeichert.
/// </summary>
public partial class Observer
{
    private static class Wind
    {
        /// <summary>Die Stufen: Name, Windgeschwindigkeit (m/s), Dauer (s).</summary>
        public static (string Name, float Speed, float Time)[] Stages =
        {
            ("Brise", 3f, 3f), ("frischer Wind", 7f, 3f), ("starker Wind", 11f, 3f), ("stürmisch", 16f, 3f), ("Sturm", 22f, 4f),
        };
        /// <summary>Luftdichte (kg/m³).</summary>
        public static float Air = 1.2f;
        /// <summary>Widerstandsbeiwerte: Rundholz quer angeströmt, Blätterbündel, Stein.</summary>
        public static float DragStick = 1.1f, DragLeaves = 1.2f, DragStone = 1.0f;
        /// <summary>Auftrieb flach liegender Blätter (Beiwert auf die ganze Fläche).</summary>
        public static float LiftLeaves = 0.4f;
        /// <summary>Böen: so viel schwankt der Wind (Anteil) um die Stufe.</summary>
        public static float Gust = 0.3f;
        /// <summary>Hinter einem anderen Teil (bis so weit, m, gegen den Wind) weht nur noch dieser Anteil.</summary>
        public static float ShelterReach = 2.5f, ShelterShare = 0.35f;
        /// <summary>Windschatten wird alle so viele Physikschritte neu bestimmt.</summary>
        public static int ShelterEvery = 6;
        /// <summary>Das Tragwerk wird im Wind höchstens so oft (s) neu gerechnet.</summary>
        public static float RateEvery = 0.3f;
        /// <summary>Gilt als verschoben ab so viel Weg (m), als gekippt ab so viel Neigung (Grad).</summary>
        public static float Moved = 0.3f, Tilted = 10f;
        /// <summary>Ein Teil auf einem Blätterbündel trägt dessen Windlast, wenn es mindestens so viel mal schwerer ist.</summary>
        public static float CarrierRatio = 5f;
    }

    private Button _windBtn = null!;
    private Label _weatherLabel = null!;
    private bool _blowing;
    private double _windFrom;
    private int _windStage = -1;
    private Vector3 _windDir = Vector3.Right;
    private int _windTick;
    private readonly Dictionary<RigidBody3D, float> _shelter = new();
    private readonly Dictionary<Piece, (Vector3 At, Vector3 Axis, bool Stuck)> _windStart = new();
    private CpuParticles3D? _windView;
    /// <summary>Auslastung starrer Hölzer (Teil-Id) bei 1 m/s, und wofür sie gerechnet ist.</summary>
    private readonly Dictionary<int, float> _windUse = new();
    private int _windKey;
    private double _windRatedAt;
    /// <summary>Was in dieser Windprobe gebrochen ist.</summary>
    private readonly HashSet<Piece> _windBroken = new();
    private double _windRateMs;
    private int _windRates;
    /// <summary>Zeit (ms) des letzten Windschritts, für die Messung.</summary>
    private double _windMs;

    private void CreateWindUi(VBoxContainer box)
    {
        _windBtn = new Button { Text = "Windprobe", ToggleMode = true, FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, TooltipText = "Wind in Stufen bis zum Sturm: was wackelt, fällt oder fliegt davon?" };
        _windBtn.Toggled += SetWind;
        _bpWeatherBox.AddChild(_windBtn);
        _weatherLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(330, 0), Visible = false };
        _weatherLabel.AddThemeFontSizeOverride("font_size", 15);
        box.AddChild(_weatherLabel);
    }

    /// <summary>Aktuelle Windgeschwindigkeit der Stufe (ohne Böen), 0 ohne Wind.</summary>
    private float WindSpeed => _blowing && _windStage >= 0 ? Wind.Stages[_windStage].Speed : 0f;

    private void SetWind(bool on)
    {
        if (_bp == null || _bpView == null) return;
        if (_windBtn.ButtonPressed != on) _windBtn.SetPressedNoSignal(on);
        _windBtn.Text = on ? "Wind stoppen" : "Windprobe";
        if (on)
        {
            _blowing = true;
            _windFrom = Now;
            _windStage = 0;
            _windDir = Flat(_cam.GlobalBasis.X).Normalized(); // von links nach rechts durchs Bild
            _windStart.Clear();
            foreach (var p in _pieces) _windStart[p] = (LocalOf(p), p.Body.GlobalBasis.X.Normalized(), p.Stuck);
            _shelter.Clear();
            _windUse.Clear();
            _windBroken.Clear();
            (_windKey, _windRatedAt, _windRateMs, _windRates) = (0, -1, 0, 0);
            MakeWindView();
            ShowWeather($"Wind: {Wind.Stages[0].Name}, {Wind.Stages[0].Speed:0} m/s (Stufe 1 von {Wind.Stages.Length})");
        }
        else EndWind(false);
    }

    private void EndWind(bool finished)
    {
        if (!_blowing) return;
        _blowing = false;
        _windStage = -1;
        if (_windBtn.ButtonPressed) _windBtn.SetPressedNoSignal(false);
        _windBtn.Text = "Windprobe";
        if (_windView != null) _windView.Emitting = false;
        int gone = 0, moved = 0, tilted = 0;
        foreach (var (p, s) in _windStart)
        {
            if (_windBroken.Contains(p)) continue;
            if (!_pieces.Contains(p)) { gone++; continue; }
            bool tipped = s.Stuck && (!p.Stuck || Mathf.RadToDeg(s.Axis.AngleTo(p.Body.GlobalBasis.X.Normalized())) > Wind.Tilted);
            if (tipped) tilted++;
            else if (LocalOf(p).DistanceTo(s.At) > Wind.Moved) moved++;
        }
        string head = finished ? "Windprobe bis zum Sturm vorbei" : "Windprobe abgebrochen";
        ShowWeather(_windStart.Count == 0 ? head + "." : $"{head}: {_windBroken.Count} gebrochen, {gone} weggeweht, {moved} verschoben, {tilted} gekippt von {_windStart.Count} Teilen.");
        LastWindResult = (gone, moved, tilted, _windStart.Count);
    }

    /// <summary>Ergebnis der letzten Windprobe (für den Ablauf).</summary>
    private (int Gone, int Moved, int Tilted, int Of) LastWindResult;

    private void ShowWeather(string text)
    {
        _weatherLabel.Text = text;
        _weatherLabel.Visible = text != "";
    }

    private void MakeWindView()
    {
        if (_windView == null || !IsInstanceValid(_windView))
        {
            float span = _fieldAt.Values.Select(c => c.Length()).DefaultIfEmpty(0f).Max() + Flaeche.Radius * 1.3f;
            _windView = new CpuParticles3D
            {
                Name = "Wind", LocalCoords = true, Lifetime = 0.7f, Amount = 120,
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(span, 1.2f, span),
                Position = new Vector3(0, 1.3f, 0), Spread = 3f, Gravity = Vector3.Zero,
                ParticleFlagAlignY = true,
                Mesh = new BoxMesh { Size = new Vector3(0.008f, 0.6f, 0.008f) },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(1f, 1f, 1f, 0.28f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _bpView!.AddChild(_windView);
        }
        _windView.Direction = _windDir;
        _windView.Emitting = true;
        UpdateWindView();
    }

    private void UpdateWindView()
    {
        if (_windView == null) return;
        float v = WindSpeed;
        _windView.InitialVelocityMin = v * 0.7f;
        _windView.InitialVelocityMax = v * 0.9f;
        _windView.Emitting = v > 0f;
        _windView.SpeedScale = 1f;
        _windView.Amount = Mathf.Clamp((int)(v * 14f), 30, 320);
    }

    /// <summary>Je Physikschritt: Stufe weiterschalten, Kräfte auf alle Teile.</summary>
    private void ProcessWind(float dt)
    {
        if (!_blowing) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        // Stufe nach der Zeit
        double t = Now - _windFrom, sum = 0;
        int stage = Wind.Stages.Length;
        for (int i = 0; i < Wind.Stages.Length; i++) { sum += Wind.Stages[i].Time; if (t < sum) { stage = i; break; } }
        if (stage >= Wind.Stages.Length) { EndWind(true); return; }
        if (stage != _windStage)
        {
            _windStage = stage;
            var st = Wind.Stages[stage];
            ShowWeather($"Wind: {st.Name}, {st.Speed:0} m/s (Stufe {stage + 1} von {Wind.Stages.Length})");
            UpdateWindView();
        }

        bool shelterNow = _windTick++ % Wind.ShelterEvery == 0;
        var space = _cam.GetWorld3D().DirectSpaceState;
        float baseV = WindSpeed;
        float time = (float)t;
        foreach (var p in _pieces)
        {
            if (p == _held) continue;
            foreach (var b in BodiesOf(p))
            {
                if (shelterNow) _shelter[b] = ShelterOf(space, p, b);
                float share = _shelter.TryGetValue(b, out var s) ? s : 1f;
                var com = PhysicsServer3D.BodyGetDirectState(b.GetRid()).CenterOfMass; // Schwerpunkt, relativ zur Lage, Weltachsen
                float phase = (b.GetInstanceId() % 97) * 0.13f;
                float gust = 1f + Wind.Gust * (0.6f * Mathf.Sin(1.3f * time + phase) + 0.4f * Mathf.Sin(3.7f * time + 2f * phase));
                // im Wasser greift der Wind nicht: nur der Teil über der Oberfläche zählt
                var wind = _windDir * (baseV * gust * share * (1f - SubmergedShare(p, b)));
                var (force, at) = WindForce(p, b, wind);
                if (force.LengthSquared() < 1e-6f) continue;
                // Liegt etwas Schweres auf dem Bündel (ein Stein), trägt das die Windlast: die Blätter sind eingeklemmt und
                // geben die Kraft über die Reibung an die Auflast weiter. Darum greift sie dort an, nicht am leichten Bündel
                // (das würde sonst zwischen Stein und Stange herausgedrückt).
                if (p.IsLeaves && CarrierOf(b) is { } carry)
                {
                    if (carry.Body.Sleeping) PhysicsServer3D.BodySetState(carry.Body.GetRid(), PhysicsServer3D.BodyState.Sleeping, false);
                    carry.Body.ApplyForce(force, carry.At - carry.Body.GlobalPosition);
                    continue;
                }
                if (force.Length() > 0.02f * b.Mass * 9.8f && b.Sleeping)
                    PhysicsServer3D.BodySetState(b.GetRid(), PhysicsServer3D.BodyState.Sleeping, false);
                b.ApplyForce(force, at - b.GlobalPosition);
            }
        }
        // Was weit weggeweht ist, verschwindet
        foreach (var p in _pieces.ToList())
            if (p != _held && new Vector2(LocalOf(p).X, LocalOf(p).Z).Length() > 30f) RemovePiece(p);
        _windMs = sw.Elapsed.TotalMilliseconds;
    }

    // ---------------- Starres ----------------

    /// <summary>
    /// Wie sehr der Wind das starre Tragwerk biegt, nach den Regeln der Welt (<see cref="BuildingState.WindStrain"/>). Gerechnet
    /// wird nur, wenn sich der Aufbau ändert; die Stufe geht als v² ein.
    /// </summary>
    private void RateWind()
    {
        if (!_blowing) return;
        var h = new HashCode();
        foreach (var p in _pieces)
        {
            h.Add(p.Id); h.Add(p.Stuck); h.Add(_rigid.Contains(p));
            if (p.Thatch is { } t) h.Add(t.Shingles.Count);
        }
        h.Add(_lashings.Count);
        int key = h.ToHashCode();
        if (key == _windKey || Now < _windRatedAt + Wind.RateEvery && _windRates > 0) return;
        (_windKey, _windRatedAt) = (key, Now);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        // was fällt oder fliegt, hält nichts und fängt für den Bau keinen Wind
        var parts = _pieces.Where(p => p != _held && !_windBroken.Contains(p) && (p.Body.Freeze || Motion(p).V < Tragwerk.LyingSpeed)).SelectMany(PartsOf).ToList();
        _windUse.Clear();
        foreach (var (id, use) in BuildingState.WindStrain(_host.Sim.World, _bpField, parts, CraftTies(), N(_windDir))) _windUse[id] = use;
        _windRateMs = Math.Max(_windRateMs, sw.Elapsed.TotalMilliseconds);
        _windRates++;
    }

    private float WindUse(Piece p) => _blowing && _windUse.TryGetValue(p.Id, out float use) ? use * WindSpeed * WindSpeed : 0f;

    /// <summary>Der größere Wert aus eigener Last und Wind.</summary>
    private float UseOf(Piece p) => Mathf.Max(_frame.GetValueOrDefault(p).Use, WindUse(p));

    /// <summary>Kraft des Winds auf ein Glied und wo sie angreift (Welt).</summary>
    private (Vector3 Force, Vector3 At) WindForce(Piece p, RigidBody3D b, Vector3 wind)
    {
        if (ClayWind(p, b, wind) is { } plate) return plate;
        if (ThatchWind(p, b) is { } roof) return roof;
        var tf = b.GlobalTransform;
        float q = 0.5f * Wind.Air;
        if (p.IsLeaves)
        {
            var rel = wind - b.LinearVelocity;
            float v = rel.Length();
            if (v < 1e-3f) return (Vector3.Zero, tf.Origin);
            var n = tf.Basis.Y.Normalized();
            float full = 0.78f * p.Length * Mathf.Max(p.Radius * 2f, 0.01f); // Ellipse aus Länge und Breite
            float face = full * (0.2f + 0.8f * Mathf.Abs(n.Dot(rel / v)));
            var drag = rel * (q * Wind.DragLeaves * face * v);
            // Auftrieb: flach liegend am stärksten, nur aus dem waagrechten Wind
            float vh = new Vector2(rel.X, rel.Z).Length();
            var lift = Vector3.Up * (q * Wind.LiftLeaves * full * vh * vh * Mathf.Abs(n.Y));
            return (drag + lift, tf.Origin);
        }
        if (p.IsStick)
        {
            // je Stück des Stocks in diesem Glied: Strömung quer zur Achse
            var total = Vector3.Zero;
            var moment = Vector3.Zero;
            int part = p.Chain is { } c ? Array.IndexOf(c.Bodies, b) : -1;
            for (int i = 0; i < p.Segs.Count; i++)
            {
                if (part >= 0 && p.Chain!.SegPart[i] != part) continue;
                var (a0, a1, r) = p.Segs[i];
                var w0 = tf * a0; var w1 = tf * a1;
                var axis = w1 - w0;
                float len = axis.Length();
                if (len < 1e-4f) continue;
                axis /= len;
                var mid = (w0 + w1) / 2f;
                var rel = wind - b.LinearVelocity;
                var perp = rel - axis * rel.Dot(axis);
                var f = perp * (q * Wind.DragStick * len * 2f * r * perp.Length());
                total += f;
                moment += (mid - tf.Origin).Cross(f);
            }
            if (total.LengthSquared() < 1e-9f) return (Vector3.Zero, tf.Origin);
            // Angriffspunkt so, dass das Drehmoment ungefähr stimmt (Punkt auf der Wirkungslinie nächst zur Mitte)
            var at = tf.Origin + total.Cross(moment) / total.LengthSquared();
            return (total, at);
        }
        {
            var rel = wind - b.LinearVelocity;
            float size = p.Points.Length > 0 ? p.Points.Max(pt => pt.Length()) : 0.2f;
            var f = rel * (q * Wind.DragStone * size * size * 1.5f * rel.Length());
            return (f, tf.Origin);
        }
    }

    /// <summary>Ein schweres Teil, das auf dem Bündel liegt (berührt die Oberseite, viel schwerer), mit dem Berührpunkt.</summary>
    private (RigidBody3D Body, Vector3 At)? CarrierOf(RigidBody3D leaf)
    {
        var st = PhysicsServer3D.BodyGetDirectState(leaf.GetRid());
        if (st == null) return null;
        (RigidBody3D, Vector3)? best = null;
        float bestMass = leaf.Mass * Wind.CarrierRatio;
        for (int i = 0; i < st.GetContactCount(); i++)
        {
            if (st.GetContactColliderObject(i) is not RigidBody3D other || other.Freeze) continue;
            if (other.Mass < bestMass) continue;
            // liegt es oben auf (Berührpunkt auf der Oberseite des Bündels, auch auf schrägem Dach)?
            var at = st.GetContactColliderPosition(i);
            if ((at - leaf.GlobalPosition).Dot(leaf.GlobalBasis.Y.Normalized()) < 0.005f) continue;
            bestMass = other.Mass;
            best = (other, at);
        }
        return best;
    }

    /// <summary>Steht etwas gegen den Wind vor dem Glied? Dann weht dort nur noch ein Teil.</summary>
    private float ShelterOf(PhysicsDirectSpaceState3D space, Piece p, RigidBody3D b)
    {
        // etwas über dem Glied: flach daneben liegende Bündel geben keinen Windschatten, eine Wand oder ein Stein schon
        var from = b.GlobalPosition + Vector3.Up * 0.15f;
        return space.Ray(from, from - _windDir * Wind.ShelterReach, PieceLayer, RidsOf(BodiesOf(p))) != null ? Wind.ShelterShare : 1f;
    }

    private void StopWind()
    {
        _blowing = false;
        _windStage = -1;
        _windView = null;
        _windStart.Clear();
        _shelter.Clear();
        _windUse.Clear();
        _windBroken.Clear();
        if (_windBtn != null) { _windBtn.SetPressedNoSignal(false); _windBtn.Text = "Windprobe"; }
        if (_weatherLabel != null) ShowWeather("");
    }
}
