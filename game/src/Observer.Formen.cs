using System;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Werkzeug Formen (ADR 0025, Plan M1 Schritt 2): Klick auf ein Feld macht es zum Bauraum, die Kamera geht nah heran
/// und das 0,5-m-Raster erscheint. Ziehen legt den Grundriss einer Form fest, die Höhe kommt aus der Werkzeugleiste;
/// die Vorschau ist grün, wenn danach alles steht, sonst rot. Rechtsklick nimmt die oberste Form unter der Maus zurück.
/// </summary>
public partial class Observer
{
    private int _formField = -1;
    private (int I, int J)? _formStart;
    private (int I, int J) _formEnd;
    private MeshInstance3D? _grid;
    private FormView _formView = null!;
    private float _normalMinSize = 10f;

    /// <summary>Der gewählte Bauraum, oder null.</summary>
    public FormPlot? Bauraum => _formField >= 0 ? _host.Sim.World.Building.FormPlotAt(_formField) : null;

    private void CreateForms()
    {
        _formView = new FormView { Name = "FormView" };
        _formView.Setup(_host.Sim.World.Building, _host.Sim.World.Terrain);
        _formView.Position = _terrain.Position;
        GetNode<Node3D>("../Presentation").AddChild(_formView);
        _normalMinSize = _rig.MinSize;
    }

    /// <summary>Punkt der Maus auf der Oberfläche des Bauraums, relativ zur Feldmitte (x, z in Einheiten).</summary>
    private (float X, float Y) FormLocal(Vector2 screen, FormPlot plot)
    {
        var t = _host.Sim.World.Terrain;
        var origin = HexMetrics.Center(t, plot.Field, plot.Layer);
        var p = RayOnPlane(screen, origin.Y);
        return (p.X - origin.X, p.Z - origin.Z);
    }

