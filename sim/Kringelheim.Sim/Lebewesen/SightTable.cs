using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Vorberechnete Umgebung für das Sehen (Phase 2): alle Felder bis zu einem Radius in Spiralreihenfolge (wie
/// <see cref="HexCoord.SpiralSteps"/>), je Feld die Richtung vom Mittelpunkt und die ein oder zwei Nachbarn einen Ring
/// weiter innen. Über diese Nachbarn wird die Deckung entlang der Sichtlinie aufsummiert: Ein Feld genau auf einer Ecke
/// hat einen inneren Nachbarn, eins auf einer Kante zwei, zwischen denen die Linie hindurchgeht (dann der Mittelwert).
/// Billig (ein Durchgang über die Spirale), dafür nur eine Näherung der echten Sichtlinie.
/// </summary>
public sealed class SightTable
{
    public HexCoord.Step[] Steps = Array.Empty<HexCoord.Step>();
    /// <summary>Richtung vom Mittelpunkt im Bogenmaß (atan2 der Ebene, 0 = Osten).</summary>
    public float[] Angle = Array.Empty<float>();
    /// <summary>Innere Nachbarn als Index in diese Tabelle, -1 = keiner.</summary>
    public int[] InnerA = Array.Empty<int>(), InnerB = Array.Empty<int>();

    private static SightTable[][] _cache = { Array.Empty<SightTable>(), Array.Empty<SightTable>() };

    public static SightTable Get(int radius, int rowParity)
    {
        var cache = Volatile.Read(ref _cache);
        if (radius < cache[rowParity].Length) return cache[rowParity][radius];
        lock (typeof(SightTable))
        {
            cache = _cache;
            if (radius < cache[rowParity].Length) return cache[rowParity][radius];
            var grown = new SightTable[2][];
            for (int p = 0; p < 2; p++)
            {
                grown[p] = new SightTable[radius + 1];
                for (int r = 0; r <= radius; r++) grown[p][r] = r < cache[p].Length ? cache[p][r] : Build(r, p);
            }
            Volatile.Write(ref _cache, grown);
            return grown[rowParity][radius];
        }
    }

    private static SightTable Build(int radius, int parity)
    {
        var offsets = HexCoord.SpiralOffsets(radius);
        var index = new Dictionary<HexCoord, int>();
        for (int k = 0; k < offsets.Length; k++) index[offsets[k].Offset] = k;
        var t = new SightTable
        {
            Steps = HexCoord.SpiralSteps(radius, parity),
            Angle = new float[offsets.Length],
            InnerA = new int[offsets.Length],
            InnerB = new int[offsets.Length],
        };
        for (int k = 0; k < offsets.Length; k++)
        {
            var (o, d) = offsets[k];
            var (x, y) = o.Center();
            t.Angle[k] = MathF.Atan2(y, x);
            t.InnerA[k] = t.InnerB[k] = -1;
            if (d == 0) continue;
            foreach (var dir in HexCoord.Directions)
            {
                var n = o + dir;
                if (n.DistanceTo(new HexCoord(0, 0)) != d - 1) continue;
                if (t.InnerA[k] < 0) t.InnerA[k] = index[n]; else t.InnerB[k] = index[n];
            }
        }
        return t;
    }
}
