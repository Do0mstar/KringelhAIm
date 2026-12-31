namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Regeln des Tragwerks, ohne Szene (Tests: FrameMathTests): Was über Bindungen mit dem Boden verbunden ist, steht. Jedes
/// Holz darf nur eine bestimmte Strecke frei liegen, überstehen und Gewicht tragen; jede Bindung hält eine Grenzlast.
/// Das Ergebnis hängt nur vom Aufbau ab, nicht von der Reihenfolge oder von Schwingungen.
/// </summary>
public static class FrameMath
{
    /// <summary>So weit (m, waagrecht) darf ein Holz zwischen zwei Stützen frei liegen und über die letzte hinausragen.</summary>
    public static float MaxSpan = 2.8f, MaxOverhang = 1.8f;
    /// <summary>Biegemoment (Nm), das ein 4 cm dicker Ast (Halbmesser) trägt; mit der Dicke steigt es in der dritten Potenz.</summary>
    public static float Bending = 200f;
    /// <summary>Last (N), die eine Bindung trägt.</summary>
    public static float TieForce = 1100f;
    /// <summary>Ab hier gelb; ab 1 bricht es.</summary>
    public static float Warn = 0.8f;
    /// <summary>Näher beieinander zählen zwei Stützen als eine (Gabel: Bast um beide Zinken).</summary>
    private const float SameSpot = 0.08f;

    public enum Reason { None, Span, Overhang, Load, Tie }

    /// <summary>Ein Holz: Enden und Loch entlang seiner Achse (m), Anteil der Länge, der waagrecht liegt.</summary>
    public sealed record Member(float From, float To, float Flat, float Radius, float Weight, float? Ground = null, bool Fixed = false);
    public sealed record Tie(int A, float AtA, int B, float AtB);
    public sealed record Load(int On, float At, float Force);

    /// <summary><see cref="Gen"/> zählt die Bindungen bis zum Boden (−1: kein Halt), <see cref="Use"/> ist die Auslastung (1 = Grenze).</summary>
    public sealed record Rating(int Gen, float Use, Reason Why, float Amount)
    {
        public bool Holds => Gen >= 0;
    }

    public static float Strength(float radius) => Bending * MathF.Pow(radius / 0.04f, 3f);

