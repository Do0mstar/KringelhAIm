using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Werkzeug Formen (ADR 0025, Plan M1 Schritt 2, überarbeitet nach Adrians Test 22.12.2026): Klick auf ein Feld macht es
/// zum Bauraum, die Kamera geht nah heran. Schon vor dem Klick hängt die gewählte Form an der Maus, in Materialfarbe und
/// echter Größe, dort, wo sie landen würde: auf dem Boden, oben auf einem Block oder neben ihm (der vorderste Treffer zählt,
/// <see cref="FormPick"/>). Ein Klick setzt genau das Gezeigte, Ziehen vergrößert. Rechtsklick nimmt den hervorgehobenen
/// Block zurück, Strg+Z macht den letzten Schritt rückgängig. Was nicht geht, steht kurz am Mauszeiger.
/// </summary>
public partial class Observer
{
    private int _formField = -1;
    private (int I, int J)? _formStart;
    private (int I, int J) _formEnd;
    private float _dragHeight;
    private (int I, int J) _dragAnchor;
    private FormView _formView = null!;
    private float _normalMinSize = 10f, _normalMaxSize = 130f;

    // Bauraum-Darstellung: helle Baufläche mit Raster, abgedunkelte Umgebung, Arbeitslicht, Hilfen
    private Node3D? _surface;
    private Node3D? _hints;
    private string _hintKey = "";

    // Vorschau an der Maus
    private FormHit? _hover;
    private Node3D? _ghost;
    private string _ghostKey = "";
    private (FormBlock Shape, FormProblem Problem, bool Stands) _ghostState;
    private MeshInstance3D? _removeMark;
    private StandardMaterial3D? _removeMat;
    private Label _cursor = null!;
    private string _flashText = "";
    private double _flashUntil, _shakeUntil;

    // Rückgängig: je Schritt, was zu tun ist, um ihn zurückzunehmen
    private abstract record UndoStep(int Field);
    private sealed record Added(int Field, int BlockId) : UndoStep(Field);
    private sealed record Removed(int Field, ShapeKind Kind, int I0, int J0, int K0, int I1, int J1, int K1, BuildMaterial Material) : UndoStep(Field);
    private readonly List<UndoStep> _undo = new();

    /// <summary>Der gewählte Bauraum, oder null.</summary>
    public FormPlot? Bauraum => _formField >= 0 ? _host.Sim.World.Building.FormPlotAt(_formField) : null;

    /// <summary>Gibt es im Bauraum einen Schritt zum Zurücknehmen?</summary>
    public bool CanUndo => Bauraum != null && _undo.Count > 0;

    private static double Now => Time.GetTicksMsec() / 1000.0;

