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
/// Jedes brennende oder glühende Feuer zeigt einen warmen Lichtkreis auf seinem Feld.
/// </summary>
public partial class Observer
{
    private const float NachlegenMenge = 5f;
    private PanelContainer _firePanel = null!;
    private Label _fireText = null!;
    private Button _nachlegen = null!;
    private readonly List<(Recipe Recipe, Button Button)> _kochen = new();
    private const float KochMenge = 5f;
    private readonly List<(MeshInstance3D Mesh, StandardMaterial3D Mat)> _fireGlows = new();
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
        var plot = _field >= 0 ? w.Building.FormPlotAt(_field) : null;
        var fire = plot != null && plot.Complete ? fireSys?.FireOf(plot.Id) : null;
        _firePanel.Visible = fire != null;
        if (fire != null)
        {
            string text = "Feuer: " + FireState(fire, fireSys!) + (fire.Lit ? "" : " — Äste nachlegen");
            if (fire.Cooking is { Raw: > 0.001f } job)
                text += $"\n{job.Recipe.Name}: noch {job.Raw:0.#} roh, fertig in {job.Raw * job.Recipe.MinutesPerUnit:0} Minuten" + (fire.Lit ? "" : " (gart nur mit Flamme)");
            else if (fire.Cooking is { Done: > 0.001f } done)
                text += $"\n{done.Recipe.OutputGood.Name} fertig ({done.Done:0}), liegt am Feuer";
            bool standing = AmFeuer(w, plot!.Field);
            float lagerAeste = w.Stacks.Total(w.Village.StorageFields, g => g.Id == FireSystem.FuelGood);
            bool voll = fire.Fuel > fireSys!.MaxFuel - 0.5f;
            _nachlegen.Disabled = !standing || lagerAeste < 0.5f || voll;
            _nachlegen.Text = !standing ? "Spielfigur muss am Feuer stehen"
                : voll ? "Feuer ist voll"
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

        // Lichtkreis an jedem brennenden oder glühenden Feuer
        int n = 0;
        if (fireSys != null)
            foreach (var warm in fireSys.Fires)
            {
                if (!warm.Warm) continue;
                if (n == _fireGlows.Count) _fireGlows.Add(NewGlow());
                var (mesh, mat) = _fireGlows[n++];
                var t = w.Terrain;
                mesh.Position = HexMetrics.Center(t, warm.Field, t.Layers[warm.Field]) + _terrain.Position + new Vector3(0, 0.04f, 0);
                float s = 0.8f + 0.6f * warm.Intensity;
                mesh.Scale = new Vector3(s, 0.3f, s);
                mat.AlbedoColor = warm.Lit ? new Color(1f, 0.45f, 0.1f, 0.35f + 0.45f * warm.Intensity)
                    : new Color(0.75f, 0.2f, 0.05f, 0.2f + 0.5f * warm.Intensity); // Glut: dunkler, roter
                mesh.Visible = true;
            }
        for (int i = n; i < _fireGlows.Count; i++) _fireGlows[i].Mesh.Visible = false;
    }


    /// <summary>Steht die Spielfigur am Feuer: auf seinem Feld oder einem Nachbarfeld?</summary>
    private static bool AmFeuer(Sim.Core.World w, int fireField) =>
        w.Village.Player is { Alive: true, Field: int f }
        && w.Terrain.CoordOf(f).DistanceTo(w.Terrain.CoordOf(fireField)) <= 1;
    private (MeshInstance3D, StandardMaterial3D) NewGlow()
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.45f, 0.1f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        var mesh = new MeshInstance3D { Mesh = Ring, Visible = false, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        GetNode<Node3D>("../Presentation").AddChild(mesh);
        return (mesh, mat);
    }

    /// <summary>Äste aus dem Lager ins Feuer legen, höchstens so viele, wie es noch nimmt; die Spielfigur muss auf dem Feuerfeld stehen.</summary>
    private void Nachlegen()
    {
        var w = _host.Sim.World;
        if (_field < 0 || w.Building.FormPlotAt(_field) is not { Complete: true } plot) return;
        var fireSys = _host.Sim.Systems.OfType<FireSystem>().FirstOrDefault();
        if (fireSys?.FireOf(plot.Id) is not { } fire) return;
        if (!AmFeuer(w, plot.Field)) return;
        float want = Math.Min(NachlegenMenge, fireSys.MaxFuel - fire.Fuel);
        var aeste = GoodsCatalog.Get(FireSystem.FuelGood);
        float got = 0f;
        foreach (int field in w.Village.StorageFields)
        {
            if (want - got <= 0.01f) break;
            got += w.Stacks.Take(field, aeste, want - got);
        }
        if (got <= 0.01f) return;
        float taken = fireSys.AddFuel(w, plot.Id, got);
        if (got - taken > 0.01f) w.Stacks.Put(w.Village.StorageFields.First(), aeste, got - taken); // nichts geht verloren
        _fireShown = ""; // Text sofort aktualisieren
    }

    /// <summary>Rohware aus dem Lager ans Feuer legen, höchstens so viel, wie es nimmt; die Spielfigur muss auf dem Feuerfeld stehen.</summary>
    private void Kochen(Recipe r)
    {
        var w = _host.Sim.World;
        if (_field < 0 || w.Building.FormPlotAt(_field) is not { Complete: true } plot) return;
        var fireSys = _host.Sim.Systems.OfType<FireSystem>().FirstOrDefault();
        if (fireSys?.FireOf(plot.Id) is not { Lit: true }) return;
        if (!AmFeuer(w, plot.Field)) return;
        float got = 0f;
        foreach (int field in w.Village.StorageFields)
        {
            if (KochMenge - got <= 0.01f) break;
            got += w.Stacks.Take(field, r.InputGood, KochMenge - got);
        }
        if (got <= 0.01f) return;
        float taken = fireSys.StartCooking(w, plot.Id, r, got);
        if (got - taken > 0.01f) w.Stacks.Put(w.Village.StorageFields.First(), r.InputGood, got - taken); // nichts geht verloren
        _fireShown = "";
    }
}
