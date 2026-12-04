namespace Kringelheim.Sim.Lebewesen;


/// <summary>
/// Bewertet eine Handlung mit einer Punktzahl (ADR 0007). Austauschbar, damit später gelernte
/// Gewichte oder ein ML-Modell eingehängt werden können.
/// </summary>
public interface IActionEvaluator
{
    float Score(Creature c, ActionKind action, in Perception p);
}

/// <summary>Allgemeine Nutzenregeln für alle Arten; Arten ändern nur Gewichte und Werte.</summary>
public sealed class UtilityEvaluator : IActionEvaluator
{
    public float Score(Creature c, ActionKind action, in Perception p)
    {
        var s = c.Species;
        float raw = action switch
        {
            ActionKind.Flee => p.Threat == null ? 0f : 2.5f * (1f - (float)p.ThreatDistance / (s.Perception + 1)),
            ActionKind.Drink => Urgency(c.Thirst) * (p.WaterField >= 0 ? 1f : c.KnownWater >= 0 ? 0.8f : 0.4f),
            ActionKind.Eat => s.Diet.EatsPlants
                ? Urgency(c.Hunger) * (p.FoodField >= 0 ? 0.6f + Math.Min(0.4f, p.FoodScore) : 0.3f)
                  + (p.FoodField >= 0 ? FattenWeight * (1f - c.Reserve) : 0f) // Vorrat anfressen, solange es Futter gibt
                : 0f,
            ActionKind.Hunt => s.Diet.Hunts && c.HuntCooldown <= 0 ? Urgency(c.Hunger) * (p.Prey != null ? 1f : 0.35f) * (0.4f + 0.6f * p.Wakefulness) : 0f,
            ActionKind.Sleep => c.Tiredness * (1.6f - 1.2f * p.Wakefulness),
            ActionKind.Mate => MateScore(c, p),
            ActionKind.Wander => 0.08f + 0.05f * p.Wakefulness,
            _ => 0f,
        };
        return raw * s.Weight(action);
    }

    /// <summary>Bedürfnisse wirken erst spürbar, dann immer dringlicher.</summary>
    private static float Urgency(float need) => need * need * 1.5f + need * 0.2f;

    /// <summary>Wie gern ein sattes Tier trotzdem frisst, um Fett anzusetzen (bei leerer Reserve).</summary>
    public float FattenWeight { get; set; } = 0.12f;

    /// <summary>
    /// Für so viele Tage muss die Nahrung in Sichtweite jeden Artgenossen ringsum satt machen,
    /// sonst gibt es keine Jungen. Daraus entsteht eine Tragfähigkeit je Gegend.
    /// </summary>
    public float BreedFoodDays { get; set; } = 25f;

    private float MateScore(Creature c, in Perception p)
    {
        if (p.Mate == null || !c.IsAdult || c.IsPregnant || c.FatherlessCooldown > 0) return 0f;
        if (c.Hunger > 0.3f || c.Thirst > 0.4f) return 0f; // nur gut genährt
        // Revier: zu viele Artgenossen ringsum, oder zu wenig Nahrung je Kopf: keine Jungen.
        var s = c.Species;
        if (p.Crowding > s.Territory) return 0f;
        if (p.FoodSupply / (p.Crowding + 1) < s.HungerRate * BreedFoodDays) return 0f;
        return 0.45f * p.Wakefulness + 0.1f;
    }
}
