namespace Kringelheim.Sim.Bauen;

/// <summary>Warum eine Form nicht in den Bauraum passt.</summary>
public enum FormProblem { None, OutsideField, TooHigh, TooSmall }

/// <summary>Ergebnis der Statik je Form (ADR 0025).</summary>
/// <param name="Stands">Liegt der Schwerpunkt aus der Form und allem darauf über ihrer Auflage?</param>
/// <param name="Carried">Ruht die Form (auch mittelbar) auf einer Form, die kippt?</param>
public readonly record struct FormStatics(bool Stands, bool Carried)
{
    public bool Ok => Stands && !Carried;
}

/// <summary>
/// Ein Bauraum auf einem Feld (ADR 0023/0025): geplante Formen im 0,5-m-Raster. Neue Formen setzen
/// sich auf das, was im Grundriss schon steht, daher überlappen Formen nie. Noch ohne Gebäudetyp und ohne Bau.
/// </summary>
public sealed class FormPlot
{
    internal FormPlot(int id, int field, int layer)
    {
        Id = id;
        Field = field;
        Layer = layer;
    }

    public int Id { get; }
    /// <summary>Feld, an dessen Mitte das Raster hängt.</summary>
    public int Field { get; }
    /// <summary>Schicht der Feldoberfläche beim Anlegen; K = 0 liegt darauf.</summary>
    public int Layer { get; }
    /// <summary>Steigt bei jeder Änderung, damit die Darstellung neu zeichnet.</summary>
    public int Version { get; private set; }

    private readonly List<FormShape> _shapes = new();
    private readonly Dictionary<FormCell, FormShape> _occupied = new();
    private int _nextShapeId = 1;
    private Dictionary<int, FormStatics>? _statics;

    public IReadOnlyList<FormShape> Shapes => _shapes;

    /// <summary>Form in dieser Zelle, oder null.</summary>
    public FormShape? ShapeAt(FormCell c) => _occupied.GetValueOrDefault(c);

    /// <summary>Oberste Form über einer Grundrisszelle, oder null.</summary>
    public FormShape? TopShapeAt(int i, int j) => _shapes.Where(s => s.Cells.Any(c => c.I == i && c.J == j)).MaxBy(s => s.K1);

    /// <summary>Erste freie Höhe über dem Grundriss I0..I1, J0..J1: über der höchsten gefüllten Zelle.</summary>
    public int BaseFor(int i0, int j0, int i1, int j1)
    {
        int k = 0;
        foreach (var c in _occupied.Keys)
            if (c.I >= Math.Min(i0, i1) && c.I <= Math.Max(i0, i1) && c.J >= Math.Min(j0, j1) && c.J <= Math.Max(j0, j1))
                k = Math.Max(k, c.K + 1);
        return k;
    }

    /// <summary>Die Form, die ein Ziehen von Zelle a nach b mit dieser Höhe ergäbe (noch nicht geplant), und ob sie passt.</summary>
    public (FormShape Shape, FormProblem Problem) Preview(ShapeKind kind, (int I, int J) a, (int I, int J) b, int height, BuildMaterial material)
    {
        height = Math.Max(1, height);
        int k0 = BaseFor(a.I, a.J, b.I, b.J);
        var shape = new FormShape(0, kind, a.I, a.J, k0, b.I, b.J, k0 + height - 1, material);
        return (shape, Check(shape));
    }

    private static FormProblem Check(FormShape s)
    {
        if (s.Cells.Count == 0) return FormProblem.TooSmall;
        if (s.Cells.Any(c => !FormGrid.InField(c.I, c.J))) return FormProblem.OutsideField;
        if (s.K1 >= FormGrid.MaxHeight) return FormProblem.TooHigh;
        return FormProblem.None;
    }

    /// <summary>Plant eine Form; null, wenn sie nicht passt.</summary>
    public FormShape? Add(ShapeKind kind, (int I, int J) a, (int I, int J) b, int height, BuildMaterial material)
    {
        var (preview, problem) = Preview(kind, a, b, height, material);
        if (problem != FormProblem.None) return null;
        var shape = new FormShape(_nextShapeId++, kind, preview.I0, preview.J0, preview.K0, preview.I1, preview.J1, preview.K1, material);
        _shapes.Add(shape);
        foreach (var c in shape.Cells) _occupied[c] = shape;
        Changed();
        return shape;
    }

    /// <summary>
    /// Stünde die neue Form, ohne etwas umzuwerfen, das bisher steht (für die grün/rote Vorschau)?
    /// Was schon vorher kippt, zählt nicht. Ändert den Plan nicht.
    /// </summary>
    public bool WouldStand(ShapeKind kind, (int I, int J) a, (int I, int J) b, int height, BuildMaterial material)
    {
        var copy = new FormPlot(Id, Field, Layer) { _nextShapeId = _nextShapeId };
        foreach (var s in _shapes)
        {
            copy._shapes.Add(s);
            foreach (var c in s.Cells) copy._occupied[c] = s;
        }
        var added = copy.Add(kind, a, b, height, material);
        if (added == null || !copy.StaticsOf(added).Ok) return false;
        return _shapes.All(s => !StaticsOf(s).Ok || copy.StaticsOf(s).Ok);
    }

