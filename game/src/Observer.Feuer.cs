using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Game;

/// <summary>
/// Feuer aus Spielersicht (M1 Schritt 4): Das gewählte Feld mit Feuerstelle zeigt den Feuerzustand (Brennstoff,
/// Stärke); „5 Äste nachlegen“ holt Äste aus dem Lager ins Feuer — die Spielfigur muss dafür am Feuer stehen (auf dem Feld oder daneben).
/// Jedes brennende Feuer zeigt eine flackernde Low-Poly-Flamme mit warmem Licht, glühendes eine dunkle Glut.
/// </summary>
public partial class Observer
{
    private const float NachlegenMenge = 5f;
    private PanelContainer _firePanel = null!;
    private Label _fireText = null!;
    private Button _nachlegen = null!;
    private readonly List<(Recipe Recipe, Button Button)> _kochen = new();
    private const float KochMenge = 5f;
    private readonly List<FireView> _fireViews = new();
    private Control? _topBar;
    private string _fireShown = "";

    private void CreateFireTool(CanvasLayer layer)
    {
        _firePanel = MakePanel();
        _firePanel.CustomMinimumSize = new Vector2(380, 0);
        _firePanel.Visible = false;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        _fireText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(350, 0) };
        _fireText.AddThemeFontSizeOverride("font_size", 16);
        _nachlegen = new Button { Text = "5 Äste nachlegen", FocusMode = Control.FocusModeEnum.None };
        _nachlegen.Pressed += Nachlegen;
        box.AddChild(_fireText);
        box.AddChild(_nachlegen);
        foreach (var r in RecipeCatalog.Default)
        {
            var b = new Button { Text = $"{r.Name} (5)", FocusMode = Control.FocusModeEnum.None };
            b.Pressed += () => Kochen(r);
            box.AddChild(b);
            _kochen.Add((r, b));
        }
        _firePanel.AddChild(box);
        layer.AddChild(_firePanel);
        _firePanel.Position = new Vector2(12, 84);
    }

    /// <summary>Text für den Feuerzustand, auch für das Infofenster.</summary>
    public static string FireState(Fire fire, FireSystem sys)
    {
        if (fire.Lit)
        {
            float stunden = fire.Fuel / sys.FuelPerDay * 24f;
            return $"brennt, {fire.Fuel:0} von {sys.MaxFuel:0} Ästen, reicht noch {(stunden < 1f ? $"{stunden * 60f:0} Minuten" : $"{stunden:0.0} Stunden")}";
        }
        return fire.Glow ? "Glut, bald erloschen" : "erloschen";
    }

    private void ProcessFire()
    {
        var w = _host.Sim.World;
        var fireSys = _host.Sim.Systems.OfType<FireSystem>().FirstOrDefault();

        // Feuer-Panel am gewählten Feld
        var fire = FireHere(w, fireSys);
        _firePanel.Visible = fire != null;
        if (fire != null)
        {
            int sticks = SticksReady(w, fire);
            string text = "Feuer: " + (sticks > 0 && !fire.Warm ? $"aus, {(sticks == 1 ? "ein Stock liegt" : $"{sticks} Stöcke liegen")} bereit" : FireState(fire, fireSys!) + (fire.Lit ? "" : " — Äste nachlegen"));
            if (fire.Cooking is { Raw: > 0.001f } job)
                text += $"\n{job.Recipe.Name}: noch {job.Raw:0.#} roh, fertig in {job.Raw * job.Recipe.MinutesPerUnit:0} Minuten" + (fire.Lit ? "" : " (gart nur mit Flamme)");
            else if (fire.Cooking is { Done: > 0.001f } done)
                text += $"\n{done.Recipe.OutputGood.Name} fertig ({done.Done:0}), liegt am Feuer";
            bool standing = AmFeuer(w, fire.Field);
            float lagerAeste = w.Stacks.Total(w.Village.StorageFields, g => g.Id == FireSystem.FuelGood);
            bool voll = fire.Fuel > fireSys!.MaxFuel - 0.5f;
            _nachlegen.Disabled = !standing || lagerAeste < 0.5f && sticks == 0 || voll;
            _nachlegen.Text = !standing ? "Spielfigur muss am Feuer stehen"
                : voll ? "Feuer ist voll"
                : sticks > 0 ? "Anzünden"
                : lagerAeste < 0.5f ? "Keine Äste im Lager"
                : "5 Äste nachlegen";
            foreach (var (r, b) in _kochen)
            {
                float roh = w.Stacks.Total(w.Village.StorageFields, g => g.Id == r.Input);
                bool anderes = fire.Cooking is { Raw: > 0.001f } c && c.Recipe.Id != r.Id;
                b.Disabled = !standing || !fire.Lit || roh < 0.5f || anderes;
                b.Text = !fire.Lit ? $"{r.Name}: Feuer brennt nicht"
                    : roh < 0.5f ? $"{r.Name}: kein {r.InputGood.Name} im Lager"
                    : anderes ? $"{r.Name}: Feuer ist belegt"
                    : $"{r.Name} ({Math.Min(KochMenge, roh):0} aus dem Lager)";
                b.Visible = standing;
            }
            if (text != _fireShown) { _fireShown = text; _fireText.Text = text; }
            _firePanel.Size = _firePanel.GetCombinedMinimumSize();
        }

        // Flamme und warmes Licht an jedem brennenden oder glühenden Feuer
        int n = 0;
        float zeit = Time.GetTicksMsec() / 1000f;
        if (fireSys != null)
            foreach (var warm in fireSys.Fires)
            {
                if (!warm.Warm) continue;
                if (n == _fireViews.Count) _fireViews.Add(new FireView(GetNode<Node3D>("../Presentation")));
                var t = w.Terrain;
                var pos = FlameAnchor(w, warm) + _terrain.Position;
                // im Steinkreis so groß, dass die Flamme hineinpasst
                _fireViews[n].ScaleTo(w.Building.SpotById(warm.SpotId) is { } spot ? Mathf.Clamp(spot.Shape.Size * 1.1f, 0.45f, 1f) : 1f);
                _fireViews[n++].Show(pos, warm.Lit, warm.Intensity, zeit + warm.Field * 1.7f);
            }
        for (int i = n; i < _fireViews.Count; i++) _fireViews[i].Hide();
        _firePanel.Position = new Vector2(12, BelowTopBar());
    }

    /// <summary>Das Feuer am gewählten Feld: ein fertiger Bauraum oder eine frei gebaute Feuerstelle (ADR 0026), sonst null.</summary>
    private Fire? FireHere(Sim.Core.World w, FireSystem? sys)
    {
        if (_field < 0 || sys == null || BauPhysikAktiv) return null;
        if (w.Building.FormPlotAt(_field) is { Complete: true } plot) return sys.FireOf(plot.Id);
        var spot = w.Building.CraftAt(_field)?.Spots.FirstOrDefault(s => s.Kind == SpotKind.Fireplace && s.Field == _field && s.Shape.Problem == null);
        return spot == null ? null : sys.FireOfSpot(spot.Id);
    }

    /// <summary>Stöcke, die im Ring liegen und nur noch angezündet werden müssen.</summary>
    private static int SticksReady(Sim.Core.World w, Fire fire) =>
        !fire.Lit && w.Building.SpotById(fire.SpotId) is { } spot ? FireSystem.SticksIn(spot) : 0;

    /// <summary>
    /// Wo die Flamme sitzt: oben auf dem Brennholz (den Blöcken aus Ästen) der Feuerstelle, sonst auf der Feldmitte.
    /// </summary>
    private static Vector3 FlameAnchor(Sim.Core.World w, Fire fire)
    {
        var t = w.Terrain;
        if (fire.SpotId >= 0 && w.Building.SpotById(fire.SpotId) is { } spot) return InWorld(w, spot.Site, spot.Shape.Center with { Y = 0.05f });
        if (w.Building.FormPlotById(fire.PlotId) is not { } plot) return HexMetrics.Center(t, fire.Field, t.Layers[fire.Field]);
        var origin = HexMetrics.Center(t, plot.Field, plot.Layer);
        Vector3? best = null;
        foreach (var s in plot.Shapes)
        {
            if (s.Material.Good != FireSystem.FuelGood) continue;
            var (center, size) = Views.FormView.Placement(s);
            var top = new Vector3(center.X, center.Y + size.Y / 2f, center.Z);
            if (best == null || top.Y > best.Value.Y) best = top;
        }
        return origin + (best ?? Vector3.Zero);
    }
    /// <summary>Oberkante für Panels links oben: unter der Kopfleiste, damit sie ihren Titel nicht verdeckt.</summary>
    private float BelowTopBar()
    {
        _topBar ??= GetTree().Root.FindChild("TopBar", true, false) as Control;
        return _topBar is { Visible: true } bar ? bar.GetGlobalRect().End.Y + 12f : 84f;
    }
    /// <summary>Steht die Spielfigur am Feuer: auf seinem Feld oder einem Nachbarfeld?</summary>
    private static bool AmFeuer(Sim.Core.World w, int fireField) =>
        w.Village.Player is { Alive: true, Field: int f }
        && w.Terrain.CoordOf(f).DistanceTo(w.Terrain.CoordOf(fireField)) <= 1;

    /// <summary>Äste aus dem Lager ins Feuer legen, höchstens so viele, wie es noch nimmt; die Spielfigur muss auf dem Feuerfeld stehen.</summary>
    private void Nachlegen()
    {
        var w = _host.Sim.World;
        var fireSys = _host.Sim.Systems.OfType<FireSystem>().FirstOrDefault();
        if (FireHere(w, fireSys) is not { } fire || !AmFeuer(w, fire.Field)) return;
        if (SticksReady(w, fire) > 0)
        {
            fireSys!.Kindle(w, w.Building.SpotById(fire.SpotId)!, 0f);
            _fireShown = "";
            return;
        }
        float want = Math.Min(NachlegenMenge, fireSys!.MaxFuel - fire.Fuel);
        var aeste = GoodsCatalog.Get(FireSystem.FuelGood);
        float got = 0f;
        foreach (int field in w.Village.StorageFields)
        {
            if (want - got <= 0.01f) break;
            got += w.Stacks.Take(field, aeste, want - got);
        }
        if (got <= 0.01f) return;
        float taken = fireSys.AddFuel(w, fire.PlotId, got);
        if (got - taken > 0.01f) w.Stacks.Put(w.Village.StorageFields.First(), aeste, got - taken); // nichts geht verloren
        _fireShown = ""; // Text sofort aktualisieren
    }

    /// <summary>Rohware aus dem Lager ans Feuer legen, höchstens so viel, wie es nimmt; die Spielfigur muss auf dem Feuerfeld stehen.</summary>
    private void Kochen(Recipe r)
    {
        var w = _host.Sim.World;
        var fireSys = _host.Sim.Systems.OfType<FireSystem>().FirstOrDefault();
        if (FireHere(w, fireSys) is not { Lit: true } fire || !AmFeuer(w, fire.Field)) return;
        float got = 0f;
        foreach (int field in w.Village.StorageFields)
        {
            if (KochMenge - got <= 0.01f) break;
            got += w.Stacks.Take(field, r.InputGood, KochMenge - got);
        }
        if (got <= 0.01f) return;
        float taken = fireSys!.StartCooking(w, fire.PlotId, r, got);
        if (got - taken > 0.01f) w.Stacks.Put(w.Village.StorageFields.First(), r.InputGood, got - taken); // nichts geht verloren
        _fireShown = "";
    }
}

