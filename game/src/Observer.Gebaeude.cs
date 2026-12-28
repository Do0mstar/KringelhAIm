using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Der eine Knopf „Bauen“ (Adrian, 23.12.2026: „dass wir nur noch einen Bauen-Button haben“): Er zeigt das Feld an der Maus
/// (grün passt, rot nicht), ein Klick öffnet dort den Baumodus mit dem Baukasten. Was man baut, erkennt das Spiel (ADR 0026).
/// </summary>
public partial class Observer
{
    private MeshInstance3D _footprint = null!;
    private int _hoverField = -1;

    private void CreateBuildingTool()
    {
        _footprint = new MeshInstance3D { Mesh = Ring, Visible = false, Scale = new Vector3(1, 0.2f, 1), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        GetNode<Node3D>("../Presentation").AddChild(_footprint);
    }

    /// <summary>Kann man auf diesem Feld frei bauen oder weiterbauen?</summary>
    private bool CanBuildAt(int f) => _host.Sim.World.Building is var b && (b.CraftAt(f) != null || b.CanCraftOn(_host.Sim.World, f));

    /// <returns>true, wenn das Ereignis zum Werkzeug Bauen gehörte.</returns>
    private bool HandleBuildingTool(InputEvent e)
    {
        var w = _host.Sim.World;
        switch (e)
        {
            case InputEventMouseMotion mm:
            {
                int over = PickField(mm.Position, out _);
                if (over != _hoverField) BuildHint = "";
                _hoverField = over;
                return false;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb:
            {
                int f = PickField(mb.Position, out _);
                if (f < 0) return true;
                // steht hier schon etwas frei Gebautes, geht es damit weiter (ADR 0026)
                if (CanBuildAt(f)) StartBauPhysik(f);
                else BuildHint = "Hier geht das nicht: Nebel, Wasser, Lager, Acker, Boot oder Haus";
                return true;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                Tool.Waehle(Werkzeug.Beobachten);
                return true;
        }
        return false;
    }

    private void ProcessBuildingTool()
    {
        var w = _host.Sim.World;
        // Grundriss an der Maus
        bool show = Tool.Werkzeug == Werkzeug.Basteln && _hoverField >= 0;
        _footprint.Visible = show;
        if (show)
        {
            var t = w.Terrain;
            _footprint.Position = HexMetrics.Center(t, _hoverField, t.Layers[_hoverField]) + _terrain.Position + new Vector3(0, 0.03f, 0);
            _footprint.MaterialOverride = CanBuildAt(_hoverField) ? OkMat : BadMat;
        }
        if (Tool.Werkzeug != Werkzeug.Basteln) (_hoverField, BuildHint) = (-1, "");
    }
}
