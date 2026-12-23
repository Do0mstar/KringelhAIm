using System.Collections.Generic;
using System.Linq;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>Erkannte Plätze (ADR 0026) in Worten: für den Baumodus und das Infofenster. Ohne Godot.</summary>
public static class Plaetze
{
    /// <summary>„Bett: ohne Dach, windgeschützt“: was es ist und wie gut es taugt.</summary>
    public static string Describe(SpotShape s) => $"{Spot.NameOf(s.Kind)}: {Quality(s)}";

    public static string Quality(SpotShape s)
    {
        if (s.Problem != null) return s.Problem;
        string roof = s.Cover >= 0.75f ? "trocken bei Regen" : s.Cover >= 0.3f ? "halb überdacht" : "ohne Dach";
        return s.Kind switch
        {
            SpotKind.Fireplace => s.Inside.Count switch { 0 => "ohne Holz", 1 => "ein Stock liegt bereit", var n => $"{n} Stöcke liegen bereit" },
            SpotKind.Bed => $"{roof}, {(s.Shelter.Average() >= 0.6f ? "windgeschützt" : "es kann ziehen")}",
            _ => $"Platz für {Spot.CapacityOf(s):0} Fische, {roof}",
        };
    }

    /// <summary>Ein Platz in der Welt, so wie er gerade ist.</summary>
    public static string Describe(Spot s, World w)
    {
        var now = new List<string> { Quality(s.Shape) };
        if (s.Kind == SpotKind.DryingRack && s.HangingAmount > 0.01f)
            now.Add($"{s.HangingAmount:0} hängen, die ersten zu {s.Hanging[0].Progress * 100:0} % trocken" + (s.Wet(w) > 0.05f ? ", im Regen geht es nicht weiter" : ""));
        if (s.Kind == SpotKind.Bed)
        {
            if (w.Village.Members.Find(m => m.Alive && m.AtSpot && m.UseSpot == s.Id) is { } f) now.Add($"{f.Name} schläft hier");
            if (s.Wet(w) > 0.1f) now.Add("gerade nass");
            else if (s.Draft(w) > 0.4f) now.Add("gerade zieht es");
        }
        return $"{s.Name}: {string.Join("; ", now)}";
    }
}
