using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Aussehen von gestreutem Laub (Adrian, 28.12.2026: „deutlich kleiner … so als würde man heu oder laub ausstreuen“): sehr
/// viele kleine Blätter und Halme, lose durcheinander, dazwischen dunkles Laub, sobald die Schicht dichter wird. Alles hier ist
/// nur Darstellung und folgt aus Platz und Laubmenge der Haufen (<see cref="Shingle"/>): Das n-te Blatt eines Haufens liegt
/// immer gleich. So wächst eine Schicht, ohne dass sich Liegendes bewegt, und es gibt nichts zu speichern.
/// </summary>
public partial class Observer
{
    private static class Blatt
    {
        /// <summary>Länge (m) der Blätter und Halme; Anteil der Halme.</summary>
        public static float Min = 0.03f, Max = 0.05f, StrawMin = 0.05f, StrawMax = 0.09f, Straws = 0.22f;
        /// <summary>So viele Blätter hat ein Haufen je Lage; so weit (Anteil einer Zelle) liegen sie um seine Mitte.</summary>
        public static int PerFill = 110;
        public static float Spill = 0.85f;
        /// <summary>Dunkles Laub dazwischen: ab dieser Menge (Lagen, schwankt), Feinheit (m) des Netzes.</summary>
        public static float MatFrom = 0.42f, MatWobble = 0.22f, MatCell = 0.05f;
        /// <summary>Ein Netz wird beim Streuen höchstens so oft (s) erneuert, beim Wegnehmen seltener.</summary>
        public static double Every = 0.06, EveryRemoving = 0.12;
    }

    /// <summary>Kleiner fester Würfel je Blatt: ein eigenes Random je Blatt kostete beim Streuen über 10 ms je Bild.</summary>
    private struct Dice
    {
        private uint _x;
        public Dice(int a, int b) => _x = unchecked((uint)a * 73856093u ^ (uint)b * 19349663u ^ 0x9E3779B9u);
        public float Next()
        {
            unchecked
            {
                _x += 0x9E3779B9u;
                uint z = _x;
                z = (z ^ z >> 16) * 0x85EBCA6Bu;
                z = (z ^ z >> 13) * 0xC2B2AE35u;
                return ((z ^ z >> 16) >> 8) / 16777216f;
            }
        }
        public float Range(float a, float b) => a + (b - a) * Next();
        public int Pick(int from, int to) => from + (int)(Next() * (to - from));
    }

    /// <summary>Was von einer gestreuten Fläche schon gezeichnet ist.</summary>
    private sealed class LeafView
    {
        public readonly MultiMeshInstance3D Node;
        public readonly List<float> Buffer = new();                // je Blatt 16 Zahlen: Lage (12), Farbe (4)
        public readonly Dictionary<Shingle, int> Drawn = new();
        public readonly Queue<(double At, int Count)> Falling = new(); // Blätter erscheinen erst, wenn sie unten sind
        public double NextAt;
        public LeafView(MultiMeshInstance3D node) => Node = node;
        public int Count => Buffer.Count / 16;
        public void ShowAll() { Falling.Clear(); if (Node.Multimesh is { } m) m.VisibleInstanceCount = Count; }
    }

    private static readonly Color StrawLight = new("#dcc27a"), StrawDark = new("#b59a55");
    private static ArrayMesh? _leafMesh;

    /// <summary>Ein Blatt der Länge 1 und Breite 1, in der Mitte leicht geknickt.</summary>
    private static ArrayMesh LeafMesh()
    {
        if (_leafMesh != null) return _leafMesh;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AddLeaf(st, Transform3D.Identity, Colors.White);
        return _leafMesh = st.Commit();
    }

    private static void AddLeaf(SurfaceTool st, Transform3D at, Color color)
    {
        Vector3 a = at * new Vector3(-0.5f, 0, 0), b = at * new Vector3(0.05f, 0.12f, 0.5f), c = at * new Vector3(0.5f, 0, 0), d = at * new Vector3(0.05f, 0.12f, -0.5f);
        st.SetColor(color);
        foreach (var (p, q, r) in new[] { (a, b, c), (a, c, d) })
        {
            var n = (q - p).Cross(r - p).Normalized();
            st.SetNormal(n.Dot(at.Basis.Y) < 0 ? -n : n);
            st.AddVertex(p); st.AddVertex(q); st.AddVertex(r);
        }
    }

