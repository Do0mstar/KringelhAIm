using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Schaut der Jagd zu (Diagnose, z. B. <see cref="Auswertung.HuntDiagnosis"/>): jede Entscheidung mit ihrer Wahrnehmung
/// und jeder Zugriff. Darf nichts verändern und keinen Zufall ziehen; die Simulation rechnet mit und ohne bitgleich.
/// </summary>
public interface IHuntWatcher
{
    /// <summary>Nach der Wahl, vor dem Wechsel: <c>c.Action</c> ist noch die alte Handlung.</summary>
    void Decided(World world, Creature c, ActionKind next, in Perception p);

    void Strike(World world, Creature hunter, Creature prey, float chance, bool caught);
}
