using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Fortpflanzung: Paarung, Tragzeit, Geburt.
/// </summary>
public sealed partial class CreatureSystem
{
    /// <summary>Paaren: neben dem Partner wird das Weibchen trächtig, sonst hingehen.</summary>
    private void ActMate(World world, Creature c)
    {
        if (c.TargetCreature is { Alive: true } mate)
        {
            if (mate.Field == c.Field || world.Terrain.CoordOf(mate.Field).DistanceTo(world.Terrain.CoordOf(c.Field)) <= 1)
            {
                var female = c.Female ? c : mate;
                var male = c.Female ? mate : c;
                if (!female.IsPregnant && female.FatherlessCooldown <= 0)
                {
                    female.PregnantDays = 0f;
                    male.FatherlessCooldown = 2f;
                }
                c.DecisionCooldown = 0;
            }
            else Step(world, c, mate.Field, false);
        }
        else c.DecisionCooldown = 0;
    }

    /// <summary>Tragzeit auf der Lebensuhr; am Ende kommen die Jungen zur Welt und erben die Orte der Mutter.</summary>
    private void UpdatePregnancy(World world, Creature c, float life)
    {
        var s = c.Species;
        c.PregnantDays += life;
        if (c.PregnantDays >= s.Gestation)
        {
            int n = _rng.Range(s.Litter[0], s.Litter[1] + 1);
            for (int k = 0; k < n; k++)
            {
                var young = Spawn(world, s, c.Field, 0f);
                Inherit(c, young); // Junge kennen die Orte der Mutter
                _born.Add(young);
                if (c.Pen is { } pen) { Pen(world, young, pen); if (k == 0) world.Village.Record(world.Tick, "Nachwuchs im Gehege!"); }
            }
            c.PregnantDays = -1f;
            c.FatherlessCooldown = s.Gestation; // Erholung nach der Geburt
        }
    }
}
