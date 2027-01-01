using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Bonus fürs Weitermachen (Commitment): Förmlinge trinken und essen nicht ohne Bedürfnis weiter.</summary>
public class CommitmentTests
{
    [Fact]
    public void Gestillter_Durst_Gibt_Keinen_Bonus_Fuers_Weitertrinken()
    {
        var sim = Lichtung.Create(1);
        var f = sim.World.Village.Members.First(m => !m.IsPlayer);
        var ev = (UtilityEvaluator)sim.Creatures!.Evaluator;
        var p = new Perception { WaterField = 0 };
        float weight = f.Species.Weight(ActionKind.Drink);

        f.Thirst = 0.01f;
        f.Action = ActionKind.Wander;
        float ohne = ev.Score(f, ActionKind.Drink, p);
        f.Action = ActionKind.Drink;
        Assert.Equal(ohne, ev.Score(f, ActionKind.Drink, p));

        f.Thirst = 0.5f;
        f.Action = ActionKind.Wander;
        float durstig = ev.Score(f, ActionKind.Drink, p);
        f.Action = ActionKind.Drink;
        Assert.Equal(durstig + ev.Commitment * weight, ev.Score(f, ActionKind.Drink, p), 4);
    }

    [Fact]
    public void Gestillter_Hunger_Gibt_Keinen_Bonus_Fuers_Weiteressen()
    {
        var sim = Lichtung.Create(1);
        var f = sim.World.Village.Members.First(m => !m.IsPlayer);
        var ev = (UtilityEvaluator)sim.Creatures!.Evaluator;
        var p = new Perception { IsVillager = true, StackFoodField = 0 };
        float weight = f.Species.Weight(ActionKind.Eat);

        f.Hunger = 0.01f;
        f.Action = ActionKind.Wander;
        float ohne = ev.Score(f, ActionKind.Eat, p);
        f.Action = ActionKind.Eat;
        Assert.Equal(ohne, ev.Score(f, ActionKind.Eat, p));

        f.Hunger = 0.5f;
        f.Action = ActionKind.Wander;
        float hungrig = ev.Score(f, ActionKind.Eat, p);
        f.Action = ActionKind.Eat;
        Assert.Equal(hungrig + ev.Commitment * weight, ev.Score(f, ActionKind.Eat, p), 4);
    }
}