/// <summary>
/// Darstellung eines Feuers: Flammenzungen aus niedrigen Kegeln, die flackern, darunter ein Glutkern, dazu ein warmes
/// Punktlicht, das nachts Boden und Förmlinge am Feuer erhellt. Glut: nur der dunkelrote Kern und ein schwaches Licht.
/// </summary>
internal sealed class FireView
{
    private static readonly CylinderMesh Tongue = new() { TopRadius = 0f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 5, Rings = 1 };
    private static readonly SphereMesh Core = new() { Radius = 0.5f, Height = 0.5f, RadialSegments = 6, Rings = 2, IsHemisphere = true };
    // Lage der Flammenzungen: (x, z, Grundhöhe, Breite)
    private static readonly (float X, float Z, float H, float W)[] Tongues =
    {
        (0f, 0f, 0.42f, 0.17f), (0.07f, 0.04f, 0.3f, 0.12f), (-0.07f, 0.03f, 0.28f, 0.12f),
        (0.02f, -0.07f, 0.32f, 0.12f), (-0.03f, 0.08f, 0.22f, 0.1f),
    };
    private static readonly Color[] TongueColors =
    {
        new(1f, 0.82f, 0.3f), new(1f, 0.55f, 0.12f), new(1f, 0.5f, 0.1f), new(1f, 0.62f, 0.15f), new(1f, 0.4f, 0.08f),
    };

