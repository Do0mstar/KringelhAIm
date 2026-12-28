namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Eine geplante Form (ADR 0025): Gestalt, Kasten aus Zellen (I0..I1, J0..J1, K0..K1, jeweils einschließlich) und
/// Material. Zylinder stehen senkrecht, Kugeln füllen den Kasten als Ellipsoid.
/// </summary>
public sealed class FormBlock : IMaterialOrder
{
    // ---------- Bau durch Förmlinge (M1 Schritt 3) ----------

    /// <summary>Schon herangetragenes Material in Einheiten des Guts; liegt am Bauraum, nicht mehr in der Welt.</summary>
    public float Delivered { get; set; }
    /// <summary>Arbeit am Block in Tagen; bleibt beim Unterbrechen erhalten, wer weitermacht, macht hier weiter.</summary>
    public float Progress { get; internal set; }
    public bool Built { get; internal set; }
    /// <summary>Schon verbrauchtes Material (z. B. Brennholz, das ins Feuer gegangen ist); kommt beim Zurücknehmen nicht wieder.</summary>
    public float Spent { get; internal set; }
    public long NoMaterialUntil { get; set; } = -1;
    public bool HasMaterial => Delivered >= Cost - 0.01f;
    /// <summary>So lange dauert das Bauen, wenn das Material da ist (Tage).</summary>
    public float WorkDays => MathF.Max(0.02f, Cells.Count * 0.01f);

    internal FormBlock(int id, ShapeKind kind, int i0, int j0, int k0, int i1, int j1, int k1, BuildMaterial material)
    {
        Id = id; Kind = kind; Material = material;
        I0 = Math.Min(i0, i1); I1 = Math.Max(i0, i1);
        J0 = Math.Min(j0, j1); J1 = Math.Max(j0, j1);
        K0 = Math.Min(k0, k1); K1 = Math.Max(k0, k1);
        Cells = Fill(Kind, I0, J0, K0, I1, J1, K1);
    }

    public int Id { get; }
    public ShapeKind Kind { get; }
    public BuildMaterial Material { get; }
    public int I0 { get; }
    public int J0 { get; }
    public int K0 { get; }
    public int I1 { get; }
    public int J1 { get; }
    public int K1 { get; }

    public int Width => I1 - I0 + 1;
    public int Depth => J1 - J0 + 1;
    public int Height => K1 - K0 + 1;

    /// <summary>Zellen, deren Mitte in der Form liegt.</summary>
    public IReadOnlyList<FormCell> Cells { get; }

    /// <summary>Echtes Volumen der Form in m³ (nicht die Zellzahl).</summary>
    public float Volume => Width * Depth * Height * FormGrid.CellVolume * Kind switch
    {
        ShapeKind.Box => 1f,
        ShapeKind.Cylinder => MathF.PI / 4f,
        _ => MathF.PI / 6f,
    };

    /// <summary>Gewicht in kg, aus den gefüllten Zellen.</summary>
    public float Weight => Cells.Count * Material.Weight;

    /// <summary>So viele Einheiten des Guts kostet die Form (aufgerundet).</summary>
    public int Cost => (int)MathF.Ceiling(Volume / FormGrid.CellVolume * Material.PerCell - 0.001f);

    public static IReadOnlyList<FormCell> Fill(ShapeKind kind, int i0, int j0, int k0, int i1, int j1, int k1)
    {
        var cells = new List<FormCell>();
        // Halbachsen und Mitte in Zelleinheiten
        float ax = (i1 - i0 + 1) / 2f, ay = (j1 - j0 + 1) / 2f, az = (k1 - k0 + 1) / 2f;
        float cx = i0 + ax, cy = j0 + ay, cz = k0 + az;
        for (int k = k0; k <= k1; k++)
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float dx = (i + 0.5f - cx) / ax, dy = (j + 0.5f - cy) / ay, dz = (k + 0.5f - cz) / az;
                    bool inside = kind switch
                    {
                        ShapeKind.Box => true,
                        ShapeKind.Cylinder => dx * dx + dy * dy <= 1f + 1e-4f,
                        _ => dx * dx + dy * dy + dz * dz <= 1f + 1e-4f,
                    };
                    if (inside) cells.Add(new FormCell(i, j, k));
                }
        return cells;
    }
}