    /// <summary>Drehung, Größe und Farbe eines Blatts oder Halms; einige stehen hoch.</summary>
    private static (Basis Basis, Color Color) LooseLeaf(ref Dice rng)
    {
        bool straw = rng.Next() < Blatt.Straws;
        float len = straw ? rng.Range(Blatt.StrawMin, Blatt.StrawMax) : rng.Range(Blatt.Min, Blatt.Max), wid = straw ? 0.011f : len * rng.Range(0.5f, 0.7f);
        float tilt = rng.Next() < 0.08f ? 1.0f : straw ? 0.25f : 0.5f;
        var basis = Basis.FromEuler(new Vector3(rng.Range(-tilt, tilt), rng.Range(0f, Mathf.Tau), rng.Range(-tilt, tilt))) * Basis.FromScale(new Vector3(len, len, wid));
        var color = straw ? StrawLight.Lerp(StrawDark, rng.Next()) : LeafColors[rng.Pick(0, LeafColors.Length)];
        return (basis, color.Lightened(rng.Range(0f, 0.2f)).Darkened(rng.Range(0f, 0.1f)));
    }

    /// <summary>Laubmenge (Lagen) an einer Stelle der Fläche: zwischen den Mitten der Haufen fließend, außerhalb 0.</summary>
    private static float LevelAt(Dictionary<Vector2I, float> fills, float x, float z)
    {
        float u = x / Streuen.Cell, v = z / Streuen.Cell;
        int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
        float a = u - i, b = v - j;
        float F(int p, int q) => fills.GetValueOrDefault(new Vector2I(p, q));
        return Mathf.Lerp(Mathf.Lerp(F(i, j), F(i + 1, j), a), Mathf.Lerp(F(i, j + 1), F(i + 1, j + 1), a), b);
    }

