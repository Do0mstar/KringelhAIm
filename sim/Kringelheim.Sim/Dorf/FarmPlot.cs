namespace Kringelheim.Sim.Dorf;

/// <summary>Stand eines Ackers: geplant (noch zu roden), gerodet (wartet auf Saatgut), gesät (wächst).</summary>
public enum FarmStage { Planned, Tilled, Sown }

/// <summary>
/// Ein Acker: ein Feld, auf dem Förmlinge gezielt eine Pflanzenart anbauen. Der Architekt setzt ihn als
/// Bauplan mit Dringlichkeit; Förmlinge roden, holen Saatgut und säen. Wachsen lässt ihn das Ökosystem
/// (Feuchtigkeit, Temperatur), geerntet wird wie bei wilden Pflanzen.
/// </summary>
public sealed class FarmPlot
{
    internal FarmPlot(int field, string crop, int urgency)
    {
        Field = field;
        Crop = crop;
        Urgency = urgency;
    }

    public int Field { get; }
    /// <summary>Pflanzenart, die hier wachsen soll (Id aus pflanzen.json).</summary>
    public string Crop { get; }
    /// <summary>Dringlichkeit 1 (niedrig) bis 3 (hoch); fließt in die Nutzenbewertung ein, ist aber kein Befehl.</summary>
    public int Urgency { get; internal set; }
    public FarmStage Stage { get; internal set; }
    /// <summary>Bis zu diesem Tick hat niemand Saatgut gefunden; bis dahin wartet der Acker.</summary>
    public long NoSeedUntil { get; internal set; } = -1;

    public bool NeedsWork(long tick) => Stage == FarmStage.Planned || (Stage == FarmStage.Tilled && tick >= NoSeedUntil);
}
