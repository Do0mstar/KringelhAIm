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
/// Stärke); „5 Äste nachlegen“ holt Äste aus dem Lager ins Feuer — die Spielfigur muss dafür auf dem Feld stehen.
/// Jedes brennende oder glühende Feuer zeigt einen warmen Lichtkreis auf seinem Feld.
/// </summary>
public partial class Observer
{
    private const float NachlegenMenge = 5f;
    private PanelContainer _firePanel = null!;
    private Label _fireText = null!;
    private Button _nachlegen = null!;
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
            bool standing = w.Village.Player is { Alive: true, Field: int f } && f == plot!.Field;
            float lagerAeste = w.Stacks.Total(w.Village.StorageFields, g => g.Id == FireSystem.FuelGood);
            bool voll = fire.Fuel > fireSys!.MaxFuel - 0.5f;
            _nachlegen.Disabled = !standing || lagerAeste < 0.5f || voll;
            _nachlegen.Text = !standing ? "Spielfigur muss auf dem Feld stehen"
                : voll ? "Feuer ist voll"
                : lagerAeste < 0.5f ? "Keine Äste im Lager"
                : "5 Äste nachlegen";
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
        if (w.Village.Player is not { Alive: true, Field: int f } || f != plot.Field) return;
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
}