    /// <param name="side">Die Kräfte drücken von der Seite (Wind, Strömung): Dann zählt nur die Biegung, nicht freie Strecke und
    /// Überstand, und <see cref="Member.Flat"/> ist der Anteil der Länge quer zur Kraft.</param>
    public static (Rating[] Members, float[] TieUse) Solve(IReadOnlyList<Member> members, IReadOnlyList<Tie> ties, IReadOnlyList<Load> loads, bool side = false)
    {
        int n = members.Count;
        var at = new List<(int Tie, int Other, float At)>[n];
        for (int i = 0; i < n; i++) at[i] = new();
        for (int t = 0; t < ties.Count; t++)
        {
            at[ties[t].A].Add((t, ties[t].B, ties[t].AtA));
            at[ties[t].B].Add((t, ties[t].A, ties[t].AtB));
        }

        // Halt: vom Boden aus über die Bindungen
        var gen = Enumerable.Repeat(-1, n).ToArray();
        var order = new List<int>();
        for (int i = 0; i < n; i++) if (members[i].Ground != null || members[i].Fixed) { gen[i] = 0; order.Add(i); }
        for (int k = 0; k < order.Count; k++)
            foreach (var (_, o, _) in at[order[k]])
                if (gen[o] < 0) { gen[o] = gen[order[k]] + 1; order.Add(o); }

        var forces = new List<(float At, float F)>[n];
        for (int i = 0; i < n; i++)
        {
            const int parts = 8; // Eigengewicht gleichmäßig verteilt
            var m = members[i];
            forces[i] = Enumerable.Range(0, parts).Select(k => (m.From + (m.To - m.From) * (k + 0.5f) / parts, m.Weight / parts)).ToList();
        }
        foreach (var l in loads) forces[l.On].Add((l.At, l.Force));

        var ratings = new Rating[n];
        var tieLoad = new float[ties.Count];
        for (int i = 0; i < n; i++) if (gen[i] < 0) ratings[i] = new Rating(-1, 0f, Reason.None, 0f);
        // von oben nach unten: Jedes Holz gibt seine Last an die Stützen weiter, die näher am Boden sind
        for (int k = order.Count - 1; k >= 0; k--)
        {
            int i = order[k];
            var m = members[i];
            if (m.Fixed) { ratings[i] = new Rating(0, 0f, Reason.None, 0f); continue; }
            var carry = at[i].Where(x => gen[x.Other] < gen[i]).Select(x => (x.At, x.Tie)).ToList();
            if (m.Ground is { } hole) carry.Add((hole, -1));
            carry.Sort((x, y) => x.At.CompareTo(y.At));
            foreach (var (s, f) in forces[i])
            {
                int right = carry.FindIndex(c => c.At >= s);
                if (right == 0) Give(carry[0], f);
                else if (right < 0) Give(carry[^1], f);
                else
                {
                    var (a, b) = (carry[right - 1], carry[right]);
                    float share = b.At - a.At > 1e-4f ? (s - a.At) / (b.At - a.At) : 0.5f;
                    Give(a, f * (1f - share));
                    Give(b, f * share);
                }
            }
            // Eine Strebe zwischen zwei gleich gestützten Hölzern verkürzt beiden die freie Strecke, trägt aber keine Last
            // im Kreis: So macht sie einen Bau nie schwächer.
            var props = carry.Select(c => c.At).Concat(at[i].Where(x => gen[x.Other] == gen[i]).Select(x => x.At)).OrderBy(x => x).ToList();
            var spots = new List<float>();
            foreach (float s in props) if (spots.Count == 0 || s - spots[^1] > SameSpot) spots.Add(s);
            ratings[i] = Rate(m, gen[i], spots, forces[i], side);

            void Give((float At, int Tie) to, float f)
            {
                if (to.Tie < 0) return;
                tieLoad[to.Tie] += f;
                var t = ties[to.Tie];
                bool isA = t.A == i;
                forces[isA ? t.B : t.A].Add((isA ? t.AtB : t.AtA, f));
            }
        }
        return (ratings, tieLoad.Select(f => f / TieForce).ToArray());
    }

    private static Rating Rate(Member m, int gen, List<float> spots, List<(float At, float F)> forces, bool side)
    {
        var best = new Rating(gen, 0f, Reason.None, 0f);
        void Worse(float use, Reason why, float amount) { if (use > best.Use) best = new Rating(gen, use, why, amount); }
        float strength = Strength(m.Radius);
        // Überstand links und rechts
        foreach (int end in new[] { -1, 1 })
        {
            float s = end < 0 ? spots[0] : spots[^1];
            float over = (end < 0 ? s - m.From : m.To - s) * m.Flat;
            if (!side) Worse(over / MaxOverhang, Reason.Overhang, over);
            var beyond = forces.Where(f => (f.At - s) * end > 0f).ToList();
            Worse(beyond.Sum(f => f.F * MathF.Abs(f.At - s)) * m.Flat / strength, Reason.Load, beyond.Sum(f => f.F) / 9.8f);
        }
        for (int i = 1; i < spots.Count; i++)
        {
            var (a, b) = (spots[i - 1], spots[i]);
            float len = b - a;
            if (!side) Worse(len * m.Flat / MaxSpan, Reason.Span, len * m.Flat);
            var on = forces.Where(f => f.At > a && f.At < b).ToList();
            float left = on.Sum(f => f.F * (b - f.At) / len);
            float most = on.Select(x => left * (x.At - a) - on.Where(f => f.At < x.At).Sum(f => f.F * (x.At - f.At))).DefaultIfEmpty(0f).Max();
            Worse(most * m.Flat / strength, Reason.Load, on.Sum(f => f.F) / 9.8f);
        }
        return best;
    }

    /// <summary>Der Grund in Worten, wie er am Holz steht.</summary>
    public static string Text(Reason why, float amount) => why switch
    {
        Reason.Span => $"Zu weit ohne Stütze ({amount:0.0} m)",
        Reason.Overhang => $"Ragt zu weit hinaus ({amount:0.0} m)",
        Reason.Load => $"Zu schwer beladen ({amount:0} kg)",
        Reason.Tie => "Zu viel Gewicht an dieser Bindung",
        _ => "",
    };
}
