using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Entscheiden (Nutzen je Handlung, ADR 0007) und Handeln: die gewählte Handlung Schritt für Schritt ausführen.
/// </summary>
public sealed partial class CreatureSystem
{
    private readonly float[] _scores = new float[Enum.GetValues<ActionKind>().Length];

    /// <summary>Wechsel der Handlung eines Förmlings mit den drei besten Nutzenwerten und dem, was er wahrnimmt.</summary>
    private void LogDecision(World world, Dorf.Foermling f, ActionKind best, in Perception p)
    {
        var top = Actions.Where(a => _scores[(int)a] > 0f).OrderByDescending(a => _scores[(int)a]).Take(3)
            .Select(a => $"{a} {EventLog.Num(_scores[(int)a])}");
        string seen = $"Futter {(p.FoodField >= 0 ? p.FoodField : "-")}, Wasser {(p.WaterField >= 0 ? p.WaterField : "-")}, " +
                      $"Lager {(p.StorageField >= 0 ? p.StorageField : "-")} ({EventLog.Num(p.StorageFoodPerHead, "0")} je Kopf), " +
                      $"Arbeit {(p.WorkField >= 0 ? p.WorkField : "-")}{(p.Threat != null ? $", Gefahr {Who(p.Threat)}" : "")}";
        world.Log.Write(world, LogTopic.Entscheidung,
            $"{Who(f)}: {f.Action} → {best} ({string.Join(", ", top)}) · Hunger {EventLog.Num(f.Hunger)}, Durst {EventLog.Num(f.Thirst)}, " +
            $"Müdigkeit {EventLog.Num(f.Tiredness)}, trägt {(f.Carried != null ? $"{EventLog.Num(f.CarriedAmount, "0.#")} {f.Carried.Name}" : "nichts")} · sieht {seen}");
    }

    /// <summary>So viele Spielstunden dauert Wachsamkeit höchstens, bevor das Tier zu seiner Tätigkeit zurückkehrt (ADR 0024, Punkt 3).</summary>
    public float AlertMaxHours { get; set; } = 0.5f;

    /// <summary>
    /// Kommt der gesehene Räuber näher oder ist er nah (ADR 0024, Punkt 3)? Nah = höchstens <c>RunShare</c> der
    /// Wahrnehmungsweite entfernt; näher gekommen = enger als bei der letzten Wahrnehmung; die erste Sicht gilt als
    /// näher kommend. In <see cref="Decide"/> vor <c>UpdateMemory</c> rufen: dort steht LastThreat schon auf die
    /// aktuelle Räuberstelle.
    /// </summary>
    private bool ThreatApproaching(World world, Creature c, in Perception p)
    {
        if (p.ThreatDistance <= RunShare * UtilityEvaluator.AwareRange(c)) return true;
        if (!c.LastThreat.Valid || c.LastThreat.Smelled) return true; // beim ersten Sehen gilt er als sich nähernd
        var t = world.Terrain;
        return p.ThreatDistance < t.CoordOf(c.Field).DistanceTo(t.CoordOf(c.LastThreat.Field));
    }

