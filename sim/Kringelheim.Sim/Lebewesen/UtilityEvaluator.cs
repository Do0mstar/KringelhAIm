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
        var f = c as Dorf.Foermling;
        bool player = f is { IsPlayer: true };
        if (player && action is ActionKind.Wander or ActionKind.Gather or ActionKind.Haul or ActionKind.Mate or ActionKind.Fish) return 0f;
        // Im Boot (ADR 0015): weiterfischen und heimfahren, unterwegs höchstens aus dem Fang essen
        if (f is { Boat: not null }) return action switch { ActionKind.Fish => 3f, ActionKind.Eat => Urgency(c.Hunger) * (p.CarriesFood ? 1f : 0f), _ => 0f };
        float raw = action switch
        {
            // gesehener Räuber: Flucht nur, wenn er nah ist oder näher kommt (ADR 0024, Punkt 3); sonst Wachsamkeit
            ActionKind.Flee => p.Threat != null ? (p.ThreatApproaching
                    ? 2.5f * (1f - (float)p.ThreatDistance / (AwareRange(c) + 1f)) * (f != null ? 1.3f - 0.6f * f.Courage : 1f)
                    : 0f)
                // eben aus dem Blick verloren (Kurzzeitgedächtnis): die Stelle meiden, halb so dringend
                : p.ThreatMemoryField != null ? RememberedThreatWeight * 2.5f * Math.Max(0f, 1f - (float)p.ThreatMemoryDistance / (MemoryAwareRange(c) + 1f)) * (f != null ? 1.3f - 0.6f * f.Courage : 1f)
                : 0f,
            // Wachsam vor einem fernen Räuber, der nicht näherkommt (ADR 0024, Punkt 3)
            ActionKind.Alert => p.Threat != null && !p.ThreatApproaching ? AlertWeight : 0f,
            ActionKind.Eat when p.IsVillager && (p.CarriesFood || p.StackFoodField >= 0) => Urgency(c.Hunger),
            ActionKind.Gather => f != null ? GatherScore(f, p) : 0f,
            ActionKind.Fish => f != null ? BoatFishScore(f, p) : 0f,
            ActionKind.Haul => f != null ? HaulScore(f, p) : 0f,
            // Baupläne: je dringlicher, desto lieber; fleißige Förmlinge packen eher an
            // Freude vom Feuer (M1 Schritt 6, Adrian): wer sich gefreut hat, hilft lieber beim Bauen
            ActionKind.Work => f != null && p.WorkField >= 0 ? (0.1f + 0.12f * p.WorkUrgency) * (0.6f + 0.8f * f.Diligence) * p.Wakefulness * (1f + JoyWorkBoost * f.Joy) : 0f,
            ActionKind.Warm => f != null && !player ? WarmScore(f, p) : 0f,
            ActionKind.Kindle => f != null && !player ? KindleScore(f, p) : 0f,
            ActionKind.Dry => f != null && !player ? DryScore(f, p) : 0f,
            ActionKind.Catch => f != null && !player ? CatchScore(f, p) : 0f,
            ActionKind.Tend => f != null && !player ? TendScore(f, p) : 0f,
            ActionKind.Adorn => f != null && !player && p.AdornSpot >= 0 && f.Hunger <= 0.6f ? AdornWeight * (1f + f.Joy) * p.Wakefulness : 0f,
            ActionKind.Potter => f != null && !player ? PotteryScore(f, p) : 0f,
            ActionKind.Walk => f is { MoveOrder: >= 0 } ? 5f : 0f,
            ActionKind.Idle => player ? 0.45f : 0f, // die Spielfigur kümmert sich erst um sich, wenn es drängt
            ActionKind.Drink => Urgency(c.Thirst) * (p.WaterField >= 0 ? 1f : f != null && p.VesselWaterField >= 0 ? 0.9f : c.KnownWater >= 0 ? 0.8f : f != null ? 0.4f : SearchWaterWeight)
                + (f == null && c.Thirst >= CriticalThirst ? CriticalThirstWeight : 0f),
            ActionKind.Eat when f != null => s.Diet.Grazes
                ? Urgency(c.Hunger) * (p.FoodField >= 0 ? 0.6f + Math.Min(0.4f, p.FoodScore) : 0.3f)
                  + (p.FoodField >= 0 ? FattenWeight * (1f - c.Reserve) : 0f)
                : 0f,
            ActionKind.Eat => AnimalEat(c, p),
            ActionKind.Hunt => s.Diet.Hunts && c.HuntCooldown <= 0 && (f != null || c.Foraging)
                ? (Urgency(c.Hunger) * (p.Prey != null ? 1f : p.PreyMemoryField != null ? RememberedPreyWeight : 0.35f) + (f == null ? Commit(c) + HungerPriority(c) : 0f)) * (0.4f + 0.6f * p.Wakefulness)
                : 0f,
            // Schlafdruck für Tiere und Förmlinge (ADR 0022); die Spielfigur schläft nach Müdigkeit allein
            ActionKind.Sleep => player ? c.Tiredness * (1.6f - 1.2f * p.Wakefulness) : SleepScore(c, p) * EveningAtFireDamp(f, p),
            ActionKind.Mate => MateScore(c, p),
            ActionKind.Wander => 0.08f + 0.05f * p.Wakefulness,
            _ => 0f,
        };
        // Wachsamkeit (ADR 0024, Punkt 3): vor einem fernen Räuber, der nicht näherkommt, ist die Lust auf Fressen
        // und Trinken gedrosselt, Schlafen unmöglich
        if (p.Threat != null && !p.ThreatApproaching)
        {
            if (action is ActionKind.Sleep) raw = 0f;
            else if (action is ActionKind.Eat or ActionKind.Drink) raw *= AlertDamp;
        }
        // Förmlinge bleiben bei einer angefangenen Handlung, statt zwischen zwei gleich dringenden hin und her zu pendeln;
        // Trinken und Essen nur, solange das Bedürfnis noch da ist (sonst trinken sie ohne Durst stundenlang weiter)
        if (f != null && raw > 0f && action == c.Action && action is not (ActionKind.Wander or ActionKind.Idle)
            && !(action == ActionKind.Drink && c.Thirst <= NeedForCommit || action == ActionKind.Eat && c.Hunger <= NeedForCommit))
            raw += Commitment;
        return raw * s.Weight(action);
    }

    /// <summary>Wie stark Durst ein Tier treibt, das keine Trinkstelle kennt (1 = wie mit Wasser in Sicht). Suchen dauert, also nicht zu spät los.</summary>
    public float SearchWaterWeight { get; set; } = 0.7f;

    /// <summary>Ab diesem Durst geht Trinken eines Tiers vor Fressen und Schlafen: Durst tötet schneller als Hunger, und Trinken geht schnell.</summary>
    public float CriticalThirst { get; set; } = 0.8f;

    /// <summary>Zuschlag auf das Trinken ab <see cref="CriticalThirst"/>: Dann geht Trinken auch vor Fressen bei größtem Hunger, aber nicht vor Flucht.</summary>
    public float CriticalThirstWeight { get; set; } = 0.75f;

    /// <summary>Solange ein Tier auf Nahrungssuche ist (<see cref="Creature.Foraging"/>), zählen Fressen und Jagen so viel mehr.</summary>
    public float ForageCommit { get; set; } = 0.3f;
    /// <summary>Jagdlust, wenn die Beute eben aus dem Blick verschwand (Kurzzeitgedächtnis), statt 1 für Beute in Sicht.</summary>
    public float RememberedPreyWeight { get; set; } = 0.8f;
    /// <summary>Fluchtlust vor einem eben aus dem Blick verlorenen Räuber, als Anteil der Flucht vor einem gesehenen.</summary>
    public float RememberedThreatWeight { get; set; } = 0.5f;
    /// <summary>So nah am Räuber (Anteil der eigenen Wahrnehmungsweite) wird auf der Flucht gerannt (ADR 0024).</summary>
    public float FleeRunShare { get; set; } = 0.5f;
    /// <summary>Nutzen der Wachsamkeit vor einem fernen, nicht näher kommenden Räuber (ADR 0024, Punkt 3).</summary>
    public float AlertWeight { get; set; } = 0.4f;
    /// <summary>Anteil der Lust auf Fressen und Trinken, solange ein ferner Räuber wahrgenommen wird; Schlafen ist dann 0.</summary>
    public float AlertDamp { get; set; } = 0.4f;

    /// <summary>Ab diesem Hunger (Sättigung unter 15 %) geht Nahrung vor allem außer Flucht und großem Durst.</summary>
    public float StarvingFrom { get; set; } = 0.85f;

    /// <summary>Zuschlag auf Fressen und Jagen bei größtem Hunger; wächst ab <see cref="StarvingFrom"/> von null an.</summary>
    public float StarvingWeight { get; set; } = 0.4f;

    /// <summary>
    /// Schlafdruck (ADR 0022): Ein Tier schläft ein ab Müdigkeit <c>SleepFrom + SleepFromActive × Wachheit</c>, in seiner
    /// Ruhezeit also schon bei wenig Müdigkeit, in seiner Aktivzeit erst bei viel. Einmal eingeschlafen, schläft es sich aus.
    /// </summary>
    public float SleepFrom { get; set; } = 0.1f;
    /// <summary>Zuschlag auf <see cref="SleepFrom"/> bei voller Wachheit.</summary>
    public float SleepFromActive { get; set; } = 0.4f;
    /// <summary>Ausgeschlafen döst ein Tier weiter, bis seine Wachheit diesen Wert übersteigt (Aktivzeit der Art).</summary>
    public float WakeFrom { get; set; } = 0.4f;
    /// <summary>Lust weiterzudösen: unter Flucht, kritischem Durst und größtem Hunger, über gewöhnlichem Hunger und Umherziehen.</summary>
    public float DozeWeight { get; set; } = 0.6f;
    /// <summary>Ab diesem Hunger oder Durst steht ein dösender Förmling auf (Tiere erst bei größtem Hunger, kritischem Durst).</summary>
    public float VillagerWakeNeed { get; set; } = 0.6f;

    /// <summary>Zuschlag für ein schlafendes Tier, solange es noch müde ist.</summary>
    public float SleepCommit { get; set; } = 0.3f;

    private float SleepScore(Creature c, in Perception p)
    {
        bool sleeping = c.Action == ActionKind.Sleep;
        bool asleep = sleeping && c.Tiredness > 0.02f;
        // Ausgeschlafen in der Ruhezeit: weiterdösen, außer Durst oder Hunger werden bedrohlich (Gefahr: Flucht gewinnt ohnehin).
        // Förmlinge stehen schon bei Hunger oder Durst ab VillagerWakeNeed auf: Ihr Essen liegt oft weit weg (Boot, Lager).
        bool villager = c is Dorf.Foermling;
        float wakeHunger = villager ? VillagerWakeNeed : StarvingFrom, wakeThirst = villager ? VillagerWakeNeed : CriticalThirst;
        if (sleeping && !asleep && p.Wakefulness <= WakeFrom && c.Thirst < wakeThirst && c.Hunger < wakeHunger) return DozeWeight;
        // Förmlinge schlafen bei kritischem Durst oder größtem Hunger nicht weiter, auch müde nicht (Tiere: Zuschläge auf
        // Trinken und Jagen/Fressen geben dort den Vorrang)
        if (villager && (c.Thirst >= CriticalThirst || c.Hunger >= StarvingFrom)) return 0f;
        if (!asleep && c.Tiredness < SleepFrom + SleepFromActive * p.Wakefulness) return 0f;
        return c.Tiredness * (1.6f - 1.2f * p.Wakefulness) + (asleep ? SleepCommit : 0f);
    }

    /// <summary>Bei großem Durst hält die Nahrungssuche nicht mehr fest.</summary>
    private float Commit(Creature c) => c.Thirst >= CriticalThirst ? 0f : ForageCommit;

    private float HungerPriority(Creature c) =>
        c.Hunger <= StarvingFrom || c.Thirst >= CriticalThirst ? 0f : StarvingWeight * (c.Hunger - StarvingFrom) / (1f - StarvingFrom);

    /// <summary>
    /// Fressen eines Tiers (Phase 1): nur auf Nahrungssuche, dann mit festem Zuschlag, damit es dabei bleibt. Ein Kadaver in
    /// Sicht lockt schon ab <see cref="CreatureSystem.ForageStop"/> Hunger: Der Jäger frisst über mehrere Mahlzeiten daran.
    /// Solange Futter oder ein Kadaver in Sicht ist, fressen sich Tiere weiter Vorrat an.
    /// </summary>
    private float AnimalEat(Creature c, in Perception p)
    {
        var s = c.Species;
        bool carcass = p.CarcassField >= 0;
        bool carrion = !carcass && p.CarrionScentField >= 0; // Aas gerochen (Phase 4): lockt, aber weniger als gesehenes
        if (!s.Diet.Grazes && !carcass && !carrion) return 0f;
        float sight = carcass ? 1f : p.FoodField >= 0 ? 0.6f + Math.Min(0.4f, p.FoodScore) : carrion ? SmelledCarrionWeight : 0.3f;
        bool hungry = c.Foraging || (carcass && c.Hunger > CreatureSystem.ForageStop);
        float need = hungry ? Urgency(c.Hunger) * sight + Commit(c) + HungerPriority(c) : 0f;
        // Vorrat anfressen, solange es Futter gibt: Pflanzen und Fisch in Sicht oder ein Kadaver
        float fatten = carcass || (s.Diet.Grazes && p.FoodField >= 0) ? FattenWeight * (1f - c.Reserve) : 0f;
        return need + fatten;
    }

    /// <summary>Lust auf gerochenes Aas, als Anteil von gesehenem (Phase 4).</summary>
    public float SmelledCarrionWeight { get; set; } = 0.7f;

    /// <summary>Bonus für die laufende Handlung eines Förmlings.</summary>
    public float Commitment { get; set; } = 0.2f;

    /// <summary>Bis zu diesem Durst/Hunger gilt das Bedürfnis als gestillt (wie die Schwelle, bei der die Handlung endet): kein Bonus fürs Weitertrinken/-essen.</summary>
    public float NeedForCommit { get; set; } = 0.02f;

    /// <summary>So viele Einheiten Essbares je Förmling soll im Lager liegen; darunter wird gesammelt.</summary>
    public float StorageFoodTarget { get; set; } = 100f;

    /// <summary>Lust, das eigene Bett zu schmücken (ADR 0028); mit Freude mehr.</summary>
    public float AdornWeight { get; set; } = 0.4f;

    /// <summary>So viel lieber sammelt er, wenn er dafür am Angelsteg sitzen kann (ADR 0027).</summary>
    public float JettyFun { get; set; } = 0.2f;

    /// <summary>Beeren sammeln: lohnt sich, wenn das Lager knapp ist; fleißige Förmlinge sammeln eher.</summary>
    private float GatherScore(Dorf.Foermling f, in Perception p)
    {
        if (p.StorageField < 0 || p.FoodField < 0 && p.AngleSpot < 0) return 0f;
        if (f.Carried != null && (f.Action != ActionKind.Gather || f.CarriedAmount >= f.Carried.Carry)) return 0f;
        float shortage = Math.Clamp(1f - p.StorageFoodPerHead / StorageFoodTarget, 0f, 1f);
        float keepGoing = f.Action == ActionKind.Gather ? 0.1f : 0f;
        // am Steg angeln macht Spaß: dafür geht er auch hin, wenn das Lager voll ist
        float jetty = p.AngleSpot >= 0 && f.Hunger <= 0.6f ? JettyFun * (1f + FunAgain * p.AngleFun) : 0f;
        return ((0.12f + 0.35f * shortage) * (0.6f + 0.8f * f.Diligence) + jetty + keepGoing) * p.Wakefulness;
    }

    /// <summary>
    /// Mit dem Boot fischen (ADR 0015): wie Sammeln, wenn das Lager knapp ist und von einem freien Boot aus Fisch
    /// erreichbar ist; ein wenig lieber als Sammeln, wenn dort mehr Fisch ist als am Sammelplatz Nahrung.
    /// </summary>
    private float BoatFishScore(Dorf.Foermling f, in Perception p)
    {
        if (p.StorageField < 0 || p.BoatFishField < 0 || p.BoatDock < 0) return 0f;
        if (f.Carried != null && f.CarriedAmount > 0f && f.Carried.Id != "fisch") return 0f;
        float shortage = Math.Clamp(1f - p.StorageFoodPerHead / StorageFoodTarget, 0f, 1f);
        float keepGoing = f.Action == ActionKind.Fish ? 0.1f : 0f;
        float better = p.BoatFishScore > p.FoodScore ? 1.15f : 0.85f;
        return ((0.12f + 0.35f * shortage) * (0.6f + 0.8f * f.Diligence) * better + keepGoing) * p.Wakefulness;
    }


    /// <summary>So viel lieber packt ein Förmling mit voller Freude beim Bauen an (M1 Schritt 6).</summary>
    public float JoyWorkBoost { get; set; } = 0.5f;
    /// <summary>Lust aufs Feuer am Abend (Treffpunkt).</summary>
    public float WarmEveningWeight { get; set; } = 0.7f;
    /// <summary>Lust aufs Feuer, wenn es kalt ist (bei 0 °C und darunter voll).</summary>
    public float WarmColdWeight { get; set; } = 0.6f;

    /// <summary>
    /// Ans Feuer (M1 Schritt 6): nur zu einem gesehenen oder gemerkten brennenden Feuer (ADR 0020); abends und bei Kälte,
    /// gesellige Förmlinge lieber. Ein nur erinnertes Feuer lockt weniger.
    /// </summary>
    private float WarmScore(Dorf.Foermling f, in Perception p)
    {
        if (p.FireField < 0 && f.KnownFire < 0) return 0f;
        float cold = Math.Clamp((16f - Oekosystem.EcologyState.ToCelsius(p.Temperature)) / 16f, 0f, 1f);
        float want = WarmEveningWeight * p.Evening + WarmColdWeight * cold;
        if (want <= 0f) return 0f;
        return want * (0.7f + 0.6f * f.Sociability) * (p.FireField >= 0 ? 1f : 0.7f);
    }


    /// <summary>Lust, Fisch zum Trocknen aufzuhängen (ADR 0026); mit Fisch in der Hand mehr.</summary>
    public float DryWeight { get; set; } = 0.35f;

    /// <summary>
    /// Feuer machen (ADR 0026): aus demselben Grund, aus dem man ans Feuer geht (Abend, Kälte), wenn eine gemerkte Feuerstelle
    /// kein Feuer hat oder bald ausgeht. Ein wenig lieber als bloß daneben zu sitzen, sonst geht es aus.
    /// </summary>
    /// <summary>So viel lieber macht er wieder, was ihm zuletzt voll Spaß gemacht hat (ADR 0026).</summary>
    public float FunAgain { get; set; } = 0.3f;

    private float KindleScore(Dorf.Foermling f, in Perception p)
    {
        if (p.KindleSpot < 0) return 0f;
        float cold = Math.Clamp((16f - Oekosystem.EcologyState.ToCelsius(p.Temperature)) / 16f, 0f, 1f);
        float want = WarmEveningWeight * p.Evening + WarmColdWeight * cold;
        if (want <= 0.05f) return 0f;
        return want * (0.7f + 0.6f * f.Sociability) * (1f + FunAgain * p.KindleFun) + (p.KindleFeeds ? Commitment + 0.05f : 0f);
    }

    private float DryScore(Dorf.Foermling f, in Perception p)
    {
        if (p.DrySpot < 0 || f.Hunger > 0.6f) return 0f;
        bool inHand = f.Carried?.Id == Bauen.CraftSystem.RawFish;
        return (inHand ? 0.55f : DryWeight) * (0.6f + 0.8f * f.Diligence) * (0.5f + 0.5f * p.Wakefulness) * (1f + FunAgain * p.DryFun);
    }

    /// <summary>Töpfern: Grundlust, ohne Auftrag; Füllen ein wenig lieber, weil Wasser fehlt, wenn die Schalen leer sind.</summary>
    public float PotteryWeight { get; set; } = 0.3f;

    private float PotteryScore(Dorf.Foermling f, in Perception p)
    {
        if (p.PotteryStep == PotteryStep.None || f.Hunger > 0.6f || f.Thirst > 0.6f) return 0f;
        float w = p.PotteryStep == PotteryStep.Fill ? PotteryWeight + 0.1f : PotteryWeight;
        return w * (0.6f + 0.8f * f.Diligence) * (0.3f + 0.7f * p.Wakefulness) * (1f + JoyWorkBoost * f.Joy);
    }

    /// <summary>Tiere fangen: am Tag, wenn ein Gehege Platz hat; mit einem Tier am Strick geht es erst nach Hause.</summary>
    private static float CatchScore(Dorf.Foermling f, in Perception p)
    {
        if (p.CatchPen < 0) return 0f;
        if (f.Leading != null) return 1.2f;
        if (f.Hunger > 0.6f || f.HuntCooldown > 0f) return 0f;
        return (p.Livestock != null ? 0.6f : 0.3f) * (0.7f + 0.6f * f.Courage) * p.Wakefulness;
    }

    /// <summary>Tiere versorgen: je leerer der Trog, desto lieber.</summary>
    private static float TendScore(Dorf.Foermling f, in Perception p) =>
        p.TendSpot < 0 ? 0f : (0.3f + 0.6f * p.TendNeed) * (0.7f + 0.6f * f.Diligence) * (0.3f + 0.7f * p.Wakefulness);

    /// <summary>
    /// Abends mit einem bekannten brennenden Feuer legt sich ein Förmling nicht gleich schlafen, sondern setzt sich erst
    /// ans Feuer (dort ruht er auch); wer schon schläft oder sehr müde ist, schläft weiter.
    /// </summary>
    private static float EveningAtFireDamp(Dorf.Foermling? f, in Perception p)
    {
        if (f == null || p.Evening <= 0f || (p.FireField < 0 && f.KnownFire < 0)) return 1f;
        if (f.Action == ActionKind.Sleep || f.Tiredness >= 0.85f) return 1f;
        return 1f - 0.6f * p.Evening;
    }
    /// <summary>Geht er wegen der Kälte ans Feuer (sonst wegen des Abends)? Für die Erklärung im Infofenster.</summary>
    internal bool WarmForCold(in Perception p) =>
        WarmColdWeight * Math.Clamp((16f - Oekosystem.EcologyState.ToCelsius(p.Temperature)) / 16f, 0f, 1f) > WarmEveningWeight * p.Evening;
    /// <summary>Getragenes ins Lager bringen, oder herumliegende Stapel dorthin tragen.</summary>
    private static float HaulScore(Dorf.Foermling f, in Perception p)
    {
        if (p.StorageField < 0) return 0f;
        float diligence = 0.6f + 0.8f * f.Diligence;
        // wer noch sammelt (Beeren oder für ein Sammelziel), trägt erst heim, wenn die Hände voll sind
        bool stillGathering = (f.Action == ActionKind.Gather || (f.Action == ActionKind.Work && f.WorkGoal >= 0)) && f.Carried != null && f.CarriedAmount < f.Carried.Carry;
        if (f.Carried != null && f.CarriedAmount > 0f) return (stillGathering ? 0.15f : 0.45f) * diligence * (0.5f + 0.5f * p.Wakefulness);
        return p.LooseStackField >= 0 ? 0.25f * diligence * p.Wakefulness : 0f;
    }

    /// <summary>Bedürfnisse wirken erst spürbar, dann immer dringlicher.</summary>
    private static float Urgency(float need) => need * need * 1.5f + need * 0.2f;

    /// <summary>So weit nimmt ein Lebewesen Gefahr wahr: Sichtweite bei Tag, bei Tieren auch Gehör (Phase 2).</summary>
    /// <summary>Gerochene Gefahr (Phase 4): so weit, wie das Tier riecht, sonst wie gesehen oder gehört.</summary>
    private static float MemoryAwareRange(Creature c) => c.LastThreat.Smelled ? Math.Max(AwareRange(c), c.Senses.Smell) : AwareRange(c);

    internal static float AwareRange(Creature c) =>
        c is Dorf.Foermling ? c.Senses.SightRange(c.Species) : Math.Max(c.Senses.SightRange(c.Species), c.Senses.HearingRange);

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
