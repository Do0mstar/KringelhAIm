namespace Kringelheim.Sim.Dorf;

/// <summary>Wie weit ein Gefäß ist: frisch geformt, im Feuer, gebrannt.</summary>
public enum VesselState { Raw, Firing, Fired }

/// <summary>
/// Eine Schale oder ein Topf aus Lehm (Töpfern, docs/plan-freies-basteln.md). Jedes Stück ist anders: Größe und Schönheit
/// hängen am Können dessen, der es geformt hat. Gebrannt hält es Wasser, gemessen in Schlucken.
/// </summary>
public sealed class Vessel
{
    public required int Id { get; init; }
    /// <summary>0..1: klein bis groß; bestimmt, wie viel hineinpasst.</summary>
    public required float Size { get; init; }
    /// <summary>0..1: krumm und hässlich bis hübsch und großartig.</summary>
    public required float Beauty { get; init; }
    /// <summary>Name dessen, der es geformt hat.</summary>
    public required string Maker { get; init; }
    public VesselState State { get; internal set; }
    /// <summary>Im Feuer: wie weit es gebrannt ist (0..1).</summary>
    public float Burnt { get; internal set; }
    /// <summary>Wasser darin, in Schlucken.</summary>
    public float Water { get; internal set; }
    /// <summary>Feld, auf dem es steht; wird es getragen, das Feld des Trägers.</summary>
    public int Field { get; internal set; }
    /// <summary>Nummer des Förmlings, der es trägt, sonst -1.</summary>
    public int Carrier { get; internal set; } = -1;

    /// <summary>So viele Schlucke passen hinein.</summary>
    public float Capacity => 1f + 3f * Size;
    public bool Full => Water >= Capacity - 0.01f;
    public string Name => NameOf(Size);
    public static string NameOf(float size) => size < 0.35f ? "kleine Schale" : size < 0.7f ? "Schale" : "Topf";
    /// <summary>Wie es aussieht, in einem Wort.</summary>
    public string Look => Beauty < 0.3f ? "krumm" : Beauty < 0.6f ? "ordentlich" : Beauty < 0.85f ? "hübsch" : "großartig";
}
