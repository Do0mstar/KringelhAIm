using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Dorf;

/// <summary>
/// Sammelziel (Meilenstein 1): So viel eines Guts soll im Lager liegen. Liegt weniger dort, holen Förmlinge das Gut aus
/// der Natur (<see cref="Good.Source"/>) oder von herumliegenden Stapeln und tragen es ins Lager. Wie ein Bauplan
/// kein Befehl, sondern ein Angebot an Arbeit, das Förmlinge nach Nutzen annehmen.
/// </summary>
public sealed class GatherGoal : IMaterialWait
{
    internal GatherGoal(int id, Good good, float target, int urgency)
    {
        Id = id;
        Good = good;
        Target = target;
        Urgency = urgency;
    }

    public int Id { get; }
    public Good Good { get; }
    /// <summary>So viele Einheiten sollen im Lager liegen.</summary>
    public float Target { get; internal set; }
    /// <summary>Dringlichkeit 1 (niedrig) bis 3 (hoch).</summary>
    public int Urgency { get; internal set; }
    /// <summary>Bis zu diesem Tick hat niemand einen Fundort gefunden; bis dahin ruht das Sammelziel.</summary>
    public long NoMaterialUntil { get; set; } = -1;

    /// <summary>Menge des Guts auf allen Lagerfeldern.</summary>
    public float Stored(World world) => world.Stacks.Total(world.Village.StorageFields, g => g == Good);

    /// <summary>Fehlt noch etwas, und ist seit dem letzten vergeblichen Suchen genug Zeit vergangen?</summary>
    public bool NeedsWork(World world) => world.Tick >= NoMaterialUntil && Stored(world) < Target - 0.01f;
}
