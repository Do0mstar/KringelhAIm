namespace Kringelheim.Sim.Core;

/// <summary>
/// Fehler aus einer parallelen Feldschleife, mit Systemname und betroffenem Arbeitsbereich.
/// Die ursprüngliche Ausnahme steht in <see cref="Exception.InnerException"/>.
/// </summary>
public sealed class FieldParallelException : Exception
{
    /// <summary>Name des aufrufenden Systems (aus der Quelldatei, z. B. <c>HydrologySystem</c>).</summary>
    public string SystemName { get; }

    /// <summary>Aufrufende Methode des Systems.</summary>
    public string Operation { get; }

    /// <summary>Betroffener Arbeitsbereich, z. B. Felder 4096..6144 oder Index 17 von 48.</summary>
    public string Area { get; }

    /// <summary>Index des Stücks, in dem der Fehler auftrat (bei <c>For</c> das Feldstück, bei <c>ForEach</c> der Index).</summary>
    public int ItemIndex { get; }

    public FieldParallelException(string systemName, string operation, string area, int itemIndex, Exception inner)
        : base($"Fehler in {systemName}.{operation}, Arbeitsbereich {area}: {inner.GetType().Name}: {inner.Message}", inner)
    {
        SystemName = systemName;
        Operation = operation;
        Area = area;
        ItemIndex = itemIndex;
    }
}
