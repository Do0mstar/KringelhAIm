using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Dorf;

/// <summary>Ein Eintrag der Chronik: wann und was.</summary>
public sealed record ChronicleEntry(long Tick, string Text);

/// <summary>Ein verlassenes Lager. <see cref="Deep"/>: Zuletzt stand das Wasser zu hoch, um etwas herauszuholen.</summary>
public sealed class LeftCamp
{
    public required int Field { get; init; }
    public bool Deep { get; internal set; }
    internal long SeenTick;
}

/// <summary>
/// Das Heimatdorf: seine Förmlinge, die Spielfigur, Lager, bekanntes Gebiet und Chronik.
/// Vor der Ankunft ist es leer; dann gilt die ganze Welt als bekannt (Beobachter).
/// </summary>
public sealed class VillageState
{
    public VillageState(int fieldCount)
    {
        Known = new bool[fieldCount];
        Storage = new bool[fieldCount];
    }

    public bool HasArrived { get; internal set; }
    public Foermling? Player { get; internal set; }
    public List<Foermling> Members { get; } = new();
    /// <summary>Begegnungen zwischen Förmlingen (ADR 0029).</summary>
    public SocialState Social { get; } = new();

    /// <summary>Bekanntes Gebiet: Felder, die die Spielfigur schon gesehen hat.</summary>
    public bool[] Known { get; }
    public int KnownVersion { get; private set; }
    /// <summary>So weit sieht die Spielfigur (in Feldern).</summary>
    public int SightRadius { get; set; } = 7;

    /// <summary>Lager: Felder, die der Architekt zum Ablegen von Stapeln bestimmt hat.</summary>
    public bool[] Storage { get; }
    public List<int> StorageFields { get; } = new();
    public int StorageVersion { get; private set; }
    /// <summary>Verlassene Lager (überflutet), in denen noch etwas liegt: Das ganze Dorf weiß davon und holt es nach.</summary>
    public List<LeftCamp> LeftCamps { get; } = new();
    /// <summary>Lager, das nur aus Not an seinem Platz ist: Kennen sie später eine Feuerstelle, zieht es dorthin. -1 = keins.</summary>
    public int MakeshiftCamp { get; internal set; } = -1;
    /// <summary>Essbares im Lager (in Einheiten), zuletzt gezählt.</summary>
    public float StorageFood { get; internal set; }

    public List<ChronicleEntry> Chronicle { get; } = new();

    /// <summary>Äcker je Feld.</summary>
    public Dictionary<int, FarmPlot> Farms { get; } = new();
    public int FarmVersion { get; internal set; }

    public const int MaxUrgency = 3;

    /// <summary>Legt einen Acker als Bauplan an. Nur im bekannten Gebiet, auf Land, nicht auf Lager oder Haus.</summary>
    public FarmPlot? PlanFarm(World world, int field, string crop, int urgency = 2)
    {
        var t = world.Terrain;
        if (field < 0 || t.Layers[field] <= TerrainGrid.WaterLayer || !IsKnown(field) || Storage[field] || Farms.ContainsKey(field)) return null;
        if (world.Building.IsBlocked(t, field) || world.Ecology.Plant(crop) == null) return null;
        var plot = new FarmPlot(field, crop, Math.Clamp(urgency, 1, MaxUrgency));
        Farms[field] = plot;
        FarmVersion++;
        if (world.Log.On(LogTopic.Acker)) world.Log.Write(world, LogTopic.Acker, $"Acker {field} geplant ({crop}, Dringlichkeit {plot.Urgency})");
        return plot;
    }

    public bool RemoveFarm(int field)
    {
        if (!Farms.Remove(field)) return false;
        FarmVersion++;
        return true;
    }

    /// <summary>Dringlichkeit eines Ackers eine Stufe höher, nach der höchsten wieder die niedrigste.</summary>
    public void CycleUrgency(int field)
    {
        if (!Farms.TryGetValue(field, out var p)) return;
        p.Urgency = p.Urgency % MaxUrgency + 1;
        FarmVersion++;
    }

    /// <summary>Boote des Dorfs (ADR 0015), geplant und fertig.</summary>
    public List<Boat> Boats { get; } = new();
    public int BoatVersion { get; internal set; }
    private int _nextBoatId = 1;

    public Boat? BoatAt(int dock) => Boats.Find(b => b.Dock == dock);
    public Boat? BoatById(int id) => Boats.Find(b => b.Id == id);

    /// <summary>Plant ein Boot auf einem Uferfeld. Nur im bekannten Gebiet, nicht auf Lager, Acker oder Haus.</summary>
    public Boat? PlanBoat(World world, int field, int urgency = 2)
    {
        var t = world.Terrain;
        if (!Boat.IsShore(world, field) || !IsKnown(field) || Storage[field] || Farms.ContainsKey(field) || BoatAt(field) != null) return null;
        if (world.Building.IsBlocked(t, field)) return null;
        var wood = Bauen.MaterialCatalog.Get("holz") ?? throw new InvalidDataException("Material Holz fehlt.");
        var boat = new Boat(_nextBoatId++, field, Math.Clamp(urgency, 1, MaxUrgency), wood);
        Boats.Add(boat);
        BoatVersion++;
        if (world.Log.On(LogTopic.Bau)) world.Log.Write(world, LogTopic.Bau, $"Boot {boat.Id} am Ufer {field} geplant (Dringlichkeit {boat.Urgency})");
        return boat;
    }

