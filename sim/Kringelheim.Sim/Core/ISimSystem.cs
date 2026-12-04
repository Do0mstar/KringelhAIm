namespace Kringelheim.Sim.Core;

/// <summary>
/// Ein Simulationssystem verändert die Welt pro Tick nach einfachen lokalen Regeln.
/// Emergenz entsteht aus dem Zusammenspiel mehrerer kleiner Systeme, nicht aus Skripten.
/// </summary>
public interface ISimSystem
{
    void Tick(World world);
}
