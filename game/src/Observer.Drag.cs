using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Ziehen als Grundsteuerung (Feedback der Testsession): Linksklick setzt den Start, beim Ziehen zeigt eine Vorschau,
/// was entsteht (grün geht, rot nicht), Loslassen platziert. Esc (über die GUI), Rücktaste oder Rechtsklick brechen ab.
/// Mit Umschalt entfernt das Ziehen, Strg+Klick ändert die Dringlichkeit. Gilt für Bauteile und Äcker.
/// </summary>
public partial class Observer
{
    private Vector3? _dragStart;
    private Vector3 _dragEnd;
    private bool _dragRemove;
    private Node3D? _preview;
    private string _previewKey = "";

    /// <summary>Was das laufende Ziehen bewirken würde, für die Statuszeile; leer, wenn nicht gezogen wird.</summary>
    public string DragInfo { get; private set; } = "";
    public bool Dragging => _dragStart != null || _formStart != null;

    private static readonly StandardMaterial3D OkMat = Translucent(new Color(0.45f, 0.85f, 0.45f, 0.55f));
    private static readonly StandardMaterial3D BadMat = Translucent(new Color(0.9f, 0.3f, 0.25f, 0.55f));
    private static readonly StandardMaterial3D RemoveMat = Translucent(new Color(0.95f, 0.6f, 0.2f, 0.6f));
    private static readonly TorusMesh Ring = new() { InnerRadius = 0.4f, OuterRadius = 0.5f, Rings = 6, RingSegments = 4 };

    private static StandardMaterial3D Translucent(Color c) => new()
    {
        AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        NoDepthTest = true, RenderPriority = 10,
    };