    private void Decide(World world, Creature c, float tod)
    {
        // Umschauen: Ein stehendes Tier dreht den Blick ab und zu in eine andere Richtung (Sichern)
        if (c is not Dorf.Foermling && c.MoveProgress >= 1f && _rng.NextDouble() < LookAroundChance)
            c.Facing = AngleDiff(c.Facing + MathF.PI * (0.5f + (float)_rng.NextDouble()), 0f);
        var mark = CreatureProbe.Begin();
        // Snapshot (P1a): zu Tickbeginn vorausberechnete Wahrnehmung. Ohne Snapshot (Förmling, im Tick
        // aufgeweckt) wird live wahrgenommen wie im seriellen Pfad.
        var p = c.HasSnapshot ? c.Snapshot : Perceive(world, c, tod);
        c.HasSnapshot = false;
        CreatureProbe.End(CreaturePart.Perceive, mark);
        var villager = c as Dorf.Foermling;
        if (villager != null) PerceiveVillage(world, villager, ref p);
        // Annäherung vor UpdateMemory bestimmen: dort steht LastThreat schon auf die aktuelle Räuberstelle (ADR 0024, Punkt 3)
        if (p.Threat != null) p.ThreatApproaching = ThreatApproaching(world, c, p);
        else c.AlertUntilTick = 0; // Räuber außer Wahrnehmung: die Wachsamkeits-Periode ist vorbei
        mark = CreatureProbe.Begin();
        UpdateMemory(world, c, ref p);
        CreatureProbe.End(CreaturePart.MemoryUpdate, mark);
        if (c.Hunger >= ForageStart) c.Foraging = true;
        else if (c.Hunger <= ForageStop) c.Foraging = false;
        var best = ActionKind.Wander;
        float bestScore = float.MinValue;
        bool logIt = villager != null && world.Log.On(LogTopic.Entscheidung);
        mark = CreatureProbe.Begin();
        foreach (var a in Actions)
        {
            // abgelaufene Wachsamkeit wird nicht mehr gewählt (ADR 0024, Punkt 3)
            if (a == ActionKind.Alert && c.AlertUntilTick > 0 && c.AlertUntilTick <= world.Tick) continue;
            CreatureProbe.Count(CreatureCounter.ScoreCalls);
            float score = Evaluator.Score(c, a, p);
            if (logIt) _scores[(int)a] = score;
            if (score > bestScore) { bestScore = score; best = a; }
        }
        CreatureProbe.End(CreaturePart.ScoreLoop, mark);
        if (logIt && best != c.Action) LogDecision(world, villager!, best, p);
        bool wasFlee = c.Action == ActionKind.Flee;
        bool wasAlert = c.Action == ActionKind.Alert;
        Hunters?.Decided(c, best, p.Prey != null);
        HuntWatch?.Decided(world, c, best, p);
        Thirst?.Decided(c, p.WaterField >= 0);
        c.Action = best;
        c.TargetCreature = null;
        c.TargetField = -1;
        c.Chasing = false;
        if (villager != null)
        {
            ChooseSpot(world, villager, best, p);
            if (villager.Leading != null && best is ActionKind.Sleep or ActionKind.Flee) LetGo(world, villager, best == ActionKind.Flee ? "er flieht" : "er schläft ein");
        }
        switch (best)
        {
            case ActionKind.Flee:
                c.TargetCreature = p.Threat;
                if (p.Threat == null) c.TargetField = p.ThreatMemoryField ?? -1; // aus dem Blick: weg von der letzten Stelle
                c.FleeExtraStepsLeft = p.Threat == null ? FleeExtraSteps : -1;
                if (!wasFlee)
                {
                    c.FleeDuckLogged = c.FleeCornerLogged = false;
                    if (world.Log.On(LogTopic.Tiere))
                    {
                        string reason = p.Threat != null ? "wahrgenommen" : p.ThreatScentField >= 0 ? "gerochen" : "erinnert";
                        int dist = p.Threat != null ? p.ThreatDistance : p.ThreatMemoryDistance;
                        world.Log.Write(world, LogTopic.Tiere, $"{c.Species.Name} #{c.Id} flieht ({reason}, Abstand {dist})");
                    }
                }
                break;
            case ActionKind.Alert:
                c.TargetCreature = p.Threat;
                if (!wasAlert) // Timer nur beim Betreten, damit die Wachsamkeit sich nicht immer wieder verlängert
                {
                    c.AlertUntilTick = world.Tick + (long)(AlertMaxHours / 24f * world.Calendar.TicksPerDay);
                    if (world.Log.On(LogTopic.Tiere))
                        world.Log.Write(world, LogTopic.Tiere, $"{c.Species.Name} #{c.Id} ist wachsam (Abstand {p.ThreatDistance})");
                }
                break;
            case ActionKind.Hunt:
                c.TargetCreature = p.Prey;
                // aus dem Blick: dorthin, wo sie hinlief; sonst zum besten gemerkten Jagdort
                if (p.Prey == null) c.TargetField = p.PreyMemoryField ?? BestPlace(world, c, PlaceKind.Hunt);
                // frische Spur: rennen; Witterung und gemerkter Jagdort: gehen
                c.Chasing = p.Prey == null && p.PreyMemoryField != null && !c.LastPrey.Smelled;
                break;
            case ActionKind.Mate: c.TargetCreature = p.Mate; break;
            case ActionKind.Catch when villager!.Leading == null: c.TargetCreature = p.Livestock; break;
            case ActionKind.Eat:
                // Förmlinge essen lieber frisch vom Strauch nebenan und schonen so das Lager
                bool bushNear = p.FoodField >= 0 && world.Terrain.CoordOf(p.FoodField).DistanceTo(world.Terrain.CoordOf(c.Field)) <= 3;
                c.TargetField = p.CarcassField >= 0 ? p.CarcassField : p.IsVillager && p.StackFoodField >= 0 && !bushNear ? p.StackFoodField : p.FoodField;
                if (c.TargetField < 0) c.TargetField = p.CarrionScentField; // Aas gerochen: dorthin (Phase 4)
                if (c.TargetField < 0) c.TargetField = BestPlace(world, c, PlaceKind.Food); // nichts in Sicht: zum besten gemerkten Futterort
                break;
            case ActionKind.Gather: c.TargetField = p.AngleSpot >= 0 ? p.AngleField : p.FoodField; break;
            case ActionKind.Haul: c.TargetField = villager!.CarriedAmount > 0f ? p.StorageField : p.LooseStackField; break;
            case ActionKind.Walk: c.TargetField = villager!.MoveOrder; break;
            case ActionKind.Fish:
                c.TargetField = p.BoatFishField;
                villager!.FishDock = villager.Boat?.Dock ?? p.BoatDock;
                break;
            case ActionKind.Work:
                if (villager!.WorkPlot != p.WorkField || villager.WorkPlan != p.WorkPlan || villager.WorkBoat != p.WorkBoat || villager.WorkGoal != p.WorkGoal || villager.WorkForm != p.WorkForm) { villager.WorkProgress = 0f; villager.WorkSource = -1; }
                villager.WorkPlan = p.WorkPlan;
                villager.WorkBoat = p.WorkBoat;
                villager.WorkGoal = p.WorkGoal;
                villager.WorkForm = p.WorkForm;
                villager.WorkPlot = c.TargetField = p.WorkField;
                break;
            case ActionKind.Drink: c.TargetField = p.WaterField >= 0 ? p.WaterField : villager != null && PreferVessels(world, villager, p) ? p.VesselWaterField : c.KnownWater; break;
            case ActionKind.Potter:
                if (villager!.PotteryStep != p.PotteryStep) villager.PotteryProgress = 0f;
                (villager.PotteryStep, villager.PotteryField, villager.PotteryWater) = (p.PotteryStep, p.PotteryField, p.PotteryWater);
                break;
            case ActionKind.Warm:
                c.TargetField = p.FireField >= 0 ? p.FireField : villager!.KnownFire;
                villager!.WarmBecauseCold = Evaluator is UtilityEvaluator u && u.WarmForCold(p);
                break;
            // fremdes Revier gerochen: abdrehen, außer auf Nahrungssuche (ADR 0022)
            case ActionKind.Wander when villager == null && p.ForeignMarkField >= 0 && !c.Foraging: c.TargetField = p.ForeignMarkField; break;
        }
    }