    private readonly Node3D _root = new() { Visible = false };
    private readonly MeshInstance3D[] _tongues = new MeshInstance3D[Tongues.Length];
    private readonly MeshInstance3D _core;
    private readonly StandardMaterial3D _coreMat;
    private readonly OmniLight3D _light;

    public FireView(Node3D parent)
    {
        for (int i = 0; i < _tongues.Length; i++)
        {
            var mat = new StandardMaterial3D { AlbedoColor = TongueColors[i], ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
            _tongues[i] = new MeshInstance3D { Mesh = Tongue, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _root.AddChild(_tongues[i]);
        }
        _coreMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        _core = new MeshInstance3D { Mesh = Core, MaterialOverride = _coreMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _root.AddChild(_core);
        _light = new OmniLight3D { LightColor = new Color(1f, 0.6f, 0.28f), OmniRange = 3.2f, OmniAttenuation = 1.4f, ShadowEnabled = false };
        _root.AddChild(_light);
        parent.AddChild(_root);
    }

    /// <param name="phase">Zeit in Sekunden, je Feuer versetzt, damit nicht alle gleich flackern.</param>
    public void Show(Vector3 pos, bool lit, float intensity, float phase)
    {
        _root.Visible = true;
        _root.Position = pos;
        float size = 0.75f + 0.55f * Mathf.Clamp(intensity, 0f, 1f);
        for (int i = 0; i < _tongues.Length; i++)
        {
            var (x, z, h, wdt) = Tongues[i];
            var m = _tongues[i];
            m.Visible = lit;
            if (!lit) continue;
            // Flackern: zwei überlagerte Schwingungen je Zunge, Höhe stärker als Breite
            float f = 0.82f + 0.12f * Mathf.Sin(phase * (7.3f + i * 1.9f) + i) + 0.08f * Mathf.Sin(phase * (13.1f + i * 2.3f) + 2 * i);
            float height = h * size * f;
            m.Scale = new Vector3(wdt * size, height, wdt * size);
            m.Position = new Vector3(x * size, 0.06f + height / 2f, z * size);
            m.Rotation = new Vector3(0.08f * Mathf.Sin(phase * 3.1f + i), i * 1.3f, 0.08f * Mathf.Cos(phase * 2.7f + i));
        }
        _core.Scale = lit ? new Vector3(0.3f, 0.3f, 0.3f) : new Vector3(0.36f, 0.22f, 0.36f) * (0.8f + 0.2f * intensity);
        _core.Position = new Vector3(0, 0.02f, 0);
        float pulse = 0.85f + 0.15f * Mathf.Sin(phase * 1.7f);
        _coreMat.AlbedoColor = lit ? new Color(1f, 0.35f, 0.05f) : new Color(0.55f + 0.4f * intensity * pulse, 0.1f + 0.1f * intensity, 0.02f);
        float flicker = 0.88f + 0.08f * Mathf.Sin(phase * 9.7f) + 0.04f * Mathf.Sin(phase * 17.3f);
        _light.Position = new Vector3(0, 0.45f, 0);
        _light.LightEnergy = lit ? (1.2f + 1.4f * intensity) * flicker : (0.3f + 0.8f * intensity) * pulse;
        _light.OmniRange = lit ? 2.4f + 1.2f * intensity : 1.6f;
        _light.LightColor = lit ? new Color(1f, 0.6f, 0.28f) : new Color(0.9f, 0.3f, 0.1f);
    }

    public void Hide() => _root.Visible = false;

    /// <summary>Für Eltern mit anderem Maßstab (Bau-Versuch rechnet in Metern): gleicht deren Skalierung aus.</summary>
    public void ScaleTo(float s) => _root.Scale = new Vector3(s, s, s);
}
