using Godot;

namespace Kringelheim.Game.Views;

/// <summary>Gedeckte, natürliche Diorama-Farben an einer Stelle.</summary>
public static class Palette
{
    public static readonly Color SoilCoast = new("b3a27a");
    public static readonly Color SoilLow = new("7a6a4e");
    public static readonly Color SoilHigh = new("7b766c");
    public static readonly Color SoilPeak = new("9a978f");
    public static readonly Color Dry = new("a4995f");
    public static readonly Color Snow = new("e6eaec");
    public static readonly Color WallEarth = new("6b5843");
    public static readonly Color WallRock = new("6d6961");
    public static readonly Color SeaBed = new("8f8466");
    public static readonly Color Water = new(0.22f, 0.40f, 0.48f, 0.78f);
    public static readonly Color Trunk = new("5a4632");
    /// <summary>Lehmufer: rotbraun, schimmert auch durchs Gras (Töpfern).</summary>
    public static readonly Color Clay = new("7a3d27");

    /// <summary>Bodenfarbe nach relativer Höhe.</summary>
    public static Color Soil(float elevation) => elevation switch
    {
        <= 0f => SeaBed,
        < 0.06f => SoilCoast,
        < 0.5f => SoilLow.Lerp(SoilHigh, (elevation - 0.06f) / 0.44f),
        _ => SoilHigh.Lerp(SoilPeak, Mathf.Clamp((elevation - 0.5f) / 0.5f, 0, 1)),
    };
}
