using Kringelheim.Sim.Core;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Bauen;

/// <summary>Bauräume aus Formen (ADR 0023/0025), je Feld höchstens einer.</summary>
public sealed partial class BuildingState
{
    private readonly Dictionary<int, FormPlot> _formPlots = new();
    private int _nextFormPlotId = 1;

    public IReadOnlyCollection<FormPlot> FormPlots => _formPlots.Values;
    /// <summary>Steigt, wenn ein Bauraum dazukommt oder wegfällt (Formen zählen ihre eigene Version).</summary>
    public int FormPlotVersion { get; private set; }

    public FormPlot? FormPlotAt(int field) => _formPlots.GetValueOrDefault(field);

    /// <summary>Taugt das Feld für einen Bauraum? Bekanntes, trockenes Land ohne Lager, Acker, Boot oder Haus.</summary>
    public bool CanPlanForms(World world, int field)
    {
        var t = world.Terrain;
        var v = world.Village;
        if (field < 0 || field >= t.FieldCount || t.Layers[field] <= TerrainGrid.WaterLayer) return false;
        if (world.Ecology.WaterDepth[field] > 0.05f || !v.IsKnown(field)) return false;
        if (v.Storage[field] || v.Farms.ContainsKey(field) || v.BoatAt(field) != null) return false;
        return !IsBlocked(t, field) && !Occupied[field];
    }

    /// <summary>Legt auf einem Feld einen Bauraum an oder gibt den vorhandenen zurück; null, wenn das Feld nicht taugt.</summary>
    public FormPlot? PlanForms(World world, int field)
    {
        if (_formPlots.TryGetValue(field, out var plot)) return plot;
        if (!CanPlanForms(world, field)) return null;
        plot = new FormPlot(_nextFormPlotId++, field, world.Terrain.Layers[field]);
        _formPlots[field] = plot;
        FormPlotVersion++;
        if (world.Log.On(LogTopic.Bau)) world.Log.Write(world, LogTopic.Bau, $"Bauraum {plot.Id} auf Feld {field} angelegt");
        return plot;
    }

    /// <summary>Nimmt ein Bauraum samt seinen Formen zurück.</summary>
    public bool RemoveFormPlot(int field)
    {
        if (!_formPlots.Remove(field)) return false;
        FormPlotVersion++;
        return true;
    }
}