    // ---------- Handeln ----------

    private void Act(World world, Creature c, float dt)
    {
        if (c is Dorf.Foermling f && ActVillager(world, f, dt)) return;
        var s = c.Species;
        var eco = world.Ecology;
        switch (c.Action)
        {
            case ActionKind.Sleep:
                if (s.Flies && OverWater(world, c)) { FlyToLand(world, c); break; } // über Wasser schläft kein Flieger
                if (c is Dorf.Foermling sleeper && GoToBed(world, sleeper)) break; // erst zum Bett (ADR 0026)
                if (c is Dorf.Foermling dreamer) EnjoyBed(world, dreamer, dt);
                float rest = 3f * (c is Dorf.Foermling lying ? RestFactor(world, lying) : 1f);
                // ausgeschlafen: einmal neu entscheiden; danach döst es (ADR 0022) und entscheidet im üblichen Takt
                if (c.Tiredness > 0f && (c.Tiredness = Math.Max(0f, c.Tiredness - rest * dt)) <= 0f) c.DecisionCooldown = 0;
                break;

            case ActionKind.Drink:
                if (CanDrinkAt(world, c.Field))
                {
                    c.Thirst = Math.Max(0f, c.Thirst - 6f * dt);
                    if (c.Thirst <= 0.02f) c.DecisionCooldown = 0;
                }
                else if (c is Dorf.Foermling sip && DrinkFromVessels(world, sip, dt)) { }
                else if (c is Dorf.Foermling && c.TargetField == c.Field && world.Village.Storage[c.Field]) c.TargetField = -1; // dort ist nichts mehr (Schalen leer)
                else if (c.TargetField >= 0) { c.Heading = -1; Step(world, c, c.TargetField, false); }
                else if (c is not Dorf.Foermling asking || !GoHomeToAsk(world, asking)) SeekWater(world, c);
                break;

            case ActionKind.Eat:
                if (s.Diet.Hunts && world.Creatures.Carcasses.Food[c.Field] >= Carcasses.Scraps) EatCarcass(world, c, dt);
                else if (FoodOn(world, s, c.Field) > MinFoodFor(c))
                {
                    var grazeMark = CreatureProbe.Begin();
                    Graze(world, c, dt);
                    CreatureProbe.End(CreaturePart.Graze, grazeMark);
                    CreatureProbe.Count(CreatureCounter.GrazeCalls);
                }
                else if (c.TargetField >= 0 && c.TargetField != c.Field) { c.Heading = -1; Step(world, c, c.TargetField, false); }
                else Forage(world, c);
                break;

            case ActionKind.Flee:
                if (c.StepCooldown > 0) break; // vor jedem Schritt prüfen, nicht in jedem Tick
                if (c.TargetCreature is { } threat && PerceivesCreature(world, c, threat, world.TimeOfDay))
                {
                    c.FleeExtraStepsLeft = -1;
                    c.FleeDuckLogged = false;
                    FleeStep(world, c, threat.Field, FleeRunsAt(world, c, threat));
                }
                else
                {
                    if (c.TargetCreature != null) { LostTarget(world, c, asPrey: false); c.FleeExtraStepsLeft = FleeExtraSteps; }
                    if (c.TargetField < 0) { c.DecisionCooldown = 0; break; }
                    // in Deckung stehen bleiben und ducken, solange der gesehene Räuber nicht wahrgenommen wird;
                    // gerochene Gefahr weicht das Tier aus – Deckung verhilft nicht gegen die Nase
                    if (!c.LastThreat.Smelled && Cover(world, c.Field) >= HideCover)
                    {
                        if (!c.FleeDuckLogged)
                        {
                            c.FleeDuckLogged = true;
                            if (world.Log.On(LogTopic.Tiere))
                                world.Log.Write(world, LogTopic.Tiere, $"{c.Species.Name} #{c.Id} duckt sich in Deckung bei Feld {c.Field}");
                        }
                        break;
                    }
                    if (c.FleeExtraStepsLeft > 0)
                    {
                        FleeStep(world, c, c.TargetField, false); // gerochen oder erinnert: ausweichen, nicht rennen
                        if (--c.FleeExtraStepsLeft == 0)
                        {
                            c.LastThreat = default; // weit genug weg; die kurze Erinnerung ist erledigt
                            c.TargetField = -1;
                            c.DecisionCooldown = 0;
                        }
                    }
                    else c.DecisionCooldown = 0;
                }
                break;

            case ActionKind.Alert:
                // Wachsam stehen bleiben (ADR 0024, Punkt 3): Blick zum Räuber, kein Fressen, kein Rennen
                if (c.TargetCreature is { } watch)
                {
                    var (x0, y0) = HexCoord.FromOffset(c.Field % _width, c.Field / _width).Center();
                    var (x1, y1) = HexCoord.FromOffset(watch.Field % _width, watch.Field / _width).Center();
                    c.Facing = MathF.Atan2(y1 - y0, x1 - x0);
                }
                if (world.Tick >= c.AlertUntilTick) c.DecisionCooldown = 0; // nach AlertMaxHours zurück zur Tätigkeit
                break;

            case ActionKind.Hunt: ActHunt(world, c); break;

            case ActionKind.Mate: ActMate(world, c); break;

            case ActionKind.Wander when c.TargetField >= 0:
                if (c.TargetField == c.Field) Wander(world, c); else StepAway(world, c, c.TargetField, false);
                break;

            default:
                Wander(world, c);
                break;
        }
    }

