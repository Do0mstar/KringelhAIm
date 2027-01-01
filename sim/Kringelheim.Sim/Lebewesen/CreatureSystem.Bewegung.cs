using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Lebewesen;

/// <summary>
/// Bewegung: betretbare Felder, Schritte, Flucht, Umherstreifen, Futter- und Wassersuche.
/// </summary>
public sealed partial class CreatureSystem
{
    // ---------- Bewegung ----------

    internal bool CanEnter(World world, Creature c, int from, int to)
    {
        // Im Boot: nur befahrbares Wasser und zurück an den Liegeplatz (ADR 0015)
        if (c is Dorf.Foermling { Boat: { } boat }) return to >= 0 && (to == boat.Dock || Dorf.Boat.IsWater(world, to));
        var t = world.Terrain;
        if (c.Species.Flies) // Fliegen (ADR 0022): über Wasser, Steilstufen und Wände; nur der Höhenbereich zählt. Auf Häusern landet es nicht
            return to >= 0 && !world.Building.IsBlocked(t, to) && (t.Layers[to] <= TerrainGrid.WaterLayer || InRange(c, t.Elevation(to)));
        if (to < 0) return false;
        var b = world.Building;
        bool villager = c is Dorf.Foermling;
        if (villager && b.DeckBetween(from, to) != null) return true; // Steg oder Brücke (ADR 0027)
        // Der Steg unter ihm ist weg: Er schwimmt ans Ufer
        bool swimsOut = villager && OverWater(world, c, from) && b.DeckOn(from) == null;
        if (swimsOut && OverWater(world, c, to)) return true;
        if (t.Layers[to] <= TerrainGrid.WaterLayer) return false;
        bool walledIn = b.WalledIn(from); // Eingemauert: wer hinaus will, darf auch durch eine Feldmitte-Wand
        if (!villager && ((b.IsBlocked(t, to) && !walledIn) || b.FenceBlocks(from, to))) return false; // Tiere: um Häuser und Zäune herum
        if (b.Sites.Count > 0)
            for (int d = 0; d < 6; d++)
            {
                if (t.NeighborIndices[from * 6 + d] != to) continue;
                byte cross = b.Crossing(from, d);
                // Wände versperren; Förmlinge gehen durch Türen, Tiere nicht. Wer eingemauert ist, klettert hinaus — auch Tiere
                if (cross != 0 && !(walledIn || (villager && (cross & Bauen.BuildingState.DoorBit) != 0))) return false;
                break;
            }
        if (!c.Species.Swims && world.Ecology.WaterDepth[to] > WadeDepth) return false;
        if (Math.Abs(t.Layers[to] - t.Layers[from]) > MaxClimb) return false;
        return InRange(c, t.Elevation(to));
    }

    private static bool InRange(Creature c, float e) => e >= c.Species.Elevation[0] - 0.1f && e <= c.Species.Elevation[1] + 0.1f;

    /// <summary>Steht ein Tier über Wasser (See, Meer oder tiefes Wasser), auf dem es nicht landen kann?</summary>
    internal bool OverWater(World world, Creature c) => OverWater(world, c, c.Field);

    private bool OverWater(World world, Creature c, int field) =>
        !c.Species.Swims && (world.Terrain.Layers[field] <= TerrainGrid.WaterLayer || world.Ecology.WaterDepth[field] > WadeDepth);

    /// <summary>Ein Flieger über Wasser fliegt zum nächsten Landfeld, bevor er schläft (ADR 0022).</summary>
    private void FlyToLand(World world, Creature c)
    {
        var t = world.Terrain;
        var here = t.CoordOf(c.Field);
        foreach (var h in here.Spiral(40)) // von innen nach außen: das erste Landfeld ist das nächste
        {
            if (!t.InBounds(h)) continue;
            var (col, row) = h.ToOffset();
            int j = row * t.Width + col;
            if (t.Layers[j] > TerrainGrid.WaterLayer && world.Ecology.WaterDepth[j] <= WadeDepth) { Step(world, c, j, false); return; }
        }
    }