    private void CreateForms(CanvasLayer layer)
    {
        _formView = new FormView { Name = "FormView" };
        _formView.Setup(_host.Sim.World.Building, _host.Sim.World.Terrain);
        _formView.Position = _terrain.Position;
        GetNode<Node3D>("../Presentation").AddChild(_formView);
        _normalMinSize = _rig.MinSize;
        _normalMaxSize = _rig.MaxSize;

        _cursor = new Label { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _cursor.AddThemeFontSizeOverride("font_size", 24);
        _cursor.AddThemeConstantOverride("outline_size", 8);
        _cursor.AddThemeColorOverride("font_outline_color", new Color(0.1f, 0.07f, 0.05f));
        layer.AddChild(_cursor);
    }

    /// <summary>Ursprung des Bauraums (Mitte der Feldoberfläche) relativ zum Gelände.</summary>
    private Vector3 PlotOrigin(FormPlot plot) => HexMetrics.Center(_host.Sim.World.Terrain, plot.Field, plot.Layer);

    /// <summary>Mausstrahl in Zellen, relativ zur Mitte der Feldoberfläche (x → I, y → K, z → J).</summary>
    private ((float, float, float) O, (float, float, float) D) RayInCells(Vector2 screen, FormPlot plot)
    {
        var o = (_cam.ProjectRayOrigin(screen) - _terrain.Position - PlotOrigin(plot)) / FormGrid.CellSize;
        var d = _cam.ProjectRayNormal(screen);
        return ((o.X, o.Y, o.Z), (d.X, d.Y, d.Z));
    }

    /// <summary>Wo die Maus gerade ist (bei der Bildprüfung die gespielte Maus).</summary>
    private Vector2 MousePos => Pointer;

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
                    var hit = HoverAt(mb.Position, plot);
                    if (hit is { } h && FormGrid.InField(h.Target.I, h.Target.J))
                    {
                        _formStart = h.Target;
                        _formEnd = h.Target;
                        _dragHeight = h.Height;
                        var (o, d) = RayInCells(mb.Position, plot);
                        _dragAnchor = FormPick.OnPlane(o, d, _dragHeight);
                        return true;
                    }
                }
                int f = PickField(mb.Position, out _);
                // außerhalb des Bauraums: zu einem anderen Bauraum wechseln; ein neuer entsteht nur ohne gewählten Bauraum
                if (f >= 0 && (plot == null || w.Building.FormPlotAt(f) != null)) EnterFormPlot(f);
                return true;
            }
            case InputEventMouseMotion mm when _formStart is { } start && plot != null:
            {
                // im Ziehen in der Ebene des Startpunkts bleiben, damit die Form nicht springt
                var (o, d) = RayInCells(mm.Position, plot);
                var p = FormPick.OnPlane(o, d, _dragHeight);
                _formEnd = (start.I + p.I - _dragAnchor.I, start.J + p.J - _dragAnchor.J);
                return false;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } when _formStart is { } start && plot != null:
            {
                PlaceForm(plot, start, _formEnd);
                CancelDrag();
                return true;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } rb:
            {
                if (_formStart != null) { CancelDrag(); return true; }
                if (plot == null) return false; // ohne Bauraum geht die Spielfigur wie sonst
                if (HoverAt(rb.Position, plot) is { Block: { } block }) RemoveBlock(plot, block);
                return true;
            }
            case InputEventMouseButton { Pressed: true, ShiftPressed: true } wheel
                when wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight:
            {
                // Umschalt+Mausrad: Höhe (die Kamera zoomt dabei nicht, siehe CameraRig)
                int step = wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelLeft ? 1 : -1;
                Tool.SetzeFormHoehe(Tool.FormHoehe + step);
                return true;
            }
            case InputEventKey { Pressed: true, Keycode: Key.Backspace } when _formStart != null:
                CancelDrag();
                return true;
            case InputEventKey { Pressed: true } k:
                if (k.Keycode == Key.Z && k.CtrlPressed) { Undo(); return true; }
                if (k.Keycode is Key.Plus or Key.Equal or Key.KpAdd) { Tool.SetzeFormHoehe(Tool.FormHoehe + 1); return true; }
                if (k.Keycode is Key.Minus or Key.KpSubtract) { Tool.SetzeFormHoehe(Tool.FormHoehe - 1); return true; }
                if (e.IsActionPressed("bauteil_wechsel")) { Tool.NaechsteForm(); GetViewport().SetInputAsHandled(); return true; }
                if (e.IsActionPressed("material_wechsel")) { Tool.NaechstesFormMaterial(); return true; }
                if (k.Keycode == Key.Delete && plot != null && plot.Shapes.Count == 0) { w.Building.RemoveFormPlot(w, plot.Field); LeaveFormPlot(); return true; }
                return false;
        }
        return false;
    }

    /// <summary>Was der Mausstrahl im Bauraum trifft; null über Bedienfeldern oder ohne Treffer.</summary>
    private FormHit? HoverAt(Vector2 screen, FormPlot plot)
    {
        var (o, d) = RayInCells(screen, plot);
        return FormPick.Cast(plot, o, d);
    }

    /// <summary>Setzt die Form, wenn sie passt; sonst zuckt die Vorschau und der Grund steht am Zeiger.</summary>
    private void PlaceForm(FormPlot plot, (int I, int J) a, (int I, int J) b)
    {
        var mat = MaterialCatalog.Get(Tool.FormMaterialId);
        if (mat == null) return;
        var problem = plot.Preview(Tool.Form, a, b, Tool.FormHoehe, mat).Problem;
        if (problem != FormProblem.None) { Reject(ProblemText(problem)); return; }
        plot.Reopen(); // umbauen: der Bau ruht, bis wieder fertig geplant ist
        if (plot.Add(Tool.Form, a, b, Tool.FormHoehe, mat) is { } added) _undo.Add(new Added(plot.Field, added.Id));
    }

    private void RemoveBlock(FormPlot plot, FormBlock block)
    {
        var w = _host.Sim.World;
        plot.Reopen();
        var (center, size) = FormView.Placement(block);
        if (!w.Building.RemoveForm(w, plot, block.Id)) return;
        _undo.Add(new Removed(plot.Field, block.Kind, block.I0, block.J0, block.K0, block.I1, block.J1, block.K1, block.Material));
        _formView.Vanish(block, PlotOrigin(plot) + center, size);
    }

    /// <summary>Strg+Z oder der Knopf: den letzten Schritt (Setzen oder Entfernen) zurücknehmen.</summary>
    public void Undo()
    {
        var w = _host.Sim.World;
        if (Bauraum is not { } plot || _undo.Count == 0) return;
        var step = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        switch (step)
        {
            case Added a when plot.Shapes.FirstOrDefault(s => s.Id == a.BlockId) is { } block:
                plot.Reopen();
                var (center, size) = FormView.Placement(block);
                w.Building.RemoveForm(w, plot, block.Id);
                _formView.Vanish(block, PlotOrigin(plot) + center, size);
                break;
            case Removed r:
                plot.Reopen();
                if (plot.Restore(r.Kind, r.I0, r.J0, r.K0, r.I1, r.J1, r.K1, r.Material) == null)
                    Reject("geht nicht mehr: dort steht inzwischen etwas");
                break;
        }
    }

    private void Reject(string why)
    {
        _flashText = "geht nicht: " + why;
        _flashUntil = Now + 1.6;
        _shakeUntil = Now + 0.35;
    }

    private static string ProblemText(FormProblem p) => p switch
    {
        FormProblem.OutsideField => "ragt über das Feld hinaus",
        FormProblem.TooHigh => $"zu hoch (höchstens {FormGrid.MaxHeight * FormGrid.CellMeters:0} m)",
        FormProblem.TooSmall => "zu klein für diese Form",
        _ => "",
    };

    /// <summary>Macht ein Feld zum Bauraum: Kamera nah heran, Baufläche und Raster an.</summary>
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
        _undo.Clear();
        _rig.MinSize = 1.5f;
        _rig.Position = PlotOrigin(plot) + _terrain.Position;
        _cam.Size = 2.4f;
        DrawSurface(plot);
    }

    private void LeaveFormPlot()
    {
        CancelDrag();
        _formField = -1;
        _undo.Clear();
        _rig.MinSize = _normalMinSize;
        if (_cam.Size < _normalMinSize) _cam.Size = _normalMinSize;
        _surface?.QueueFree();
        _surface = null;
        _hints?.QueueFree();
        _hints = null;
        _hintKey = "";
        HideGhost();
    }

    /// <summary>Hinweis außerhalb des Ziehens, etwa warum ein Feld nicht taugt.</summary>
    public string FormInfo { get; private set; } = "";

    // ---------------- Baufläche ----------------

    private static readonly Color SurfaceColor = new(0.93f, 0.9f, 0.8f);
    private static readonly Color GridColor = new(0.32f, 0.27f, 0.22f);

    /// <summary>
    /// Baufläche: das Sechseck des Felds als helle, ruhige Fläche mit dunklem Raster, das Blöcke verdecken; rundherum ist
    /// der Boden abgedunkelt, darüber hängt ein Arbeitslicht, damit man auch nachts sieht, was man baut.
    /// </summary>
    private void DrawSurface(FormPlot plot)
    {
        _surface?.QueueFree();
        _surface = new Node3D { Name = "Baufläche", Position = PlotOrigin(plot) + _terrain.Position };
        float cs = FormGrid.CellSize;

        // helle Fläche: genau die Zellen des Bauraums (sie ragen an den Spitzen etwas über das Sechseck)
        var area = new ImmediateMesh();
        area.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (var (i, j) in FormGrid.FieldCells)
        {
            var p0 = new Vector3(i * cs, 0.003f, j * cs);
            var p1 = new Vector3((i + 1) * cs, 0.003f, (j + 1) * cs);
            area.SurfaceAddVertex(p0); area.SurfaceAddVertex(new Vector3(p1.X, 0.003f, p0.Z)); area.SurfaceAddVertex(p1);
            area.SurfaceAddVertex(p0); area.SurfaceAddVertex(p1); area.SurfaceAddVertex(new Vector3(p0.X, 0.003f, p1.Z));
        }
        area.SurfaceEnd();
        _surface.AddChild(new MeshInstance3D { Mesh = area, MaterialOverride = Unshaded(SurfaceColor), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        // Raster als schmale Streifen, nicht durch die Blöcke hindurch; der Rand des Bauraums kräftiger
        var grid = new ImmediateMesh();
        grid.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        const float half = 0.0028f, y = 0.0045f;
        var edges = new Dictionary<(int, int, int, int), int>();
        foreach (var (i, j) in FormGrid.FieldCells)
            foreach (var e in new[] { (i, j, i + 1, j), (i, j + 1, i + 1, j + 1), (i, j, i, j + 1), (i + 1, j, i + 1, j + 1) })
                edges[e] = edges.GetValueOrDefault(e) + 1;
        foreach (var ((a, b, c, d), n) in edges)
            Strip(grid, new Vector3(a * cs, y, b * cs), new Vector3(c * cs, y, d * cs), n == 1 ? half * 2.2f : half);
        grid.SurfaceEnd();
        _surface.AddChild(new MeshInstance3D { Mesh = grid, MaterialOverride = Unshaded(GridColor), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        // Umgebung abdunkeln: Ring um das Feld
        var dim = new ImmediateMesh();
        dim.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        var outer = HexCorners(9f);
        var inner = HexCorners(0.62f); // lässt die Zellen frei, die über das Sechseck ragen
        for (int n = 0; n < 6; n++)
        {
            int m = (n + 1) % 6;
            var (i0, i1, o0, o1) = (inner[n] with { Y = 0.02f }, inner[m] with { Y = 0.02f }, outer[n] with { Y = 0.02f }, outer[m] with { Y = 0.02f });
            dim.SurfaceAddVertex(i0); dim.SurfaceAddVertex(o1); dim.SurfaceAddVertex(o0);
            dim.SurfaceAddVertex(i0); dim.SurfaceAddVertex(i1); dim.SurfaceAddVertex(o1);
        }
        dim.SurfaceEnd();
        var dimMat = Unshaded(new Color(0.05f, 0.04f, 0.06f, 0.55f));
        dimMat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        dimMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _surface.AddChild(new MeshInstance3D { Mesh = dim, MaterialOverride = dimMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        // Arbeitslicht über dem Bauraum
        _surface.AddChild(new OmniLight3D
        {
            Name = "Arbeitslicht", Position = new Vector3(0.15f, 1.3f, 0.35f), OmniRange = 2.4f, LightEnergy = 0.7f, OmniAttenuation = 0.9f,
            LightColor = new Color(1f, 0.96f, 0.88f), ShadowEnabled = false,
        });
        GetNode<Node3D>("../Presentation").AddChild(_surface);
    }

    /// <summary>Ecken des Feld-Sechsecks (Spitze oben) mit Innenradius r, in Feldbreiten; x → I-Richtung, z → J-Richtung.</summary>
    private static Vector3[] HexCorners(float r)
    {
        float c = r / 0.8660254f; // Umkreis
        var list = new Vector3[6];
        for (int n = 0; n < 6; n++)
        {
            float a = Mathf.DegToRad(90f + 60f * n);
            list[n] = new Vector3(c * Mathf.Cos(a), 0, c * Mathf.Sin(a));
        }
        return list;
    }

    private static void Strip(ImmediateMesh m, Vector3 a, Vector3 b, float half)
    {
        var dir = (b - a).Normalized();
        var side = new Vector3(-dir.Z, 0, dir.X) * half;
        m.SurfaceAddVertex(a - side); m.SurfaceAddVertex(b + side); m.SurfaceAddVertex(b - side);
        m.SurfaceAddVertex(a - side); m.SurfaceAddVertex(a + side); m.SurfaceAddVertex(b + side);
    }

    private static StandardMaterial3D Unshaded(Color c) => new()
    {
        AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        Transparency = c.A < 1f ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
    };

    // ---------------- Führung: Feuerstelle ----------------

    /// <summary>
    /// Für Gebäudetypen mit Ring (Feuerstelle): die noch offenen Ringzellen als gestrichelte Umrisse und die freie Mitte
    /// als warme Ecken andeuten. Nur eine Hilfe: Andere gültige Ringe bleiben erlaubt.
    /// </summary>
    private void UpdateHints(FormPlot plot)
    {
        string key = plot.Type?.Ring != null ? $"{plot.Id}:{plot.Version}" : "";
        if (key == _hintKey) return;
        _hintKey = key;
        _hints?.QueueFree();
        _hints = null;
        if (key == "") return;
        bool ringOk = plot.Rules().Count > 0 && plot.Rules()[0].Ok;
        var mesh = new ImmediateMesh();
        float cs = FormGrid.CellSize;
        const float y = 0.006f, half = 0.004f;
        bool any = false;
        void Corners(ImmediateMesh m, int i0, int j0, int i1, int j1, float inset, float len)
        {
            var a = new Vector3(i0 * cs + inset, y, j0 * cs + inset);
            var b = new Vector3((i1 + 1) * cs - inset, y, (j1 + 1) * cs - inset);
            foreach (var (p, sx, sz) in new[] { (a, 1f, 1f), (new Vector3(b.X, y, a.Z), -1f, 1f), (b, -1f, -1f), (new Vector3(a.X, y, b.Z), 1f, -1f) })
            {
                Strip(m, p, p + new Vector3(sx * len, 0, 0), half);
                Strip(m, p, p + new Vector3(0, 0, sz * len), half);
            }
        }
        var ring = mesh;
        ring.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        if (!ringOk)
            foreach (var (i, j) in Sim.Auswertung.Lichtung.RingCells)
                if (plot.ShapeAt(new FormCell(i, j, 0)) == null) { Corners(ring, i, j, i, j, cs * 0.12f, cs * 0.25f); any = true; }
        if (!any) { ring.SurfaceAddVertex(Vector3.Zero); ring.SurfaceAddVertex(Vector3.Zero); ring.SurfaceAddVertex(Vector3.Zero); }
        ring.SurfaceEnd();
        _hints = new Node3D { Name = "Bauhilfe", Position = PlotOrigin(plot) + _terrain.Position };
        _hints.AddChild(new MeshInstance3D { Mesh = ring, MaterialOverride = Unshaded(new Color(0.25f, 0.35f, 0.55f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        bool middleFree = Enumerable.Range(-1, 2).All(i => Enumerable.Range(-1, 2).All(j => plot.ShapeAt(new FormCell(i, j, 0)) == null));
        if (middleFree)
        {
            var mid = new ImmediateMesh();
            mid.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            Corners(mid, -1, -1, 0, 0, cs * 0.15f, cs * 0.35f);
            mid.SurfaceEnd();
            _hints.AddChild(new MeshInstance3D { Mesh = mid, MaterialOverride = Unshaded(new Color(0.85f, 0.45f, 0.12f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        GetNode<Node3D>("../Presentation").AddChild(_hints);
    }

    // ---------------- Vorschau an der Maus ----------------

    private static readonly Color OkLine = new(0.2f, 0.85f, 0.3f);
    private static readonly Color TipLine = new(1f, 0.72f, 0.1f);
    private static readonly Color BadLine = new(0.95f, 0.18f, 0.15f);

    private void HideGhost()
    {
        _ghost?.QueueFree();
        _ghost = null;
        _ghostKey = "";
        if (_removeMark != null) _removeMark.Visible = false;
        _cursor.Visible = false;
        if (_formStart == null) DragInfo = "";
    }

    /// <summary>Jedes Bild: Treffer unter der Maus, Vorschau, Entfernen-Markierung und Text am Zeiger nachführen.</summary>
    private void UpdateFormHover(FormPlot plot)
    {
        // Arbeitslicht nur, wenn es dunkel ist; am Tag würde es die Blöcke überstrahlen
        if (_surface?.GetNodeOrNull<OmniLight3D>("Arbeitslicht") is { } lamp)
        {
            var w = _host.Sim.World;
            float hour = w.Calendar.TimeOfDay(w.Tick) * 24f;
            float day = Mathf.Clamp(Mathf.Sin((hour - 6f) / 12f * Mathf.Pi) * 2.5f, 0f, 1f);
            lamp.LightEnergy = 1.3f * (1f - day);
        }
        var mouse = MousePos;
        bool overUi = _scriptMouse == null && GetViewport().GuiGetHoveredControl() != null;
        _hover = overUi ? null : HoverAt(mouse, plot);
        (int I, int J) a, b;
        if (_formStart is { } s) { a = s; b = _formEnd; }
        else if (_hover is { } h && FormGrid.InField(h.Target.I, h.Target.J)) { a = h.Target; b = h.Target; }
        else
        {
            HideGhost();
            if (_hover is { Face: FormFace.Ground } g && !FormGrid.InField(g.Target.I, g.Target.J) && !overUi) ShowCursor(mouse, "außerhalb des Bauraums", BadLine);
            return;
        }

        var mat = MaterialCatalog.Get(Tool.FormMaterialId);
        if (mat == null) { HideGhost(); return; }
        string key = $"{plot.Id}:{plot.Version}:{Tool.Form}:{a}:{b}:{Tool.FormHoehe}:{mat.Id}";
        if (key != _ghostKey)
        {
            _ghostKey = key;
            var (shape, problem) = plot.Preview(Tool.Form, a, b, Tool.FormHoehe, mat);
            bool stands = problem == FormProblem.None && plot.WouldStand(Tool.Form, a, b, Tool.FormHoehe, mat);
            _ghostState = (shape, problem, stands);
            BuildGhost(plot, shape, problem, stands, mat);
            DragInfo = $"{Tool.FormName} {shape.Width}×{shape.Depth}×{shape.Height} aus {mat.Name}: {shape.Volume:0.00} m³, {shape.Cost} {GoodsName(mat)}"
                + (problem != FormProblem.None ? " · " + ProblemText(problem) : stands ? "" : " · kippt (Schwerpunkt nicht über der Auflage)");
        }

        // Zucken und rotes Blinken nach einem abgelehnten Klick
        double now = Now;
        if (_ghost != null)
        {
            float shake = now < _shakeUntil ? (float)(Math.Sin(now * 70.0) * (_shakeUntil - now) * 0.12) : 0f;
            _ghost.Position = PlotOrigin(plot) + _terrain.Position + new Vector3(shake, 0, 0);
            bool blink = now < _flashUntil && (int)(now * 8) % 2 == 0;
            if (_ghost.GetNodeOrNull<MeshInstance3D>("Umriss") is { MaterialOverride: StandardMaterial3D line })
                line.AlbedoColor = blink ? new Color(1f, 0.05f, 0.05f) : LineColor(_ghostState.Problem, _ghostState.Stands);
        }

        // Entfernen-Markierung: der Block, den ein Rechtsklick nähme
        UpdateRemoveMark(plot, _formStart == null ? _hover?.Block : null);

        // Text am Zeiger: Grund, warum es nicht geht, sonst ein kurzer Hinweis
        var (_, prob, st) = _ghostState;
        if (now < _flashUntil) ShowCursor(mouse, _flashText, BadLine);
        else if (prob != FormProblem.None) ShowCursor(mouse, ProblemText(prob), BadLine);
        else if (!st) ShowCursor(mouse, "kippt – geht trotzdem", TipLine);
        else if (_formStart == null && _hover?.Block is { } blk) ShowCursor(mouse, $"Rechtsklick: {blk.Material.Name} entfernen", new Color(1f, 0.62f, 0.25f));
        else _cursor.Visible = false;
    }

    private static Color LineColor(FormProblem p, bool stands) => p != FormProblem.None ? BadLine : stands ? OkLine : TipLine;

    private void ShowCursor(Vector2 mouse, string text, Color color)
    {
        if (_cursor.Text != text) _cursor.Text = text;
        _cursor.AddThemeColorOverride("font_color", color);
        _cursor.Position = mouse + new Vector2(22, 18);
        _cursor.Visible = true;
    }

    /// <summary>Vorschau: die Form in Materialfarbe, ihr Umriss grün/gelb/rot und ihre Grundfläche als gefüllte Zellen.</summary>
    private void BuildGhost(FormPlot plot, FormBlock shape, FormProblem problem, bool stands, BuildMaterial mat)
    {
        _ghost?.QueueFree();
        _ghost = new Node3D { Name = "Formvorschau", Position = PlotOrigin(plot) + _terrain.Position };
        var (center, size) = FormView.Placement(shape);
        var color = new Color(mat.Look?.Color ?? "#b0a090");
        var body = new StandardMaterial3D { AlbedoColor = color with { A = 0.82f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.9f };
        if (problem != FormProblem.None) body.AlbedoColor = color.Lerp(BadLine, 0.45f) with { A = 0.6f };
        _ghost.AddChild(new MeshInstance3D { Mesh = FormView.MeshOf(shape.Kind), MaterialOverride = body, Position = center, Scale = size * 0.98f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var line = FormView.OutlineMaterial(LineColor(problem, stands));
        _ghost.AddChild(new MeshInstance3D { Name = "Umriss", Mesh = FormView.MeshOf(shape.Kind), MaterialOverride = line, Position = center, Scale = size + new Vector3(0.022f, 0.022f, 0.022f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        // Grundfläche: die Zellen, auf denen die Form aufsetzt
        float cs = FormGrid.CellSize;
        var foot = new ImmediateMesh();
        foot.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        float y = shape.K0 * cs + 0.008f;
        foreach (var (i, j) in shape.Cells.Select(c => (c.I, c.J)).Distinct())
        {
            float g = cs * 0.06f;
            var p0 = new Vector3(i * cs + g, y, j * cs + g);
            var p1 = new Vector3((i + 1) * cs - g, y, (j + 1) * cs - g);
            foot.SurfaceAddVertex(p0); foot.SurfaceAddVertex(new Vector3(p1.X, y, p0.Z)); foot.SurfaceAddVertex(p1);
            foot.SurfaceAddVertex(p0); foot.SurfaceAddVertex(p1); foot.SurfaceAddVertex(new Vector3(p0.X, y, p1.Z));
        }
        foot.SurfaceEnd();
        var footMat = Unshaded(LineColor(problem, stands) with { A = 0.55f });
        footMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        footMat.NoDepthTest = true;
        footMat.RenderPriority = 4;
        _ghost.AddChild(new MeshInstance3D { Mesh = foot, MaterialOverride = footMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        GetNode<Node3D>("../Presentation").AddChild(_ghost);
    }

    /// <summary>Hebt den Block hervor, den ein Rechtsklick nähme: orange, pulsierend eingefärbt (die Bauvorschau hat einen grünen Rand).</summary>
    private void UpdateRemoveMark(FormPlot plot, FormBlock? block)
    {
        if (block == null) { if (_removeMark != null) _removeMark.Visible = false; return; }
        if (_removeMark == null)
        {
            _removeMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(1f, 0.45f, 0.1f, 0.5f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, RenderPriority = 3,
            };
            _removeMark = new MeshInstance3D { Name = "Entfernen", MaterialOverride = _removeMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            GetNode<Node3D>("../Presentation").AddChild(_removeMark);
        }
        var (center, size) = FormView.Placement(block);
        float pulse = 0.5f + 0.5f * Mathf.Sin((float)Now * 9f);
        _removeMark.Mesh = FormView.MeshOf(block.Kind);
        _removeMark.Position = PlotOrigin(plot) + _terrain.Position + center;
        _removeMark.Scale = size * 0.97f + new Vector3(0.012f, 0.012f, 0.012f);
        _removeMat!.AlbedoColor = new Color(1f, 0.4f + 0.2f * pulse, 0.1f, 0.35f + 0.3f * pulse);
        _removeMark.Visible = true;
    }

    private static string GoodsName(BuildMaterial m) => Sim.Dorf.GoodsCatalog.Default.TryGetValue(m.Good, out var g) ? g.Name : m.Good;

    private void ProcessForms()
    {
        if (Tool.Werkzeug != Werkzeug.Formen && _formField >= 0) LeaveFormPlot();
        if (Tool.Werkzeug is not (Werkzeug.Formen or Werkzeug.Basteln)) FormInfo = "";
        RunBuildScript();
        if (Bauraum is { } plot && Tool.Werkzeug == Werkzeug.Formen)
        {
            UpdateFormHover(plot);
            UpdateHints(plot);
        }
        else if (_ghost != null || _cursor.Visible) HideGhost();
    }

    /// <summary>Für Bildprüfungen ("-- --formen"): Feuerstelle in Planung neben der Spielfigur mit Steinring; die Maus zeigt auf die Mitte (Brennholz).</summary>
    private void SetupFormDemo()
    {
        if (!EnterDemoPlot()) return;
        var plot = Bauraum!;
        var stone = MaterialCatalog.Get("feldstein")!;
        foreach (var (i, j) in Sim.Auswertung.Lichtung.RingCells)
            plot.Add(ShapeKind.Box, (i, j), (i, j), 1, stone);
        Tool.SetzeForm(ShapeKind.Cylinder);
        Tool.SetzeFormMaterial("aeste");
        Tool.SetzeFormHoehe(2);
        _scriptAim = (-1, -1, 0);
    }

    /// <summary>Für Bildprüfungen: Feld neben der Spielfigur zum Bauraum einer Feuerstelle machen.</summary>
    private bool EnterDemoPlot()
    {
        var w = _host.Sim.World;
        if (w.Village.Player is not { } player) return false;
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
        if (field < 0) return false;
        Tool.Waehle(Werkzeug.Formen);
        EnterFormPlot(field, BuildingTypeCatalog.Get("feuerstelle"));
        Tool.SetzeFormMaterial("feldstein");
        return true;
    }
}