    /// <returns>true, wenn das Ereignis zum Ziehen gehörte.</returns>
    private bool HandleDrag(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb:
                if (PickField(mb.Position, out var hit) < 0) return true;
                if (mb.CtrlPressed) { CycleUrgencyAt(hit); return true; }
                _dragStart = hit;
                _dragEnd = hit;
                _dragRemove = mb.ShiftPressed;
                UpdatePreview();
                return true;
            case InputEventMouseMotion mm when _dragStart is { } start:
                _dragEnd = RayOnPlane(mm.Position, start.Y);
                UpdatePreview();
                return false; // Kamera und anderes dürfen die Bewegung auch sehen
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } when _dragStart != null:
                CommitDrag();
                CancelDrag();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } when _dragStart != null:
            case InputEventKey { Pressed: true, Keycode: Key.Backspace } when _dragStart != null:
                CancelDrag();
                GetViewport().SetInputAsHandled();
                return true;
        }
        return false;
    }

    private void CancelDrag()
    {
        _dragStart = null;
        _formStart = null;
        _previewKey = "";
        _ghostKey = "";
        DragInfo = "";
        _preview?.QueueFree();
        _preview = null;
    }

    private (float X, float Y) Plane(Vector3 p) => (p.X, p.Z);

    // ---------- Bauteile ----------

    private BuildingState.DragPreview? BuildPreview()
    {
        var mat = MaterialCatalog.Get(Tool.MaterialId);
        if (mat == null || _dragStart is not { } s) return null;
        return _host.Sim.World.Building.Preview(_host.Sim.World, Plane(s), Plane(_dragEnd), Tool.Bauteil, mat);
    }

    // ---------- Äcker ----------

    /// <summary>Felder, deren Mitte im Rechteck zwischen Start und Ende liegt (mindestens das Startfeld).</summary>
    private List<int> FarmFields()
    {
        var t = _host.Sim.World.Terrain;
        if (_dragStart is not { } s) return new();
        var (ax, ay) = Plane(s);
        var (bx, by) = Plane(_dragEnd);
        float x0 = MathF.Min(ax, bx), x1 = MathF.Max(ax, bx), y0 = MathF.Min(ay, by), y1 = MathF.Max(ay, by);
        var start = HexCoord.FromPoint(ax, ay);
        int radius = start.DistanceTo(HexCoord.FromPoint(bx, by)) + 2;
        var result = new List<int>();
        foreach (var (o, _) in HexCoord.SpiralOffsets(Math.Min(radius, 40)))
        {
            var h = start + o;
            var (col, row) = h.ToOffset();
            if (!t.InBounds(col, row)) continue;
            var (cx, cy) = h.Center();
            if (o == default || (cx >= x0 && cx <= x1 && cy >= y0 && cy <= y1)) result.Add(row * t.Width + col);
        }
        return result;
    }

    private bool CanFarm(int f)
    {
        var w = _host.Sim.World;
        var v = w.Village;
        return w.Terrain.Layers[f] > TerrainGrid.WaterLayer && v.IsKnown(f) && !v.Storage[f] && !v.Farms.ContainsKey(f) && !w.Building.IsBlocked(w.Terrain, f);
    }

    // ---------- Vorschau ----------

    private void UpdatePreview()
    {
        var w = _host.Sim.World;
        var t = w.Terrain;
        if (Tool.Werkzeug == Werkzeug.Bauen)
        {
            var p = BuildPreview();
            string key = p == null ? "-" : $"{p.Site.Id}:{p.Site.Angle}:{string.Join(",", p.Parts.Select(x => $"{x.Key}{x.Ok}"))}:{_dragRemove}";
            if (key == _previewKey) return;
            _previewKey = key;
            ResetPreviewNode();
            if (p == null)
            {
                DragInfo = Tool.Bauteil is PartKind.Floor ? $"{Tool.BauteilName}: erst eine Wand ziehen, sie legt den Bauplatz fest" : "hier geht es nicht";
                return;
            }
            int ok = p.Parts.Count(x => x.Ok);
            DragInfo = _dragRemove
                ? $"entfernt {p.Parts.Count} × {Tool.BauteilName}"
                : $"{ok} × {Tool.BauteilName} aus {Tool.MaterialName}" + (ok < p.Parts.Count ? $", {p.Parts.Count - ok} nicht möglich (Nebel, Wasser, Lager, Acker, zu steil oder zu nah an einem anderen Bauplatz)" : "");
            DrawParts(p);
        }
        else if (Tool.Werkzeug == Werkzeug.Acker)
        {
            var fields = FarmFields();
            string key = string.Join(",", fields) + _dragRemove;
            if (key == _previewKey) return;
            _previewKey = key;
            ResetPreviewNode();
            int ok = fields.Count(CanFarm);
            DragInfo = _dragRemove ? $"entfernt Äcker auf {fields.Count(f => w.Village.Farms.ContainsKey(f))} Feldern"
                : fields.Count == 1 && w.Village.Farms.ContainsKey(fields[0]) ? "hebt den Acker auf"
                : $"{ok} Äcker {FarmCropName}" + (ok < fields.Count ? $", {fields.Count - ok} Felder gehen nicht" : "");
            foreach (int f in fields)
            {
                var mat = _dragRemove ? RemoveMat : CanFarm(f) || w.Village.Farms.ContainsKey(f) && fields.Count == 1 ? OkMat : BadMat;
                _preview!.AddChild(new MeshInstance3D
                {
                    Mesh = Ring, MaterialOverride = mat,
                    Position = HexMetrics.Center(t, f, t.Layers[f]) + new Vector3(0, 0.03f, 0), Scale = new Vector3(1, 0.2f, 1),
                });
            }
        }
    }

    private void ResetPreviewNode()
    {
        _preview?.QueueFree();
        _preview = new Node3D { Name = "Vorschau", Position = _terrain.Position };
        _terrain.GetParent().AddChild(_preview);
    }

    private void DrawParts(BuildingState.DragPreview p)
    {
        var s = p.Site;
        float cos = MathF.Cos(s.Angle), sin = MathF.Sin(s.Angle);
        var node = new Node3D
        {
            Transform = new Transform3D(new Basis(new Vector3(cos, 0, sin), Vector3.Up, new Vector3(-sin, 0, cos)),
                new Vector3(s.OriginX, s.Layer * HexMetrics.LayerStep, s.OriginY)),
        };
        _preview!.AddChild(node);
        float cs = BuildSite.CellSize, h = BuildSite.StoreyLayers * HexMetrics.LayerStep;
        foreach (var (k, ok) in p.Parts)
        {
            var mat = _dragRemove ? RemoveMat : ok ? OkMat : BadMat;
            Vector3 at, size;
            switch (k.Kind)
            {
                case PartKind.Wall:
                case PartKind.Door:
                    (at, size) = k.AlongX
                        ? (new Vector3((k.X + 0.5f) * cs, h / 2, k.Z * cs), new Vector3(cs, h, 0.09f))
                        : (new Vector3(k.X * cs, h / 2, (k.Z + 0.5f) * cs), new Vector3(0.09f, h, cs));
                    if (k.Kind == PartKind.Door) size.Y *= 0.7f;
                    break;
                case PartKind.Floor:
                    (at, size) = (new Vector3((k.X + 0.5f) * cs, 0.04f, (k.Z + 0.5f) * cs), new Vector3(cs * 0.94f, 0.05f, cs * 0.94f));
                    break;
                default:
                    (at, size) = (new Vector3((k.X + 0.5f) * cs, h + 0.04f, (k.Z + 0.5f) * cs), new Vector3(cs * 0.94f, 0.04f, cs * 0.94f));
                    break;
            }
            node.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = mat, Position = at });
        }
    }

    // ---------- Umsetzen ----------

    private void CommitDrag()
    {
        var w = _host.Sim.World;
        if (Tool.Werkzeug == Werkzeug.Bauen)
        {
            var p = BuildPreview();
            var mat = MaterialCatalog.Get(Tool.MaterialId);
            if (p == null || mat == null) return;
            if (_dragRemove)
            {
                if (!p.NewSite) foreach (var (k, _) in p.Parts) w.Building.Remove(p.Site, k);
            }
            else w.Building.Commit(w, p, mat, Tool.Dringlichkeit);
        }
        else if (Tool.Werkzeug == Werkzeug.Acker)
        {
            var fields = FarmFields();
            if (_dragRemove) foreach (int f in fields) w.Village.RemoveFarm(f);
            else if (fields.Count == 1 && w.Village.Farms.ContainsKey(fields[0])) w.Village.RemoveFarm(fields[0]);
            else foreach (int f in fields) w.Village.PlanFarm(w, f, Tool.Pflanze);
            if (fields.Count > 0) { _field = fields[0]; _selected = null; }
        }
    }

    private void CycleUrgencyAt(Vector3 hit)
    {
        var w = _host.Sim.World;
        if (Tool.Werkzeug == Werkzeug.Bauen)
        {
            var found = w.Building.PartAt(hit.X, hit.Z, Tool.Bauteil);
            if (found is { } f && f.Site.Plans.Values.FirstOrDefault(p => p.Key.Slot == f.Key.Slot) is { } plan) w.Building.CycleUrgency(plan);
        }
        else if (Tool.Werkzeug == Werkzeug.Acker)
        {
            int f = HexMetrics.FieldAt(w.Terrain, hit);
            if (f >= 0) w.Village.CycleUrgency(f);
        }
    }
}