    private void Step(World world, Creature c, int target, bool run)
    {
        var mark = CreatureProbe.Begin();
        if (c is Dorf.Foermling f) { StepOnPath(world, f, target, run); CreatureProbe.End(CreaturePart.Step, mark); return; } // Förmlinge planen ihren Weg
        if (c.StepCooldown > 0) { CreatureProbe.End(CreaturePart.Step, mark); return; }
        var t = world.Terrain;
        var goal = t.CoordOf(target);
        int best = -1, bestDist = int.MaxValue;
        int start = _rng.Range(0, 6);
        for (int k = 0; k < 6; k++)
        {
            int d = (start + k) % 6;
            int j = t.NeighborIndices[c.Field * 6 + d];
            if (!CanEnter(world, c, c.Field, j)) continue;
            int dist = t.CoordOf(j).DistanceTo(goal);
            if (dist < bestDist) { bestDist = dist; best = j; }
        }
        if (best >= 0 && bestDist <= t.CoordOf(c.Field).DistanceTo(goal)) MoveTo(c, best, run);
        else Wander(world, c); // Hindernis: seitlich ausweichen
        CreatureProbe.End(CreaturePart.Step, mark);
    }

    /// <param name="run">rennen (Räuber gesehen oder eben aus dem Blick) oder gehen (nur gerochen: ausweichen)</param>
    private void StepAway(World world, Creature c, int danger, bool run = true)
    {
        if (c.StepCooldown > 0) return;
        var t = world.Terrain;
        var threat = t.CoordOf(danger);
        int best = -1, bestDist = -1;
        for (int d = 0; d < 6; d++)
        {
            int j = t.NeighborIndices[c.Field * 6 + d];
            if (!CanEnter(world, c, c.Field, j)) continue;
            int dist = t.CoordOf(j).DistanceTo(threat);
            if (dist > bestDist) { bestDist = dist; best = j; }
        }
        if (best >= 0) MoveTo(c, best, run);
    }

    // ---------- Flucht mit Deckung, Ausgang und Ausdauer (Phase 6, ADR 0024) ----------

    /// <summary>Ab dieser Deckung gilt ein Feld als Versteck (ADR 0024).</summary>
    public float HideCover { get; set; } = 0.5f;
    /// <summary>So viele Schritte geht ein Tier noch weiter, nachdem es den Räuber aus den Augen verloren hat.</summary>
    public int FleeExtraSteps { get; set; } = 2;
    /// <summary>So viele Felder Abstand ist Deckung beim Fluchtschritt wert (ADR 0024).</summary>
    public float CoverBonus { get; set; } = 1.5f;

    private float RunShare => (Evaluator as UtilityEvaluator)?.FleeRunShare ?? 0.5f;

    /// <summary>
    /// Rennt ein Fliehender? Nur solange der Räuber in Wahrnehmung ist und nah genug (Anteil der Wahrnehmungsweite) ist
    /// oder näher kommt; ein gerochene oder erinnerter Räuber kostet kein Rennen (ADR 0024). Erschöpfung bremst in <see cref="MoveTo"/>.
    /// </summary>
    private bool FleeRunsAt(World world, Creature c, Creature threat)
    {
        var t = world.Terrain;
        var here = t.CoordOf(c.Field);
        int dist = here.DistanceTo(t.CoordOf(threat.Field));
        if (dist <= RunShare * UtilityEvaluator.AwareRange(c)) return true;
        if (c.LastThreat.Valid && !c.LastThreat.Smelled)
            return dist < here.DistanceTo(t.CoordOf(c.LastThreat.Field)); // Räuber ist näher gekommen
        return false;
    }

