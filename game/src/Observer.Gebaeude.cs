using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Bauablauf aus Spielersicht (plan-m1-lagerfeuer.md, M1 Schritt 3): Der Knopf eines Gebäudetyps zeigt seinen Grundriss
/// an der Maus (grün passt, rot nicht), ein Klick legt den Bauraum an und öffnet den Baumodus. Dort steht links die Liste
/// der Bauregeln mit Haken und Kreuz; „Fertig planen“ geht erst, wenn alle erfüllt sind, dann bauen die Förmlinge.
/// </summary>
public partial class Observer
{
    private MeshInstance3D _footprint = null!;
    private int _hoverField = -1;
    private PanelContainer _rulesPanel = null!;
    private Label _rulesTitle = null!;
    private RichTextLabel _rulesText = null!;
    private readonly Dictionary<string, (bool Ok, double FlashUntil)> _ruleFlash = new();
    private Button _finish = null!;
    private string _rulesShown = "";

    private void CreateBuildingTool(CanvasLayer layer)
    {
        _footprint = new MeshInstance3D { Mesh = Ring, Visible = false, Scale = new Vector3(1, 0.2f, 1), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        GetNode<Node3D>("../Presentation").AddChild(_footprint);

        _rulesPanel = MakePanel();
        _rulesPanel.CustomMinimumSize = new Vector2(380, 0);
        _rulesPanel.Visible = false;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        _rulesTitle = new Label();
        _rulesTitle.AddThemeFontSizeOverride("font_size", 20);
        _rulesText = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(350, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _rulesText.AddThemeFontSizeOverride("normal_font_size", 16);
        _finish = new Button { Text = "Fertig planen", FocusMode = Control.FocusModeEnum.None };
        _finish.Pressed += FinishPlanning;
        box.AddChild(_rulesTitle);
        box.AddChild(_rulesText);
        box.AddChild(_finish);
        _rulesPanel.AddChild(box);
        layer.AddChild(_rulesPanel);
        _rulesPanel.Position = new Vector2(12, 84); // in ProcessBuildingTool unter die Kopfleiste gesetzt
    }

    /// <returns>true, wenn das Ereignis zum Werkzeug Gebäude gehörte.</returns>
    private bool HandleBuildingTool(InputEvent e)
    {
        var w = _host.Sim.World;
        switch (e)
        {
            case InputEventMouseMotion mm:
                _hoverField = PickField(mm.Position, out _);
                return false;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb:
            {
                int f = PickField(mb.Position, out _);
                // Versuch „Schlafplatz“ (Schritt 1, nur Darstellung): Gerüst aus Stöcken, Gabeln und Stangen
                if (Tool.GebaeudeTyp == ToolState.SchlafplatzVersuch)
                {
                    if (f >= 0 && w.Building.CanPlanForms(w, f)) StartBauPhysik(f, BauArt.Schlafplatz);
                    else if (f >= 0) FormInfo = "Hier geht kein Schlafplatz: Nebel, Wasser, Lager, Acker, Boot, Haus oder schon ein Bauraum";
                    return true;
                }
                var type = BuildingTypeCatalog.Get(Tool.GebaeudeTyp);
                if (f < 0 || type == null) return true;
                if (!w.Building.CanPlanForms(w, f))
                {
                    FormInfo = $"Hier geht keine {type.Name}: Nebel, Wasser, Lager, Acker, Boot, Haus oder schon ein Bauraum";
                    return true;
                }
                // Versuch „Bauen mit Physik“: die Feuerstelle legt man aus vorgegebenen Steinen und Stöcken
                if (type.Id == Sim.Bauen.FireSystem.FireplaceId) { StartBauPhysik(f); return true; }
                Tool.Waehle(Werkzeug.Formen);
                EnterFormPlot(f, type);
                // für eine Feuerstelle passen Feldsteine am besten
                if (type.Ring != null) Tool.SetzeFormMaterial(type.Ring.Material);
                return true;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                Tool.Waehle(Werkzeug.Beobachten);
                return true;
        }
        return false;
    }

    /// <summary>„Fertig planen“: Förmlinge dürfen bauen, der Baumodus endet.</summary>
    private void FinishPlanning()
    {
        if (Bauraum is not { } plot || !plot.FinishPlanning()) return;
        Tool.Waehle(Werkzeug.Beobachten);
    }

    private void ProcessBuildingTool()
    {
        var w = _host.Sim.World;
        // Grundriss an der Maus
        bool show = Tool.Werkzeug == Werkzeug.Gebaeude && _hoverField >= 0;
        _footprint.Visible = show;
        if (show)
        {
            var t = w.Terrain;
            _footprint.Position = HexMetrics.Center(t, _hoverField, t.Layers[_hoverField]) + _terrain.Position + new Vector3(0, 0.03f, 0);
            _footprint.MaterialOverride = w.Building.CanPlanForms(w, _hoverField) ? OkMat : BadMat;
        }
        if (Tool.Werkzeug != Werkzeug.Gebaeude) _hoverField = -1;

        // Regelliste im Baumodus
        var plot = Tool.Werkzeug == Werkzeug.Formen ? Bauraum : null;
        _rulesPanel.Visible = plot != null;
        _rulesPanel.Position = new Vector2(12, BelowTopBar());
        if (plot == null) return;
        var sb = new StringBuilder();
        // Haken grün, Kreuz rot; eine Regel, die gerade erfüllt wurde, blitzt kurz auf
        double now = Time.GetTicksMsec() / 1000.0;
        foreach (var r in plot.Rules())
        {
            string id = $"{plot.Id}:{r.Text.Split('(')[0]}";
            double flash = 0;
            if (_ruleFlash.TryGetValue(id, out var was)) flash = !was.Ok && r.Ok ? now + 0.9 : was.FlashUntil;
            _ruleFlash[id] = (r.Ok, flash);
            string mark = r.Ok ? "[color=#8ef09a]✓[/color]" : "[color=#ff8f80]✗[/color]";
            string line = $"{mark}  {r.Text}";
            bool blink = now < flash && (int)(now * 6) % 2 == 0;
            sb.AppendLine(now < flash ? $"[bgcolor=#{(blink ? "4f8a2f" : "35602a")}]{line}[/bgcolor]" : line);
        }
        int built = plot.Shapes.Count(s => s.Built);
        sb.Append(plot.Complete ? $"Fertig gebaut: {plot.Name} steht."
            : plot.Planned ? $"Wird gebaut: {built} von {plot.Shapes.Count} Blöcken"
            : $"Noch in Planung: {plot.Shapes.Count} Blöcke, die Förmlinge warten auf „Fertig planen“");
        string text = $"{plot.Name}|{sb}";
        if (text == _rulesShown) return;
        _rulesShown = text;
        _rulesTitle.Text = plot.Type != null ? $"{plot.Name}: Bauregeln" : "Freier Bau: Bauregeln";
        _rulesText.Text = sb.ToString();
        _finish.Disabled = plot.Planned || !plot.RulesOk;
        _finish.Text = plot.Planned ? "Geplant" : "Fertig planen";
        _rulesPanel.Size = _rulesPanel.GetCombinedMinimumSize();
    }
}
