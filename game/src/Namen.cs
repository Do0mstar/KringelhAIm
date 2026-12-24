using System.Collections.Generic;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game;

/// <summary>
/// Anzeigetexte für Aktionen und Todesursachen (Beobachter-Modus und Chronik).
/// Bewusst ohne Godot-Abhängigkeit: Die Tests prüfen hier, dass jeder ActionKind
/// einen Namen hat (siehe Kringelheim.Game.Tests) — der Observer liest die Namen
/// per Indexer, ein fehlender Eintrag würde das Spiel zur Laufzeit crashen.
/// </summary>
public static class Namen
{
    /// <summary>Aktionsname je <see cref="ActionKind"/>; jeder Wert muss einen Eintrag haben.</summary>
    public static readonly Dictionary<ActionKind, string> Aktionen = new()
    {
        [ActionKind.Wander] = "zieht umher", [ActionKind.Eat] = "frisst", [ActionKind.Drink] = "trinkt",
        [ActionKind.Sleep] = "schläft", [ActionKind.Flee] = "flieht", [ActionKind.Hunt] = "jagt", [ActionKind.Mate] = "sucht Partner",
        [ActionKind.Gather] = "sammelt", [ActionKind.Haul] = "trägt", [ActionKind.Walk] = "geht", [ActionKind.Idle] = "wartet", [ActionKind.Work] = "arbeitet", [ActionKind.Warm] = "wärmt sich am Feuer", [ActionKind.Kindle] = "macht Feuer", [ActionKind.Dry] = "hängt Fisch auf", [ActionKind.Potter] = "töpfert",
        [ActionKind.Catch] = "fängt Tiere", [ActionKind.Tend] = "versorgt die Tiere", [ActionKind.Adorn] = "schmückt das eigene Bett",
        [ActionKind.Fish] = "fischt mit dem Boot",
        [ActionKind.Alert] = "ist wachsam",
    };

    /// <summary>Todestext je <see cref="DeathCause"/>; None fehlt absichtlich (Lebende haben keine Todesursache).</summary>
    public static readonly Dictionary<DeathCause, string> Todesursachen = new()
    {
        [DeathCause.Hunger] = "verhungert", [DeathCause.Thirst] = "verdurstet", [DeathCause.Age] = "an Altersschwäche gestorben",
        [DeathCause.Cold] = "erfroren", [DeathCause.Eaten] = "gefressen worden",
    };
}