    /// <summary>Nimmt eine Form zurück. Was darauf stand, bleibt stehen (und kippt womöglich).</summary>
    public bool Remove(int shapeId)
    {
        var s = _shapes.Find(x => x.Id == shapeId);
        if (s == null) return false;
        _shapes.Remove(s);
        foreach (var c in s.Cells) _occupied.Remove(c);
        Changed();
        return true;
    }

    private void Changed()
    {
        Version++;
        _statics = null;
    }

    /// <summary>Gesamtvolumen aller Formen in m³.</summary>
    public float Volume => _shapes.Sum(s => s.Volume);

    /// <summary>Statik je Form (Id); wird nach jeder Änderung neu gerechnet.</summary>
    public FormStatics StaticsOf(FormShape s) => (_statics ??= ComputeStatics()).GetValueOrDefault(s.Id, new FormStatics(true, false));

    public bool AllStand => _shapes.All(s => StaticsOf(s).Ok);

    // ---------- Statik ----------

    /// <summary>
    /// Statik: Jede Form wird samt allem geprüft, was (auch mittelbar) auf ihr liegt. Diese Gruppe steht, wenn ihr
    /// Schwerpunkt über der konvexen Hülle ihrer Auflage liegt.
    /// </summary>
    private Dictionary<int, FormStatics> ComputeStatics()
    {
        // wer liegt direkt auf wem
        var above = _shapes.ToDictionary(s => s, _ => new List<FormShape>());
        foreach (var s in _shapes)
            foreach (var c in s.Cells)
                if (_occupied.TryGetValue(c with { K = c.K - 1 }, out var under) && under != s && !above[under].Contains(s))
                    above[under].Add(s);

        var stands = new Dictionary<FormShape, bool>();
        foreach (var s in _shapes)
        {
            // Last: die Form und alles, was (auch mittelbar) auf ihr liegt
            var load = new HashSet<FormShape> { s };
            var stack = new Stack<FormShape>(above[s]);
            while (stack.Count > 0)
            {
                var a = stack.Pop();
                if (load.Add(a)) foreach (var b in above[a]) stack.Push(b);
            }
            double mass = 0, mx = 0, my = 0;
            // Auflage der ganzen Gruppe: Zellen auf dem Boden oder auf einer Form außerhalb der Gruppe.
            // So trägt ein Balken auf zwei Säulen jede Säule nur mit, statt sie umzuwerfen.
            var support = new List<(int I, int J)>();
            foreach (var l in load)
                foreach (var c in l.Cells)
                {
                    mass += l.Material.Weight;
                    mx += l.Material.Weight * (c.I + 0.5);
                    my += l.Material.Weight * (c.J + 0.5);
                    if (c.K == 0) support.Add((c.I, c.J));
                    else if (_occupied.TryGetValue(c with { K = c.K - 1 }, out var under) && !load.Contains(under)) support.Add((c.I, c.J));
                }
            stands[s] = support.Count > 0 && mass > 0 && InsideSupport(support, (float)(mx / mass), (float)(my / mass));
        }

        // Was auf einer kippenden Form ruht, kippt mit
        var carried = new HashSet<FormShape>();
        foreach (var s in _shapes.Where(x => !stands[x]))
        {
            var stack = new Stack<FormShape>(above[s]);
            while (stack.Count > 0)
            {
                var a = stack.Pop();
                if (carried.Add(a)) foreach (var b in above[a]) stack.Push(b);
            }
        }
        return _shapes.ToDictionary(s => s.Id, s => new FormStatics(stands[s], carried.Contains(s)));
    }

    /// <summary>Liegt der Punkt (in Zelleinheiten) in der konvexen Hülle der Auflagezellen (ganze Zellflächen)?</summary>
    public static bool InsideSupport(IReadOnlyList<(int I, int J)> cells, float x, float y)
    {
        var pts = new List<(float X, float Y)>();
        foreach (var (i, j) in cells.Distinct())
        {
            pts.Add((i, j)); pts.Add((i + 1, j)); pts.Add((i, j + 1)); pts.Add((i + 1, j + 1));
        }
        var hull = ConvexHull(pts);
        const float eps = 1e-4f;
        for (int n = 0; n < hull.Count; n++)
        {
            var a = hull[n];
            var b = hull[(n + 1) % hull.Count];
            // gegen den Uhrzeigersinn: der Punkt muss links jeder Kante liegen
            float cross = (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
            if (cross < -eps) return false;
        }
        return true;
    }

    /// <summary>Konvexe Hülle (Monotone Chain), gegen den Uhrzeigersinn, ohne doppelte Punkte.</summary>
    private static List<(float X, float Y)> ConvexHull(List<(float X, float Y)> points)
    {
        var p = points.Distinct().OrderBy(q => q.X).ThenBy(q => q.Y).ToList();
        if (p.Count < 3) return p;
        static float Cross((float X, float Y) o, (float X, float Y) a, (float X, float Y) b) =>
            (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        var hull = new List<(float X, float Y)>();
        foreach (var q in p)
        {
            while (hull.Count >= 2 && Cross(hull[^2], hull[^1], q) <= 0) hull.RemoveAt(hull.Count - 1);
            hull.Add(q);
        }
        int lower = hull.Count + 1;
        for (int n = p.Count - 2; n >= 0; n--)
        {
            var q = p[n];
            while (hull.Count >= lower && Cross(hull[^2], hull[^1], q) <= 0) hull.RemoveAt(hull.Count - 1);
            hull.Add(q);
        }
        hull.RemoveAt(hull.Count - 1);
        return hull;
    }
}
