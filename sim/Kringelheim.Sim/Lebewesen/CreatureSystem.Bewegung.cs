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
        if (to < 0 || t.Layers[to] <= TerrainGrid.WaterLayer) return false;
        var b = world.Building;
        bool villager = c is Dorf.Foermling;
        if (!villager && b.IsBlocked(t, to)) return false; // Tiere: um Häuser herum
        if (b.Sites.Count > 0)
            for (int d = 0; d < 6; d++)
            {
                if (t.NeighborIndices[from * 6 + d] != to) continue;
                byte cross = b.Crossing(from, d);
                // Wände versperren; Förmlinge gehen durch Türen, Tiere nicht
                if (cross != 0 && !(villager && (cross & Bauen.BuildingState.DoorBit) != 0)) return false;
                break;
            }
        if (!c.Species.Swims && world.Ecology.WaterDepth[to] > WadeDepth) return false;
        if (Math.Abs(t.Layers[to] - t.Layers[from]) > MaxClimb) return false;
        return InRange(c, t.Elevation(to));
    }

    private static bool InRange(Creature c, float e) => e >= c.Species.Elevation[0] - 0.1f && e <= c.Species.Elevation[1] + 0.1f;

    /// <summary>Steht ein Tier über Wasser (See, Meer oder tiefes Wasser), auf dem es nicht landen kann?</summary>
    internal bool OverWater(World world, Creature c) =>
        !c.Species.Swims && (world.Terrain.Layers[c.Field] <= TerrainGrid.WaterLayer || world.Ecology.WaterDepth[c.Field] > WadeDepth);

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
        if (c is Dorf.Foermling f) { StepOnPath(world, f, target, run); return; } // Förmlinge planen ihren Weg
        if (c.StepCooldown > 0) return;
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
        if (c is not Dorf.Foermling) run &= c.Tiredness < Exhausted; // erschöpft: nur noch gehen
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