    /// <summary>Nimmt einen Bootsplan zurück; ein fertiges Boot, in dem niemand sitzt, wird abgebaut.</summary>
    public bool RemoveBoat(World world, int dock)
    {
        var b = BoatAt(dock);
        if (b == null || b.UserId >= 0) return false;
        Boats.Remove(b);
        // Holz bleibt liegen
        float wood = b.Stage == BoatStage.Built ? b.Cost : b.Delivered;
        if (wood >= 1f) world.Stacks.Put(dock, GoodsCatalog.Get("holz"), MathF.Floor(wood));
        BoatVersion++;
        return true;
    }

    /// <summary>Dringlichkeit eines Bootsplans eine Stufe höher, nach der höchsten wieder die niedrigste.</summary>
    public void CycleBoatUrgency(int dock)
    {
        if (BoatAt(dock) is not { } b) return;
        b.Urgency = b.Urgency % MaxUrgency + 1;
        BoatVersion++;
    }

    /// <summary>Sammelziele (Meilenstein 1): Güter, von denen eine Menge im Lager liegen soll.</summary>
    /// <summary>Schalen und Töpfe des Dorfs (Töpfern), in der Reihenfolge, in der sie geformt wurden.</summary>
    public List<Vessel> Vessels { get; } = new();
    /// <summary>Steigt, wenn sich an den Gefäßen etwas ändert, das man sieht.</summary>
    public int VesselVersion { get; internal set; }
    internal int NextVesselId = 1;
    /// <summary>So viele Schlucke haben Förmlinge aus Gefäßen getrunken.</summary>
    public float VesselSips { get; internal set; }
    /// <summary>Wann zuletzt einer gesagt hat, was zum Töpfern fehlt (Tick).</summary>
    internal long PotteryNoteTick = long.MinValue / 2;

    public List<GatherGoal> GatherGoals { get; } = new();
    public int GatherGoalVersion { get; internal set; }
    private int _nextGoalId = 1;

    public GatherGoal? GatherGoalById(int id) => GatherGoals.Find(s => s.Id == id);

    /// <summary>
    /// Legt fest, wie viel von einem Gut im Lager liegen soll; 0 nimmt das Sammelziel zurück. Nur Güter, die man in der
    /// Natur sammeln kann (<see cref="Good.Source"/>).
    /// </summary>
    public GatherGoal? SetGatherGoal(World world, string goodId, float target, int urgency = 2)
    {
        var good = GoodsCatalog.Get(goodId);
        if (good.Source == null) return null;
        var s = GatherGoals.Find(x => x.Good == good);
        if (target <= 0f)
        {
            if (s != null) { GatherGoals.Remove(s); GatherGoalVersion++; }
            return null;
        }
        if (s == null) GatherGoals.Add(s = new GatherGoal(_nextGoalId++, good, target, Math.Clamp(urgency, 1, MaxUrgency)));
        s.Target = target;
        s.Urgency = Math.Clamp(urgency, 1, MaxUrgency);
        GatherGoalVersion++;
        if (world.Log.On(LogTopic.Dorf)) world.Log.Write(world, LogTopic.Dorf, $"Sammelziel {good.Name}: {target:0} ins Lager (Dringlichkeit {s.Urgency})");
        return s;
    }

    public bool IsKnown(int field) => !HasArrived || Known[field];

    public void Record(long tick, string text)
    {
        Chronicle.Add(new ChronicleEntry(tick, text));
        if (Chronicle.Count > 500) Chronicle.RemoveAt(0);
    }

    /// <summary>Deckt alle Felder bis <paramref name="radius"/> um ein Feld auf.</summary>
    public void Reveal(TerrainGrid t, int field, int radius)
    {
        var origin = t.CoordOf(field);
        bool changed = false;
        foreach (var (offset, _) in HexCoord.SpiralOffsets(radius))
        {
            var (col, row) = (origin + offset).ToOffset();
            if (!t.InBounds(col, row)) continue;
            int j = row * t.Width + col;
            if (!Known[j]) { Known[j] = true; changed = true; }
        }
        if (changed) KnownVersion++;
    }

    /// <summary>Macht ein Feld zum Lager oder hebt das auf. Nur im bekannten Gebiet und auf Land.</summary>
    public bool SetStorage(TerrainGrid t, int field, bool on)
    {
        if (field < 0 || t.Layers[field] <= TerrainGrid.WaterLayer || !IsKnown(field) || Storage[field] == on || (on && Farms.ContainsKey(field))) return false;
        Storage[field] = on;
        if (on) StorageFields.Add(field); else StorageFields.Remove(field);
        StorageVersion++;
        return true;
    }

    /// <summary>Nächstes Lagerfeld, oder -1.</summary>
    public int NearestStorage(TerrainGrid t, int field)
    {
        int best = -1, bestD = int.MaxValue;
        var from = t.CoordOf(field);
        foreach (int s in StorageFields)
        {
            int d = from.DistanceTo(t.CoordOf(s));
            if (d < bestD) { bestD = d; best = s; }
        }
        return best;
    }
}