    /// <summary>
    /// Ziel aus den Augen verloren (ADR 0024, Grundregel 1): Was nicht mehr wahrgenommen wird, ist für das Tier nicht
    /// mehr da. Es merkt sich die vermutete Stelle (ein Feld weiter in der letzten Laufrichtung) und macht dort weiter;
    /// ein totes oder verschwundenes Ziel merkt es erst dort („verliert die Spur“).
    /// </summary>
    private void LostTarget(World world, Creature c, bool asPrey)
    {
        c.TargetCreature = null;
        if (asPrey)
        {
            if (!c.LastPrey.Valid)
            {
                c.TargetField = -1; c.Chasing = false; c.DecisionCooldown = 0;
                return;
            }
            int guess = Predict(world, c.LastPrey);
            if (guess == c.Field)
            {
                c.LastPrey = default; // an der vermuteten Stelle angekommen, nichts da: Spur verloren
                if (world.Log.On(LogTopic.Tiere)) world.Log.Write(world, LogTopic.Tiere, $"{c.Species.Name} #{c.Id} verliert die Spur bei Feld {guess}");
                c.TargetField = -1; c.Chasing = false; c.DecisionCooldown = 0;
                return;
            }
            c.TargetField = guess;
            c.Chasing = !c.LastPrey.Smelled; // frische Spur: rennen; Witterung: gehen
            return;
        }
        if (!c.LastThreat.Valid) { c.TargetField = -1; return; }
        int away = Predict(world, c.LastThreat);
        // Steht die vermutete Stelle auf dem eigenen Feld, weicht es weiter von der zuletzt gesehenen Stelle aus
        c.TargetField = away == c.Field ? c.LastThreat.Field : away;
    }
}
