using System;
using System.Linq;
using System.Text;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Game;

/// <summary>
/// Feuer aus Spielersicht (M1 Schritt 4): Das gewählte Feld mit Feuerstelle zeigt den Feuerzustand (Brennstoff,
/// Stärke); „5 Äste nachlegen“ holt Äste aus dem Lager ins Feuer — die Spielfigur muss dafür auf dem Feld stehen.
/// Ein brennendes Feuer zeigt einen warmen Lichtkreis auf seinem Feld.
/// </summary>
public partial class Observer
{
    private PanelContainer _firePanel = null!;
    private Label _fireText = null!;
    private Button _nachlegen = null!;
    private MeshInstance3D _fireGlow = null!;
    private StandardMaterial3D _glowMat = null!;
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

        _glowMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.45f, 0.1f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlphaScissorThreshold = 0.05f,
        };
        _fireGlow = new MeshInstance3D { Mesh = Ring, Visible = false, Scale = new Vector3(1f, 0.3f, 1f), MaterialOverride = _glowMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        GetNode<Node3D>("../Presentation").AddChild(_fireGlow);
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
            var sb = new StringBuilder();
            sb.AppendLine(fire.Lit ? $"Brennt: Brennstoff {fire.Fuel:0.0} von {fireSys!.MaxFuel:0} Ästen, Stärke {fire.Intensity * 100:0} %"
                : fire.Glow ? "Glut: bald erloschen — Brennstoff nachlegen"
                : "Erloschen: Brennstoff nachlegen");
            bool standing = w.Village.Player is { Alive: true, Field: int f } && f == plot!.Field;
            float lagerAeste = w.Stacks.Total(w.Village.StorageFields, g => g.Id == "aeste");
            _nachlegen.Disabled = !standing || lagerAeste < 0.5f;
            _nachlegen.Text = standing ? "5 Äste nachlegen" : "Spielfigur muss auf dem Feld stehen";
            string text = sb.ToString();
            if (text != _fireShown) { _fireShown = text; _fireText.Text = text; }
            _firePanel.Size = _firePanel.GetCombinedMinimumSize();
        }

        // Lichtkreis am brennenden Feuer
        var brennend = fireSys?.Fires.FirstOrDefault(f => f.Lit);
        if (brennend != null)
        {
            var t = w.Terrain;
            _fireGlow.Position = HexMetrics.Center(t, brennend.Field, t.Layers[brennend.Field]) + _terrain.Position + new Vector3(0, 0.04f, 0);
            float s = 0.8f + 0.6f * brennend.Intensity;
            _fireGlow.Scale = new Vector3(s, 0.3f, s);
            _glowMat.AlbedoColor = new Color(1f, 0.45f, 0.1f, 0.35f + 0.45f * brennend.Intensity);
            _fireGlow.Visible = true;
        }
        else _fireGlow.Visible = false;
    }

    /// <summary>Äste aus dem Lager ins Feuer legen; die Spielfigur muss auf dem Feuerfeld stehen.</summary>
    private void Nachlegen()
    {
        var w = _host.Sim.World;
        if (_field < 0 || w.Building.FormPlotAt(_field) is not { Complete: true } plot) return;
        var fireSys = _host.Sim.Systems.OfType<FireSystem>().FirstOrDefault();
        if (fireSys == null || w.Village.Player is not { Alive: true, Field: int f } || f != plot.Field) return;
        float remaining = 5f;
        foreach (int field in w.Village.StorageFields)
        {
            float got = w.Stacks.Take(field, GoodsCatalog.Get("aeste"), remaining);
            remaining -= got;
            if (remaining <= 0.01f) break;
        }
        float gelegt = 5f - Math.Max(0f, remaining);
        if (gelegt > 0.01f && fireSys.AddFuel(w, plot.Id, gelegt)) _fireShown = ""; // Text sofort aktualisieren
    }
}