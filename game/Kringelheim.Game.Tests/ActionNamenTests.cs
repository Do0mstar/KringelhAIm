using Kringelheim.Game;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game.Tests;

/// <summary>
/// Wachter gegen eine versteckte Abhängigkeit zwischen Sim und Präsentation: Der Observer
/// liest ActionNames per Indexer (ADR 0017). Ein neuer ActionKind-Wert ohne Eintrag würde
/// im Spiel eine KeyNotFoundException werfen — dieser Test fängt das beim Commit statt erst
/// im Spiel. Namen ist bewusst Godot-frei, damit der Lauf ohne Godot-Runtime möglich ist.
/// </summary>
public class ActionNamenTests
{
    [Fact]
    public void JederActionKindHatSeinenNamen()
    {
        foreach (var action in Enum.GetValues<ActionKind>())
            Assert.True(Namen.Aktionen.ContainsKey(action), $"Namen.Aktionen fehlt der Eintrag für {action}");
    }
}