using Kringelheim.Sim.Welt;

namespace Kringelheim.Sim.Oekosystem;

public enum WeatherKind { Clear, Cloudy, Rain, Snow }

/// <summary>Wetter, vorerst für die ganze Welt gleich.</summary>
public sealed class WeatherState
{
    public WeatherKind Kind { get; internal set; } = WeatherKind.Clear;
    /// <summary>Normierte Temperatur 0..1 (siehe Calendar.SeasonalTemperature).</summary>
    public float Temperature { get; internal set; } = 0.5f;
    /// <summary>Niederschlag 0..1 (Regen oder Schnee).</summary>
    public float Precipitation { get; internal set; }
    /// <summary>Großwetterlage -1..1: stark negativ = Dürre, stark positiv = Regenzeit.</summary>
    public float Spell { get; internal set; }
    public bool IsDrought => Spell < -0.5f;
    public bool IsRainySeason => Spell > 0.5f;
    /// <summary>Windrichtung im Bogenmaß (wohin er weht; 0 = nach Osten, Ebene X/Y wie HexCoord.Center).</summary>
    public float WindDirection { get; internal set; } = 0.6f;
    /// <summary>Windstärke 0..1 (0 still, 1 Sturm = 25 m/s in 10 m Höhe über Gras, ADR 0011). Wind je Feld: <see cref="EcologyState.Wind"/>.</summary>
    public float WindStrength { get; internal set; } = 0.25f;
    /// <summary>Bodennebel 0..1: in feuchten, windstillen Morgenstunden über Wasser und Senken.</summary>
    public float Mist { get; internal set; }
}

/// <summary>Dichte einer Pflanzenart je Feld, 0..1.</summary>
public sealed class PlantPopulation
{
    public PlantPopulation(PlantSpecies species, int fieldCount)
    {
        Species = species;
        Density = new float[fieldCount];
    }

    public PlantSpecies Species { get; }
    public float[] Density { get; }
    /// <summary>Von Tieren seit Beginn abgefressene Dichte, nur zum Auswerten.</summary>
    public double Grazed { get; internal set; }
}

/// <summary>Zustand des Ökosystems je Feld. Index wie <see cref="TerrainGrid"/>.</summary>
public sealed class EcologyState
{
    public EcologyState(TerrainGrid terrain)
    {
        int n = terrain.FieldCount;
        Moisture = new float[n];
        Snow = new float[n];
        WaterDepth = new float[n];
        Groundwater = new float[n];
        FloodFrequency = new float[n];
        Temperature = new float[n];
        Outflow = new float[n];
        Discharge = new float[n];
        FlowTarget = new int[n];
        Array.Fill(FlowTarget, -1);
        Sediment = new float[n];
        SoilChange = new float[n];
        MeanTemperature = new float[n];
        Wind = new float[n];
        WindExposure = new float[n];
        Array.Fill(WindExposure, 1f);
    }

    public float[] Moisture { get; }
    public float[] Snow { get; }
    /// <summary>Oberflächenwasser je Feld, in Schichthöhen (etwa m, ADR 0013). Meeresfelder halten den Meeresspiegel.</summary>
    public float[] WaterDepth { get; }
    /// <summary>
    /// Grundwasser unter dem Feld in m (eine Schicht ist etwa 1 m, ADR 0013): nimmt auf, was durch den nassen Boden
    /// sickert, und fließt langsam unterirdisch ab. Ist der Speicher voll, staut sich das Wasser wieder an der Oberfläche.
    /// </summary>
    public float[] Groundwater { get; }
    /// <summary>
    /// Wie oft das Feld überflutet ist (mehr als <see cref="FloodDepth"/> Wasser), als gleitender Anteil der Tage
    /// über etwa ein Jahr, 0..1. Die Ankunft und spätere Bauentscheidungen meiden damit Felder, die oft unter Wasser stehen.
    /// </summary>
    public float[] FloodFrequency { get; }
    /// <summary>Im letzten Tick abgeflossenes Wasser je Feld (Schichthöhen).</summary>
    public float[] Outflow { get; }
    /// <summary>
    /// Abfluss je Feld in m je Tag, gleitend über einige Tage (ADR 0014). Felder mit mehr als <see cref="StreamDischarge"/>
    /// sind Bach oder Fluss.
    /// </summary>
    public float[] Discharge { get; }
    /// <summary>Ab diesem Abfluss (m je Tag) gilt ein Feld als Bach.</summary>
    public const float StreamDischarge = 0.5f;
    public bool IsStream(int i) => Discharge[i] > StreamDischarge;
    /// <summary>Nachbarfeld, das im letzten Tick das meiste Wasser bekam; -1 = keins oder Meer.</summary>
    public int[] FlowTarget { get; }
    /// <summary>Vom Wasser mitgeführte Erde je Feld (Schichthöhen).</summary>
    public float[] Sediment { get; }
    /// <summary>Angesammelter Abtrag (negativ) oder Anlandung (positiv); bei ±1 ändert sich die Schicht.</summary>
    public float[] SoilChange { get; }
    /// <summary>Temperatur je Feld (normiert 0..1, siehe <see cref="ToCelsius"/>), mit Tageslauf.</summary>
    public float[] Temperature { get; }
    /// <summary>Über etwa einen Tag geglättete Temperatur je Feld; danach richtet sich der Bewuchs.</summary>
    public float[] MeanTemperature { get; }
    /// <summary>Wind je Feld in m/s in 2 m Höhe (ADR 0011), stündlich aus dem Wetterwind, siehe <see cref="WindSystem"/>.</summary>
    public float[] Wind { get; }
    /// <summary>
    /// Örtlicher Anteil des Winds je Feld, ohne Stärke und Tagesgang: 1 = wie über offener Wiese; Wasser und Kuppen mehr,
    /// Wald, Lee und Senken weniger. Stündlich aus <see cref="WindSystem"/>; für Darstellung und Feld-Info.
    /// </summary>
    public float[] WindExposure { get; }
    /// <summary>Wärmequellen (Feld, Stärke 0..1), etwa Feuer. Räume, die Wärme halten, kommen mit dem Dorf.</summary>
    public List<(int Field, float Strength)> HeatSources { get; } = new();
    /// <summary>Felder, an denen dauerhaft Wasser austritt.</summary>
    public List<int> Springs { get; } = new();

    /// <summary>Höhe des Meeresspiegels in Schichten.</summary>
    public const float SeaLevel = 0.5f;

    /// <summary>Ab dieser Wassertiefe gilt ein Feld als überflutet.</summary>
    public const float FloodDepth = 0.2f;
    public WeatherState Weather { get; } = new();
    public List<PlantPopulation> Plants { get; } = new();

    public PlantPopulation? Plant(string id) => Plants.Find(p => p.Species.Id == id);
    /// <summary>Fischbestände je Art (ADR 0015).</summary>
    public List<FishPopulation> Fish { get; } = new();

    public FishPopulation? FishOf(string id) => Fish.Find(p => p.Species.Id == id);

    /// <summary>Bodenfruchtbarkeit nach relativer Höhe: Küste mager, Tiefland satt, Gipfel karg.</summary>
    public static float Fertility(float elevation)
    {
        if (elevation <= 0f) return 0f;
        if (elevation < 0.06f) return 0.5f;
        float t = Math.Clamp((elevation - 0.45f) / 0.55f, 0f, 1f);
        return 1f - 0.75f * t * t * (3 - 2 * t);
    }

    /// <summary>Umrechnung der normierten Temperatur in Grad Celsius (nur zur Anzeige).</summary>
    public static float ToCelsius(float t) => t * 40f - 10f;
}
