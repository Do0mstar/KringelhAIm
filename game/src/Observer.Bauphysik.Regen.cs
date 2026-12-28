using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Regenprobe (Plan Schlafplatz und Haus, Schritt 2): Knopf in der Tafel. Es regnet über der Baufläche; jeder Tropfen ist
/// ein Strahl von oben. Kommt er am Boden an, wird die Stelle dort dunkel, trifft er ein Teil, bleibt der Boden darunter
/// hell. So sieht man, was trocken bleibt. Nach dem Regen trocknet der Boden langsam wieder. Nur Schau: nichts wird
/// gespeichert oder bewertet.
/// </summary>
public partial class Observer
{
    private static class Regen
    {
        /// <summary>Kantenlänge (m) einer Zelle des nassen Bodens.</summary>
        public static float Cell = 0.06f;
        /// <summary>Tropfen je Physikschritt: eine je so viele Zellen, mindestens und höchstens so viele.</summary>
        public static int CellsPerRay = 75, RaysMin = 35, RaysMax = 200;
        /// <summary>So viel Nässe (0 bis 1) bringt ein Tropfen; so viele Sekunden braucht nasser Boden zum Trocknen.</summary>
        public static float PerDrop = 0.2f, DryTime = 8f;
        /// <summary>Tropfen starten so hoch (m) über dem Boden.</summary>
        public static float Height = 6f;
        /// <summary>So dunkel wird ganz nasser Boden (Deckkraft der Abdunklung).</summary>
        public static float Dark = 0.6f;
        /// <summary>Das Bild des nassen Bodens wird so oft je Sekunde neu gemalt.</summary>
        public static float Redraw = 12f;
    }

    private HBoxContainer _bpWeatherBox = null!;
    private Button _rainBtn = null!;
    private bool _raining;
    private float[] _wet = Array.Empty<float>();
    private bool[] _wetMask = Array.Empty<bool>();
    private int[] _wetCells = Array.Empty<int>();
    private int _wetW, _wetH;
    private Vector2 _wetMin;
    private string _wetKey = "";
    private bool _wetAny;
    private double _wetDrawAt;
    private Image? _wetImage;
    private ImageTexture? _wetTex;
    private MeshInstance3D? _wetPlane;
    private CpuParticles3D? _rainView;
    private readonly Random _rainRng = new(17);
    /// <summary>Zeit (ms) des letzten Regenschritts, für die Messung.</summary>
    private double _rainMs;

    private void CreateWetterUi(VBoxContainer box)
    {
        _bpWeatherBox = new HBoxContainer();
        _bpWeatherBox.AddThemeConstantOverride("separation", 8);
        _rainBtn = new Button { Text = "Regenprobe", ToggleMode = true, FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, TooltipText = "Regnen lassen: wo Tropfen den Boden erreichen, wird er dunkel" };
        _rainBtn.Toggled += SetRain;
        _bpWeatherBox.AddChild(_rainBtn);
        box.AddChild(_bpWeatherBox);
        CreateWindUi(box);
    }

    private void SetRain(bool on)
    {
        if (_bp == null || _bpView == null) return;
        _raining = on;
        if (_rainBtn.ButtonPressed != on) _rainBtn.SetPressedNoSignal(on);
        _rainBtn.Text = on ? "Regen stoppen" : "Regenprobe";
        if (on) EnsureWetGrid();
        if (_rainView != null) _rainView.Emitting = on;
    }