    /// <returns>true, wenn das Ereignis zum Werkzeug Formen gehörte.</returns>
    private bool HandleForms(InputEvent e)
    {
        var w = _host.Sim.World;
        var plot = Bauraum;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb:
            {
                if (plot != null)
                {
                    var (x, y) = FormLocal(mb.Position, plot);
                    var cell = FormGrid.CellAt(x, y);
                    if (FormGrid.InField(cell.I, cell.J))
                    {
                        _formStart = cell;
                        _formEnd = cell;
                        UpdateFormPreview();
                        return true;
                    }
                }
                int f = PickField(mb.Position, out _);
                // außerhalb des Bauraums: zu einem anderen Bauraum wechseln; ein neuer entsteht nur ohne gewählten Bauraum
                if (f >= 0 && (plot == null || w.Building.FormPlotAt(f) != null)) EnterFormPlot(f);
                return true;
            }
            case InputEventMouseMotion mm when _formStart != null && plot != null:
            {
                var (x, y) = FormLocal(mm.Position, plot);
                var cell = FormGrid.CellAt(x, y);
                if (cell != _formEnd) { _formEnd = cell; UpdateFormPreview(); }
                return false;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } when _formStart is { } start && plot != null:
            {
                var mat = MaterialCatalog.Get(Tool.FormMaterialId);
                if (mat != null && plot.Preview(Tool.Form, start, _formEnd, Tool.FormHoehe, mat).Problem == FormProblem.None)
                {
                    plot.Reopen(); // umbauen: der Bau ruht, bis wieder fertig geplant ist
                    plot.Add(Tool.Form, start, _formEnd, Tool.FormHoehe, mat);
                }
                CancelDrag();
                return true;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } rb:
            {
                if (_formStart != null) { CancelDrag(); return true; }
                if (plot == null) return false; // ohne Bauraum geht die Spielfigur wie sonst
                var (x, y) = FormLocal(rb.Position, plot);
                var (i, j) = FormGrid.CellAt(x, y);
                if (plot.TopShapeAt(i, j) is { } top) { plot.Reopen(); w.Building.RemoveForm(w, plot, top.Id); }
                return true;
            }
            case InputEventKey { Pressed: true, Keycode: Key.Backspace } when _formStart != null:
                CancelDrag();
                return true;
            case InputEventKey { Pressed: true } k:
                if (k.Keycode is Key.Plus or Key.Equal or Key.KpAdd) { Tool.SetzeFormHoehe(Tool.FormHoehe + 1); UpdateFormPreview(); return true; }
                if (k.Keycode is Key.Minus or Key.KpSubtract) { Tool.SetzeFormHoehe(Tool.FormHoehe - 1); UpdateFormPreview(); return true; }
                if (e.IsActionPressed("bauteil_wechsel")) { Tool.NaechsteForm(); UpdateFormPreview(); GetViewport().SetInputAsHandled(); return true; }
                if (e.IsActionPressed("material_wechsel")) { Tool.NaechstesFormMaterial(); UpdateFormPreview(); return true; }
                if (k.Keycode == Key.Delete && plot != null && plot.Shapes.Count == 0) { w.Building.RemoveFormPlot(w, plot.Field); LeaveFormPlot(); return true; }
                return false;
        }
        return false;
    }

    /// <summary>Macht ein Feld zum Bauraum: Kamera nah heran, Raster an.</summary>
    private void EnterFormPlot(int field, BuildingType? type = null)
    {
        var w = _host.Sim.World;
        var plot = w.Building.PlanForms(w, field, type);
        if (plot == null)
        {
            FormInfo = "Hier geht kein Bauraum (Nebel, Wasser, Lager, Acker, Boot oder Haus)";
            return;
        }
        _formField = field;
        _selected = null;
        _follow = false;
        FormInfo = "";
        _rig.MinSize = 1.5f;
        _rig.Position = HexMetrics.Center(w.Terrain, field, plot.Layer) + _terrain.Position;
        _cam.Size = 2.4f;
        DrawGrid(plot);
    }

    private void LeaveFormPlot()
    {
        CancelDrag();
        _formField = -1;
        _rig.MinSize = _normalMinSize;
        if (_cam.Size < _normalMinSize) _cam.Size = _normalMinSize;
        _grid?.QueueFree();
        _grid = null;
    }

    /// <summary>Hinweis außerhalb des Ziehens, etwa warum ein Feld nicht taugt.</summary>
    public string FormInfo { get; private set; } = "";

    /// <summary>Raster des Bauraums: die 32 Zellen als Linien knapp über dem Boden.</summary>
    private void DrawGrid(FormPlot plot)
    {
        _grid?.QueueFree();
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        float cs = FormGrid.CellSize, lift = 0.006f;
        foreach (var (i, j) in FormGrid.FieldCells)
        {
            var a = new Vector3(i * cs, lift, j * cs);
            var b = a + new Vector3(cs, 0, 0);
            var c = a + new Vector3(cs, 0, cs);
            var d = a + new Vector3(0, 0, cs);
            foreach (var (p, q) in new[] { (a, b), (b, c), (c, d), (d, a) }) { mesh.SurfaceAddVertex(p); mesh.SurfaceAddVertex(q); }
        }
        mesh.SurfaceEnd();
        _grid = new MeshInstance3D
        {
            Name = "Formraster", Mesh = mesh,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(1f, 0.95f, 0.7f, 0.75f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, NoDepthTest = true, RenderPriority = 5,
            },
            Position = HexMetrics.Center(_host.Sim.World.Terrain, plot.Field, plot.Layer) + _terrain.Position,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        GetNode<Node3D>("../Presentation").AddChild(_grid);
    }

    /// <summary>Vorschau der gezogenen Form, grün oder rot, und die Zeile für die Statusleiste.</summary>
    private void UpdateFormPreview()
    {
        var plot = Bauraum;
        var mat = MaterialCatalog.Get(Tool.FormMaterialId);
        if (_formStart is not { } start || plot == null || mat == null) return;
        ResetPreviewNode();
        var (shape, problem) = plot.Preview(Tool.Form, start, _formEnd, Tool.FormHoehe, mat);
        bool stands = problem == FormProblem.None && plot.WouldStand(Tool.Form, start, _formEnd, Tool.FormHoehe, mat);
        string good = GoodsName(mat);
        DragInfo = $"{Tool.FormName} {shape.Width}×{shape.Depth}×{shape.Height} aus {mat.Name}: {shape.Volume:0.00} m³, {shape.Cost} {good}"
            + problem switch
            {
                FormProblem.OutsideField => " · ragt über das Feld hinaus",
                FormProblem.TooHigh => $" · höher als {FormGrid.MaxHeight * FormGrid.CellMeters:0} m",
                FormProblem.TooSmall => " · zu klein für diese Form",
                _ => stands ? "" : " · kippt (Schwerpunkt nicht über der Auflage)",
            };
        var (center, size) = FormView.Placement(shape);
        var origin = HexMetrics.Center(_host.Sim.World.Terrain, plot.Field, plot.Layer);
        _preview!.AddChild(new MeshInstance3D
        {
            Mesh = FormView.MeshOf(shape.Kind), MaterialOverride = stands ? OkMat : BadMat,
            Position = origin + center, Scale = size, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static string GoodsName(BuildMaterial m) => Sim.Dorf.GoodsCatalog.Default.TryGetValue(m.Good, out var g) ? g.Name : m.Good;

    private void ProcessForms()
    {
        if (Tool.Werkzeug != Werkzeug.Formen && _formField >= 0) LeaveFormPlot();
        if (Tool.Werkzeug != Werkzeug.Formen) FormInfo = "";
    }

    /// <summary>Für Bildprüfungen ("-- --formen"): Feuerstelle in Planung neben der Spielfigur, Steinring und eine laufende Vorschau (Brennholz).</summary>
    private void SetupFormDemo()
    {
        var w = _host.Sim.World;
        if (w.Village.Player is not { } player) return;
        var start = w.Terrain.CoordOf(player.Field);
        int field = -1;
        foreach (var (o, _) in HexCoord.SpiralOffsets(6))
        {
            if (start.DistanceTo(start + o) < 2) continue;
            var (col, row) = (start + o).ToOffset();
            if (!w.Terrain.InBounds(col, row)) continue;
            int f = row * w.Terrain.Width + col;
            if (w.Building.CanPlanForms(w, f)) { field = f; break; }
        }
        if (field < 0) return;
        Tool.Waehle(Werkzeug.Formen);
        EnterFormPlot(field, BuildingTypeCatalog.Get("feuerstelle"));
        var plot = Bauraum!;
        var stone = MaterialCatalog.Get("feldstein")!;
        foreach (var (i, j) in Sim.Auswertung.Lichtung.RingCells)
            plot.Add(ShapeKind.Box, (i, j), (i, j), 1, stone);
        Tool.SetzeForm(ShapeKind.Cylinder);
        Tool.SetzeFormMaterial("aeste");
        Tool.SetzeFormHoehe(2);
        _formStart = (-1, -1);
        _formEnd = (0, 0);
        CallDeferred(MethodName.UpdateFormPreview);
    }
}