    /// <summary>
    /// Ein Fluchtschritt (ADR 0024): bevorzugt Deckung, solange der Abstand nicht kleiner wird; meidet Sackgassen, solange
    /// ein Nachbar einen Ausgang hat; sonst der größte Abstand (Log „in die Enge getrieben“). Später auch gemiedene
    /// Gefahrenorte und Raubtiermarken (<see cref="FleeStepAllowed"/>).
    /// </summary>
    private void FleeStep(World world, Creature c, int dangerField, bool run)
    {
        if (c.StepCooldown > 0) return;
        var t = world.Terrain;
        var danger = t.CoordOf(dangerField);
        int curDist = t.CoordOf(c.Field).DistanceTo(danger);
        var cover = CoverMap(world);
        int bestExit = -1, bestCornered = -1, bestCorneredDist = -1;
        float bestExitScore = float.MinValue, bestCorneredScore = float.MinValue;
        bool anyExit = false;
        for (int d = 0; d < 6; d++)
        {
            int j = t.NeighborIndices[c.Field * 6 + d];
            if (!CanEnter(world, c, c.Field, j) || !FleeStepAllowed(world, c, j, dangerField)) continue;
            int dist = t.CoordOf(j).DistanceTo(danger);
            float score = dist + (dist >= curDist ? CoverBonus * cover[j] : 0f);
            bool exit = HasExit(world, c, j, danger, cover);
            if (exit)
            {
                anyExit = true;
                if (score > bestExitScore) { bestExitScore = score; bestExit = j; }
            }
            if (dist > bestCorneredDist || (dist == bestCorneredDist && score > bestCorneredScore))
            {
                bestCorneredDist = dist; bestCorneredScore = score; bestCornered = j;
            }
        }
        int best = anyExit ? bestExit : bestCornered;
        if (best >= 0 && !anyExit && !c.FleeCornerLogged)
        {
            c.FleeCornerLogged = true;
            if (world.Log.On(LogTopic.Tiere))
                world.Log.Write(world, LogTopic.Tiere, $"{c.Species.Name} #{c.Id} in die Enge getrieben bei Feld {c.Field}");
        }
        if (best >= 0) MoveTo(c, best, run);
    }

    /// <summary>Darf ein Fliehender auf dieses Nachbarfeld treten? (Gefahrenorte und Raubtiermarken ergänzen das in Punkt 4/5.)</summary>
    private bool FleeStepAllowed(World world, Creature c, int field, int dangerField) => true;

    /// <summary>Hat das Feld <paramref name="field"/> einen Ausgang: einen betretbaren Nachbarn, der nicht näher am Räuber liegt?</summary>
    private bool HasExit(World world, Creature c, int field, Welt.HexCoord danger, float[] cover)
    {
        var t = world.Terrain;
        int dist = t.CoordOf(field).DistanceTo(danger);
        for (int d = 0; d < 6; d++)
        {
            int k = t.NeighborIndices[field * 6 + d];
            if (!CanEnter(world, c, field, k) || !FleeStepAllowed(world, c, k, -1)) continue;
            if (t.CoordOf(k).DistanceTo(danger) >= dist) return true;
        }
        return false;
    }

    private void Wander(World world, Creature c)
    {
        if (c.StepCooldown > 0) return;
        if (_rng.NextDouble() < 0.6) { c.StepCooldown = c.Species.StepTicks; c.LastStepTicks = c.StepCooldown; return; } // verweilen
        int j = world.Terrain.NeighborIndices[c.Field * 6 + _rng.Range(0, 6)];
        if (CanEnter(world, c, c.Field, j)) MoveTo(c, j, false);
    }

    /// <summary>Wie oft (je Schritt) ein suchendes Tier seine Richtung zufällig ändert.</summary>
    public float ForageTurn { get; set; } = 0.15f;

