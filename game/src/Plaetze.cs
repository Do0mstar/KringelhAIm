using System.Collections.Generic;
using System.Linq;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>Erkannte Plätze (ADR 0026) in Worten: für den Baumodus und das Infofenster. Ohne Godot.</summary>
public static class Plaetze
{
    /// <summary>„Bett: ohne Dach, windgeschützt“: was es ist und wie gut es taugt.</summary>
    public static string Describe(SpotShape s) => $"{s.Name}: {Quality(s)}";

    public static string Quality(SpotShape s)
    {
        if (s.Problem != null) return s.Problem;
        string roof = s.Cover >= 0.75f ? "trocken bei Regen" : s.Cover >= 0.3f ? "halb überdacht" : "ohne Dach";
        return s.Kind switch
        {
            SpotKind.Fireplace => s.Inside.Count switch { 0 => "ohne Holz", 1 => "ein Stock liegt bereit", var n => $"{n} Stöcke liegen bereit" },
            SpotKind.Pen => $"{s.Size:0} m², Platz für {PenRoom(s.Size)}",
            SpotKind.Jetty => $"das Wasser ist hier {s.Size * 100f:0} cm tief",
            SpotKind.ClayPit => s.Inside.Count >= BuildingState.MinFooting ? "mit Trittfläche" : "ohne Trittfläche, man steckt ab und zu fest",
            SpotKind.PotteryTable => $"Tisch {s.Size * 100f:0} cm hoch",
            SpotKind.Bed => $"{(s.Way.Count > 0 ? "oben, " : "")}{roof}, {(s.Shelter.Average() >= 0.6f ? "windgeschützt" : "es kann ziehen")}",
            _ => $"Platz für {Spot.CapacityOf(s):0} Fische, {roof}",
        };
    }

    private static string DecorName(Sim.Dorf.Decor d) => d switch
    {
        Sim.Dorf.Decor.Pillow => "Kissen", Sim.Dorf.Decor.Flowers => "Blumen", Sim.Dorf.Decor.Pennant => "Wimpel", _ => "bunten Steinen",
    };

    private static string PenRoom(float area)
    {
        int big = (int)(area / 2.5f), small = (int)(area / Spot.MinRoom);
        string hares = small == 1 ? "einen Hasen" : $"{small} Hasen";
        return big == 0 ? hares : $"{(big == 1 ? "ein Wildschwein" : $"{big} Wildschweine")} oder {hares}";
    }

    /// <summary>Ein Platz in der Welt, so wie er gerade ist.</summary>
    public static string Describe(Spot s, World w)
    {
        var now = new List<string> { Quality(s.Shape) };
        if (s.Kind == SpotKind.DryingRack && s.HangingAmount > 0.01f)
            now.Add($"{s.HangingAmount:0} hängen, die ersten zu {s.Hanging[0].Progress * 100:0} % trocken" + (s.Wet(w) > 0.05f ? ", im Regen geht es nicht weiter" : ""));
        if (s.Kind == SpotKind.Pen)
        {
            now.Add(s.Herd.Count == 0 ? "noch leer" : "darin: " + string.Join(", ", s.Herd.GroupBy(c => c.Species.Name).Select(g => $"{g.Count()} × {g.Key}")));
            if (s.Herd.Count > 0) now.Add(s.Trough > 0.05f ? $"Futter und Wasser für {(s.Trough < 1f ? "weniger als einen Tag" : $"{s.Trough:0.#} Tage")}" : "der Trog ist leer");
        }
        if (s.Kind == SpotKind.ClayPit && s.Dug > 0.5f) now.Add($"{s.Dug:0} Lehm gestochen");
        if (s.Kind == SpotKind.PotteryTable && w.Village.Vessels.Count(x => x.Field == s.Field && x.Carrier < 0 && x.State == Sim.Dorf.VesselState.Raw) is > 0 and var raw) now.Add(raw == 1 ? "eine Schale trocknet hier" : $"{raw} Schalen trocknen hier");
        if (s.Kind == SpotKind.Bed)
        {
            if (s.OwnerIn(w) is { } owner) now.Add($"gehört {owner.Name}" + (s.Decor.Count == 0 ? "" : ", geschmückt mit " + string.Join(", ", s.Decor.Select(DecorName))));
            var here = w.Village.Members.FindAll(m => m.Alive && m.AtSpot && m.UseSpot == s.Id);
            if (here.Count > 0) now.Add($"{string.Join(" und ", here.Select(m => m.Name))} {(here.Count == 1 ? "schläft" : "schlafen")} hier");
            if (s.Wet(w) > 0.1f) now.Add("gerade nass");
            else if (s.Draft(w) > 0.4f) now.Add("gerade zieht es");
        }
        return $"{s.Name}: {string.Join("; ", now)}";
    }
}