    /// <summary>Raster des nassen Bodens über der ganzen Baufläche; neu, wenn sich die Felder geändert haben.</summary>
    /// <summary>Nasse Flecken: je trockenes Feld ein Sechseck auf seiner Höhe, die Textur über die ganze Fläche gespannt.</summary>
    private ArrayMesh WetMesh(float x0, float z0, float w, float h)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var corners = HexCorners(Flaeche.Radius);
        void V(Vector3 p) { st.SetUV(new Vector2((p.X - x0) / w, (p.Z - z0) / h)); st.SetNormal(Vector3.Up); st.AddVertex(p); }
        foreach (var (f, c) in _fieldAt)
        {
            if (_surfaceAt.ContainsKey(f)) continue;
            var y = new Vector3(0, c.Y + 0.004f, 0);
            for (int n = 0; n < 6; n++)
            {
                V(c with { Y = 0 } + y);
                V(c with { Y = 0 } + y + (corners[(n + 1) % 6] with { Y = 0 }));
                V(c with { Y = 0 } + y + (corners[n] with { Y = 0 }));
            }
        }
        return st.Commit();
    }

    private void EnsureWetGrid()
    {
        string key = string.Join(",", _fieldAt.OrderBy(kv => kv.Key).Select(kv => kv.Key));
        if (key == _wetKey && _wetPlane != null) return;
        _wetKey = key;
        float reach = Flaeche.Radius / Mathf.Cos(Mathf.Pi / 6f) + 0.05f;
        float x0 = _fieldAt.Values.Min(c => c.X) - reach, x1 = _fieldAt.Values.Max(c => c.X) + reach;
        float z0 = _fieldAt.Values.Min(c => c.Z) - reach, z1 = _fieldAt.Values.Max(c => c.Z) + reach;
        _wetMin = new Vector2(x0, z0);
        _wetW = Mathf.CeilToInt((x1 - x0) / Regen.Cell);
        _wetH = Mathf.CeilToInt((z1 - z0) / Regen.Cell);
        _wet = new float[_wetW * _wetH];
        _wetMask = new bool[_wetW * _wetH];
        var cells = new List<int>();
        for (int j = 0; j < _wetH; j++)
        for (int i = 0; i < _wetW; i++)
        {
            var c = new Vector3(x0 + (i + 0.5f) * Regen.Cell, 0, z0 + (j + 0.5f) * Regen.Cell);
            if (!OnArea(c) || SurfaceAt(c) != null) continue; // im Wasser wird nichts nass
            _wetMask[j * _wetW + i] = true;
            cells.Add(j * _wetW + i);
        }
        _wetCells = cells.ToArray();
        _wetImage = Image.CreateEmpty(_wetW, _wetH, false, Image.Format.Rgba8);
        _wetTex = ImageTexture.CreateFromImage(_wetImage);
        _wetPlane?.QueueFree();
        _wetPlane = new MeshInstance3D
        {
            Name = "NasserBoden",
            Mesh = WetMesh(x0, z0, _wetW * Regen.Cell, _wetH * Regen.Cell), // je Feld auf seiner Höhe
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = _wetTex, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _bpView!.AddChild(_wetPlane);
        _wetAny = false;

        // Tropfen zum Ansehen: dünne Striche, die über der Fläche fallen (Meter im Raum der Ansicht)
        _rainView?.QueueFree();
        _rainView = new CpuParticles3D
        {
            Name = "Regen", Emitting = _raining, Amount = Mathf.Clamp(_wetCells.Length / 8, 300, 2500), Lifetime = 0.75f, LocalCoords = true,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3((x1 - x0) / 2f, 0.1f, (z1 - z0) / 2f),
            Position = new Vector3((x0 + x1) / 2f, Regen.Height * 0.75f, (z0 + z1) / 2f),
            Direction = Vector3.Down, Spread = 2f, InitialVelocityMin = 6f, InitialVelocityMax = 7f, Gravity = Vector3.Zero,
            Mesh = new BoxMesh { Size = new Vector3(0.012f, 0.28f, 0.012f) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.75f, 0.82f, 0.95f, 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _bpView.AddChild(_rainView);
    }

    /// <summary>Je Physikschritt: Tropfen fallen lassen (Strahlen von oben), Boden nass machen oder trocknen.</summary>
    private void ProcessRain(float dt)
    {
        if (_raining) EnsureWetGrid();
        if (_wetPlane == null) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        if (_raining && _wetCells.Length > 0)
        {
            int rays = Mathf.Clamp(_wetCells.Length / Regen.CellsPerRay, Regen.RaysMin, Regen.RaysMax);
            var space = _cam.GetWorld3D().DirectSpaceState;
            for (int r = 0; r < rays; r++)
            {
                int cell = _wetCells[_rainRng.Next(_wetCells.Length)];
                float x = _wetMin.X + (cell % _wetW + (float)_rainRng.NextDouble()) * Regen.Cell;
                float z = _wetMin.Y + (cell / _wetW + (float)_rainRng.NextDouble()) * Regen.Cell;
                var hit = space.Ray(PhysOrigin + new Vector3(x, Regen.Height, z), PhysOrigin + new Vector3(x, MinFieldY - 0.5f, z), FloorLayer | PieceLayer);
                if (hit is { } on && SlipsThrough(on)) hit = space.Ray(on.Position + Vector3.Down * (Streuen.MaxFill * Streuen.Layer), PhysOrigin + new Vector3(x, MinFieldY - 0.5f, z), FloorLayer | PieceLayer, new[] { ((CollisionObject3D)on.Collider!).GetRid() });
                if (hit is not { } drop || drop.Collider != _floor) continue; // ein Teil fängt den Tropfen
                var at = drop.Position - PhysOrigin;
                int i = (int)((at.X - _wetMin.X) / Regen.Cell), j = (int)((at.Z - _wetMin.Y) / Regen.Cell);
                if (i < 0 || j < 0 || i >= _wetW || j >= _wetH || !_wetMask[j * _wetW + i]) continue;
                ref float w = ref _wet[j * _wetW + i];
                w = Mathf.Min(1f, w + Regen.PerDrop);
                _wetAny = true;
            }
        }
        else if (_wetAny)
        {
            float dry = dt / Regen.DryTime;
            bool any = false;
            for (int k = 0; k < _wet.Length; k++)
                if (_wet[k] > 0f) { _wet[k] = Mathf.Max(0f, _wet[k] - dry); any |= _wet[k] > 0f; }
            if (!any) DrawWet();
            _wetAny = any;
        }
        if (_wetAny && Now >= _wetDrawAt) { _wetDrawAt = Now + 1.0 / Regen.Redraw; DrawWet(); }
        _rainMs = sw.Elapsed.TotalMilliseconds;
    }

    private void DrawWet()
    {
        if (_wetImage == null || _wetTex == null) return;
        var data = new byte[_wetW * _wetH * 4];
        for (int k = 0; k < _wet.Length; k++)
        {
            if (_wet[k] <= 0f) continue;
            data[4 * k] = 28; data[4 * k + 1] = 20; data[4 * k + 2] = 12;
            data[4 * k + 3] = (byte)(255f * Regen.Dark * Mathf.Sqrt(_wet[k]));
        }
        _wetImage.SetData(_wetW, _wetH, false, Image.Format.Rgba8, data);
        _wetTex.Update(_wetImage);
    }

    /// <summary>Anteil nasser Zellen (über halb nass) in einem Rechteck der Fläche (m, Physikraum relativ zur Mitte).</summary>
    private float WetShare(Vector2 min, Vector2 max)
    {
        int all = 0, wet = 0;
        foreach (int k in _wetCells)
        {
            float x = _wetMin.X + (k % _wetW + 0.5f) * Regen.Cell, z = _wetMin.Y + (k / _wetW + 0.5f) * Regen.Cell;
            if (x < min.X || x > max.X || z < min.Y || z > max.Y) continue;
            all++;
            if (_wet[k] > 0.5f) wet++;
        }
        return all == 0 ? 0f : wet / (float)all;
    }

    /// <summary>Beim Beenden des Versuchs: alles zurück (die Knoten gehen mit der Ansicht).</summary>
    private void StopRain()
    {
        _raining = false;
        _wetPlane = null;
        _rainView = null;
        _wetImage = null;
        _wetTex = null;
        _wetKey = "";
        _wetAny = false;
        _wetCells = Array.Empty<int>();
        if (_rainBtn != null) { _rainBtn.SetPressedNoSignal(false); _rainBtn.Text = "Regenprobe"; }
    }
}