    /// <summary>
    /// Futtersuche ohne Futter in Sicht: zügig in eine Richtung ziehen, nur ab und zu abbiegen. So erreicht ein
    /// hungriges Tier neue Weiden, statt auf der abgefressenen Fläche umherzutappen.
    /// </summary>
    private void Forage(World world, Creature c, float? turnChance = null)
    {
        if (c.StepCooldown > 0) return;
        var nb = world.Terrain.NeighborIndices;
        if (c.Heading < 0 || _rng.NextDouble() < (turnChance ?? ForageTurn)) c.Heading = _rng.Range(0, 6);
        // geradeaus, sonst leicht links oder rechts, sonst eine neue Richtung
        int side = _rng.NextDouble() < 0.5 ? 1 : 5;
        foreach (int turn in stackalloc int[] { 0, side, 6 - side, 2, 4, 3 })
        {
            int d = (c.Heading + turn) % 6;
            int j = nb[c.Field * 6 + d];
            if (!CanEnter(world, c, c.Field, j)) continue;
            c.Heading = d;
            MoveTo(c, j, false);
            return;
        }
        c.Heading = -1;
        c.StepCooldown = c.Species.StepTicks; c.LastStepTicks = c.StepCooldown; // eingeschlossen: warten
    }

    /// <summary>Wie oft (je Schritt) ein Tier auf Wassersuche abbiegt: seltener als bei der Futtersuche, denn Trinkstellen liegen weiter auseinander als Weiden.</summary>
    public float SeekTurn { get; set; } = 0.05f;

    /// <summary>
    /// Wassersuche ohne bekannte Trinkstelle: zügig in eine Richtung ziehen wie bei <see cref="Forage"/>, bei jeder
    /// neuen Richtung talwärts, denn Wasser sammelt sich unten. Die Richtung bleibt auch aus einer trockenen Mulde
    /// hinaus bestehen, sonst käme das Tier dort nicht mehr weg.
    /// </summary>
    private void SeekWater(World world, Creature c)
    {
        if (c.StepCooldown > 0) return;
        if (c.Heading < 0)
        {
            var nb = world.Terrain.NeighborIndices;
            var heights = world.Terrain.Heights;
            float lowest = heights[c.Field];
            for (int d = 0; d < 6; d++)
            {
                int j = nb[c.Field * 6 + d];
                if (j < 0 || heights[j] >= lowest || !CanEnter(world, c, c.Field, j)) continue;
                lowest = heights[j];
                c.Heading = d;
            }
        }
        Forage(world, c, SeekTurn);
    }

    private void MoveTo(Creature c, int field, bool run)
    {
        run &= c.Tiredness < Exhausted; // erschöpft: nur noch gehen (auch Förmlinge, ADR 0024)
        c.Ran = run;
        if (_width > 0)
        {
            var (x0, y0) = HexCoord.FromOffset(c.Field % _width, c.Field / _width).Center();
            var (x1, y1) = HexCoord.FromOffset(field % _width, field / _width).Center();
            c.Facing = MathF.Atan2(y1 - y0, x1 - x0); // Blick in Laufrichtung
        }
        // Duftspur am Boden (Phase 4): das verlassene Feld riecht nach dem Tier
        if (_scent != null && !c.Species.Flies) _scent.EmitGround(c.Field, _scent.ChannelOf(c.Species), ScentSystem.Mass(c.Species) * TrailPerStep);
        c.PreviousField = c.Field;
        c.Field = field;
        c.StepCooldown = run ? Math.Max(1, c.Species.StepTicks / 2) : c.Species.StepTicks;
        c.LastStepTicks = c.StepCooldown;
        c.MoveProgress = 0f;
    }

    private static void AdvanceStep(Creature c)
    {
        if (c.StepCooldown > 0) c.StepCooldown--;
        c.MoveProgress = c.LastStepTicks > 0 ? 1f - (float)c.StepCooldown / c.LastStepTicks : 1f;
        if (c.MoveProgress >= 1f) c.PreviousField = c.Field;
    }
}