    /// <summary>Gestreute Flächen nachziehen: neue Blätter anhängen, bei weniger Laub alles neu; Gefallenes erscheint.</summary>
    private void DrawStrewn(Piece roof)
    {
        var t = roof.Thatch!;
        if (t.Look == null)
        {
            var node = new MultiMeshInstance3D { MaterialOverride = roof.Mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            roof.View.AddChild(node);
            t.Look = new LeafView(node);
        }
        var look = t.Look;
        while (look.Falling.Count > 0 && look.Falling.Peek().At <= Now) look.Node.Multimesh.VisibleInstanceCount = look.Falling.Dequeue().Count;
        if (!t.MeshDirty || Now < look.NextAt) return;
        t.MeshDirty = false;

        bool less = look.Drawn.Count > 0 && (look.Drawn.Keys.Any(s => !t.Shingles.Contains(s)) || t.Shingles.Any(s => look.Drawn.TryGetValue(s, out int n) && LeavesOf(s) < n));
        look.NextAt = Now + (less ? Blatt.EveryRemoving : Blatt.Every);
        if (less) { look.Buffer.Clear(); look.Drawn.Clear(); look.Falling.Clear(); }
        var fills = t.Shingles.ToDictionary(s => s.Slot, s => s.Fill);
        int before = look.Count;
        foreach (var s in t.Shingles)
        {
            int to = LeavesOf(s);
            AddLeaves(look.Buffer, s, look.Drawn.GetValueOrDefault(s), to, fills);
            look.Drawn[s] = to;
        }
        FillLeaves(look, before, less);
        roof.View.GetChild<MeshInstance3D>(0).Mesh = MatUnder(t, fills);
    }

    /// <summary>Blätter <paramref name="from"/> bis <paramref name="to"/> eines Haufens anhängen.</summary>
    private static void AddLeaves(List<float> buffer, Shingle s, int from, int to, Dictionary<Vector2I, float> fills)
    {
        Span<float> one = stackalloc float[16];
        for (int k = from; k < to; k++)
        {
            var rng = new Dice(s.Id, k);
            float off = Streuen.Cell * Blatt.Spill;
            float x = s.Local.Origin.X + (rng.Next() + rng.Next() - 1f) * off, z = s.Local.Origin.Z + (rng.Next() + rng.Next() - 1f) * off;
            float level = Mathf.Min((k + 1f) / Blatt.PerFill, LevelAt(fills, x, z));
            var (basis, c) = LooseLeaf(ref rng);
            var o = new Vector3(x, Streuen.Under + level * Streuen.Layer + 0.006f + 0.012f * rng.Next(), z);
            (one[0], one[1], one[2], one[3]) = (basis.X.X, basis.Y.X, basis.Z.X, o.X);
            (one[4], one[5], one[6], one[7]) = (basis.X.Y, basis.Y.Y, basis.Z.Y, o.Y);
            (one[8], one[9], one[10], one[11]) = (basis.X.Z, basis.Y.Z, basis.Z.Z, o.Z);
            (one[12], one[13], one[14], one[15]) = (c.R, c.G, c.B, 1f);
            buffer.AddRange(one);
        }
    }

    /// <summary>Einige Haufen einer Fläche als eigenes Bild (sie fallen), mit dem Nullpunkt in ihrer Mitte.</summary>
    private static Node3D LooseHeaps(Piece roof, List<Shingle> heaps)
    {
        var fills = roof.Thatch!.Shingles.Concat(heaps).ToDictionary(s => s.Slot, s => s.Fill);
        var buffer = new List<float>();
        foreach (var s in heaps) AddLeaves(buffer, s, 0, LeavesOf(s), fills);
        var mid = heaps.Aggregate(Vector3.Zero, (a, s) => a + s.Local.Origin) / heaps.Count;
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = LeafMesh(), InstanceCount = buffer.Count / 16 };
        if (buffer.Count > 0) mm.Buffer = buffer.ToArray();
        var view = new Node3D { Position = mid };
        view.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = roof.Mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = -mid });
        return view;
    }

    /// <summary>Das ganze Bild sofort: Außerhalb des Baumodus zieht nichts mehr nach.</summary>
    private void FinishLeaves(Piece p)
    {
        if (p.Thatch is not { Strewn: true } t) return;
        if (t.Look != null) t.Look.NextAt = 0;
        DrawStrewn(p);
        t.Look!.ShowAll();
    }

    private static int LeavesOf(Shingle s) => Mathf.CeilToInt(s.Fill * Blatt.PerFill);

    /// <summary>Zahlen an die Grafik geben: angehängte Blätter einzeln, ein neuer oder zu kleiner Vorrat als Ganzes.</summary>
    private void FillLeaves(LeafView look, int before, bool now)
    {
        int count = look.Count;
        var mm = look.Node.Multimesh;
        if (mm == null || mm.InstanceCount < count || before > count || now)
        {
            int shown = mm?.VisibleInstanceCount ?? 0;
            int room = Mathf.Max(1024, mm != null && mm.InstanceCount >= count ? mm.InstanceCount : count * 3 / 2);
            mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = LeafMesh(), InstanceCount = room, VisibleInstanceCount = Mathf.Min(shown, count) };
            var all = new float[room * 16];
            look.Buffer.CopyTo(all);
            mm.Buffer = all;
            look.Node.Multimesh = mm;
        }
        else
            for (int i = before; i < count; i++)
            {
                float V(int k) => look.Buffer[i * 16 + k];
                mm.SetInstanceTransform(i, new Transform3D(new Basis(new Vector3(V(0), V(4), V(8)), new Vector3(V(1), V(5), V(9)), new Vector3(V(2), V(6), V(10))), new Vector3(V(3), V(7), V(11))));
                mm.SetInstanceColor(i, new Color(V(12), V(13), V(14)));
            }
        if (now) { look.Falling.Clear(); mm.VisibleInstanceCount = count; }
        else if (count > before) look.Falling.Enqueue((Now + Streuen.DropTime, count));
    }

    /// <summary>Das dunkle Laub zwischen den obersten Blättern: ein Hügel mit unregelmäßigem Rand, erst wo es dicht genug liegt.</summary>
    private static ArrayMesh MatUnder(Thatch t, Dictionary<Vector2I, float> fills)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int per = 4; // Teile je Zelle
        float cell = Streuen.Cell / per;
        var seen = new HashSet<Vector2I>();
        Vector3 At(int i, int j, out float level)
        {
            var rng = new Dice(i, j);
            float x = (i + 0.6f * (rng.Next() - 0.5f)) * cell, z = (j + 0.6f * (rng.Next() - 0.5f)) * cell;
            level = LevelAt(fills, x, z);
            float show = level - Blatt.MatFrom - Blatt.MatWobble * (2f * rng.Next() - 1f);
            var p = new Vector3(x, Streuen.Under + Mathf.Max(0f, level - 0.12f) * Streuen.Layer * (0.88f + 0.14f * rng.Next()), z);
            level = show;
            return p;
        }
        foreach (var s in t.Shingles)
            for (int di = -per; di < per; di++)
                for (int dj = -per; dj < per; dj++)
                {
                    var k = s.Slot * per + new Vector2I(di, dj);
                    if (!seen.Add(k)) continue;
                    Vector3 a = At(k.X, k.Y, out float la), b = At(k.X + 1, k.Y, out float lb), c = At(k.X + 1, k.Y + 1, out float lc), d = At(k.X, k.Y + 1, out float ld);
                    var rng = new Dice(k.Y, k.X + 5000);
                    foreach (var (p, q, r, least) in new[] { (a, b, c, Mathf.Min(la, Mathf.Min(lb, lc))), (a, c, d, Mathf.Min(la, Mathf.Min(lc, ld))) })
                    {
                        if (least < 0f) continue;
                        st.SetColor(LeafColors[rng.Pick(2, LeafColors.Length)].Darkened(0.15f + 0.25f * rng.Next()));
                        var n = (q - p).Cross(r - p).Normalized();
                        st.SetNormal(n.Y < 0 ? -n : n);
                        st.AddVertex(p); st.AddVertex(q); st.AddVertex(r);
                    }
                }
        return st.Commit();
    }
}
