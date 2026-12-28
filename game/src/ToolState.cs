using System;
using System.Collections.Generic;
using System.Linq;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Werkzeuge (ADR 0017, CONTEXT.md): es ist immer genau eins aktiv, sonst Beobachten. Der Knopf „Bauen“ ist
/// <see cref="Basteln"/>, das freie Bauen (ADR 0026); <see cref="Bauen"/> (Wände, Türen, Böden) hat keinen Knopf mehr und
/// läuft nur noch in Probeaufbauten (--werkzeug, --vorschau).
/// </summary>
public enum Werkzeug { Beobachten, Lager, Acker, Boot, Bauen, Basteln }

/// <summary>
/// Werkzeugzustand (ADR 0017): Werkzeug, Bauteil, Material, Dringlichkeit und Pflanze.
/// Wandert aus dem Observer hierher, damit die Knöpfe der Werkzeugleiste und die
/// Tastenkürzel denselben Zustand bedienen. Reine Daten, ohne Godot und ohne Simulation.
/// </summary>
public sealed class ToolState
{
    /// <summary>Läuft aus, wenn sich ein Wert ändert; die Werkzeugleiste zeichnet die Knöpfe nach.</summary>
    public event Action? Geaendert;

    /// <summary>Das aktive Werkzeug.</summary>
    public Werkzeug Werkzeug { get; private set; } = Werkzeug.Beobachten;

    /// <summary>Bauteil für neue Baupläne.</summary>
    public PartKind Bauteil { get; private set; } = PartKind.Wall;

    /// <summary>Baumaterial für neue Baupläne.</summary>
    public string MaterialId { get; private set; } = "holz";

    /// <summary>Priorität für neue Baupläne und Äcker (1 = niedrig bis 3 = hoch).</summary>
    public int Dringlichkeit { get; private set; } = 2;

    /// <summary>Pflanzenart für neue Äcker.</summary>
    public string Pflanze { get; private set; } = "wildgetreide";

    /// <summary>Name des gewählten Bauteils, für Anzeige und Hinweise.</summary>
    public string BauteilName => PartName(Bauteil);

    /// <summary>Name des gewählten Baumaterials, für Anzeige und Hinweise.</summary>
    public string MaterialName => MaterialCatalog.Get(MaterialId)?.Name ?? MaterialId;

    /// <summary>Die Dringlichkeit als Wort (ADR 0017: Worte statt Zahlen).</summary>
    public string DringlichkeitName => DringlichkeitsName(Dringlichkeit);

    public static string PartName(PartKind k) => k switch
    {
        PartKind.Wall => "Wand", PartKind.Door => "Tür", PartKind.Floor => "Boden", _ => "Decke",
    };

    /// <summary>Die Dringlichkeit als Wort (1 = niedrig, 2 = mittel, 3 = hoch).</summary>
    public static string DringlichkeitsName(int u) => u switch { 1 => "niedrig", 2 => "mittel", _ => "hoch" };

    /// <summary>Wählt ein Werkzeug; Beobachten hebt jedes andere Werkzeug auf.</summary>
    public void Waehle(Werkzeug w)
    {
        if (Werkzeug == w) return;
        Werkzeug = w;
        Geaendert?.Invoke();
    }

    /// <summary>Knopfdruck oder Kürzel: schaltet ein Werkzeug an oder ab.</summary>
    public void Wechsle(Werkzeug w) => Waehle(Werkzeug == w ? Werkzeug.Beobachten : w);

    /// <summary>Nächstes Bauteil (Wand, Tür, Boden); das Material passt danach zum Bauteil.</summary>
    public void NaechstesBauteil() => SetzeBauteil(Bauteil switch
    {
        PartKind.Wall => PartKind.Door, PartKind.Door => PartKind.Floor, _ => PartKind.Wall,
    });

    /// <summary>Setzt das Bauteil; passt das Material nicht mehr, nimmt das nächste, das passt.</summary>
    public void SetzeBauteil(PartKind k)
    {
        if (Bauteil == k) return;
        Bauteil = k;
        if (MaterialCatalog.Get(MaterialId)?.Allows(k) != true)
        {
            foreach (var m in MaterialCatalog.Default)
                if (m.Allows(k)) { MaterialId = m.Id; break; }
        }
        Geaendert?.Invoke();
    }

    /// <summary>Nächstes Material, das zum Bauteil passt; Schritt 0 behält das eigene, wenn es passt.</summary>
    public void NaechstesMaterial(int schritt = 1)
    {
        var alle = MaterialCatalog.Default;
        int i = Math.Max(0, alle.ToList().FindIndex(m => m.Id == MaterialId));
        for (int n = 0; n < alle.Count; n++)
        {
            var m = alle[(i + schritt + n) % alle.Count];
            if (m.Allows(Bauteil)) { SetzeMaterial(m.Id); return; }
        }
    }

    /// <summary>Setzt das Baumaterial; Knöpfe bieten nur Materialien an, die zum Bauteil passen.</summary>
    public void SetzeMaterial(string id)
    {
        if (MaterialId == id) return;
        MaterialId = id;
        Geaendert?.Invoke();
    }

    /// <summary>Die Dringlichkeit im Kreis weiter (1 bis <see cref="BuildingState.MaxUrgency"/>).</summary>
    public void NaechsteDringlichkeit() => SetzeDringlichkeit(Dringlichkeit % BuildingState.MaxUrgency + 1);

    /// <summary>Setzt die Dringlichkeit (1 bis <see cref="BuildingState.MaxUrgency"/>).</summary>
    public void SetzeDringlichkeit(int u)
    {
        u = Math.Clamp(u, 1, BuildingState.MaxUrgency);
        if (Dringlichkeit == u) return;
        Dringlichkeit = u;
        Geaendert?.Invoke();
    }

    /// <summary>Nächste Pflanze im Kreis der anbaubaren Arten (für neue Äcker).</summary>
    public void NaechstePflanze(IReadOnlyList<string> kandidaten)
    {
        if (kandidaten.Count == 0) return;
        int i = kandidaten.ToList().FindIndex(k => k == Pflanze);
        SetzePflanze(kandidaten[(i + 1) % kandidaten.Count]);
    }

    /// <summary>Setzt die Pflanzenart für neue Äcker.</summary>
    public void SetzePflanze(string id)
    {
        if (Pflanze == id) return;
        Pflanze = id;
        Geaendert?.Invoke();
    }
}