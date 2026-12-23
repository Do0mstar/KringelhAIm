using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>Bauräume aus Formen (ADR 0023/0025), je Feld höchstens einer.</summary>
public sealed partial class BuildingState
{
    /// <summary>Alle Feuer (M1 Schritt 4); das <see cref="FireSystem"/> hält die Liste aktuell. Förmlinge sehen sie nur über ihre Wahrnehmung.</summary>
    public IReadOnlyList<Fire> Fires => FireList;
    internal readonly List<Fire> FireList = new();

    private readonly Dictionary<int, FormPlot> _formPlots = new();
    private int _nextFormPlotId = 1;

    /// <summary>Alle Bauräume, nach Anlage geordnet (gleiche Reihenfolge in jedem Lauf).</summary>
    public IReadOnlyCollection<FormPlot> FormPlots => _formPlots.Values;
    /// <summary>Steigt, wenn ein Bauraum dazukommt oder wegfällt (Formen zählen ihre eigene Version).</summary>
    public int FormPlotVersion { get; private set; }

    public FormPlot? FormPlotAt(int field) => _formPlots.GetValueOrDefault(field);

    public FormPlot? FormPlotById(int id) => _formPlots.Values.FirstOrDefault(p => p.Id == id);

    /// <summary>Fertige Gebäude eines Typs, etwa alle Feuerstellen.</summary>
    public IEnumerable<FormPlot> Completed(string typeId) => _formPlots.Values.Where(p => p.Type?.Id == typeId && p.Complete);

    /// <summary>Taugt das Feld für einen Bauraum? Bekanntes, trockenes Land ohne Lager, Acker, Boot oder Haus.</summary>
    public bool CanPlanForms(World world, int field)
    {
        var t = world.Terrain;
        if (field < 0 || field >= t.FieldCount || t.Layers[field] <= TerrainGrid.WaterLayer) return false;
        return world.Ecology.WaterDepth[field] <= DryDepth && IsFree(world, field);
    }

    /// <summary>Bekannt und noch von nichts anderem belegt.</summary>
    private bool IsFree(World world, int field)
    {
        var t = world.Terrain;
        var v = world.Village;
        if (!v.IsKnown(field)) return false;
        if (v.Storage[field] || v.Farms.ContainsKey(field) || v.BoatAt(field) != null || _formPlots.ContainsKey(field) || _craftAt.ContainsKey(field)) return false;
        return !IsBlocked(t, field) && !Occupied[field];
    }

    /// <summary>Legt auf einem Feld einen Bauraum an oder gibt den vorhandenen zurück; null, wenn das Feld nicht taugt.</summary>
    public FormPlot? PlanForms(World world, int field, BuildingType? type = null)
    {
        if (_formPlots.TryGetValue(field, out var plot)) return plot;
        if (!CanPlanForms(world, field)) return null;
        plot = new FormPlot(_nextFormPlotId++, field, world.Terrain.Layers[field], type);
        _formPlots[field] = plot;
        FormPlotVersion++;
        if (world.Log.On(LogTopic.Bau)) world.Log.Write(world, LogTopic.Bau, $"Bauraum {plot.Id} ({plot.Name}) auf Feld {field} angelegt");
        return plot;
    }

    /// <summary>Nimmt einen Block zurück; schon herangetragenes oder verbautes Material bleibt als Stapel am Bauraum liegen.</summary>
    public bool RemoveForm(World world, FormPlot plot, int shapeId)
    {
        var s = plot.Shapes.FirstOrDefault(x => x.Id == shapeId);
        if (s == null || !plot.Remove(shapeId)) return false;
        Refund(world, plot, s);
        return true;
    }

    /// <summary>Nimmt einen Bauraum samt seinen Blöcken zurück; Material bleibt als Stapel liegen.</summary>
    public bool RemoveFormPlot(World world, int field)
    {
        if (!_formPlots.TryGetValue(field, out var plot)) return false;
        foreach (var s in plot.Shapes) Refund(world, plot, s);
        _formPlots.Remove(field);
        FormPlotVersion++;
        return true;
    }

    /// <summary>Ein Block ist fertig gebaut; mit dem letzten gilt der Bauraum als Gebäude seines Typs (Chronik).</summary>
    public void CompleteForm(World world, FormPlot plot, FormBlock block)
    {
        plot.MarkBuilt(block);
        if (!plot.Complete || plot.CompletedTick >= 0) return;
        plot.CompletedTick = world.Tick;
        world.Village.Record(world.Tick, $"{plot.Name} ist fertig gebaut.");
        if (world.Log.On(LogTopic.Bau)) world.Log.Write(world, LogTopic.Bau, $"Bauraum {plot.Id} gilt jetzt als {plot.Name}");
    }

    private static void Refund(World world, FormPlot plot, FormBlock s)
    {
        float amount = MathF.Max(0f, (s.Built ? s.Cost : s.Delivered) - s.Spent);
        if (amount > 0.01f) world.Stacks.Put(plot.Field, GoodsCatalog.Get(s.Material.Good), amount);
    }
}
