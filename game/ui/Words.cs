using System.Linq;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Game.Ui;

/// <summary>Werte der Simulation als Worte für Spieler (ADR 0017: keine Zahlen außerhalb der Entwickleransicht).</summary>
public static class Words
{
    private static readonly string[] SeasonNames = { "Frühling", "Sommer", "Herbst", "Winter" };
    public static string SeasonName(Season s) => SeasonNames[(int)s];

    public static string Sky(WeatherState w, bool night) => w.Kind switch
    {
        WeatherKind.Rain => "Regen", WeatherKind.Snow => "Schnee", WeatherKind.Cloudy => "bewölkt", _ => night ? "sternenklar" : "klar",
    };

    public static string Warmth(WeatherState w) => Temperature(EcologyState.ToCelsius(w.Temperature));

    /// <summary>Temperatur in Grad als Wort (gleiche Skala wie das Wetter).</summary>
    public static string Temperature(float celsius) => celsius switch
    {
        < -5f => "eisig", < 1f => "frostig", < 8f => "kalt", < 14f => "frisch", < 21f => "mild", < 27f => "warm", _ => "heiß",
    };

    /// <summary>Bedürfnisse als Worte (ADR 0017); der Wert wächst mit dem Bedürfnis.</summary>
    public static string Hunger(float v) => v switch
    {
        >= 0.8f => "sehr hungrig", >= 0.45f => "hungrig", >= 0.2f => "leicht hungrig", _ => "satt",
    };

    public static string Durst(float v) => v switch
    {
        >= 0.8f => "sehr durstig", >= 0.45f => "durstig", >= 0.2f => "leicht durstig", _ => "kaum durstig",
    };

    public static string Muede(float v) => v switch
    {
        >= 0.8f => "sehr müde", >= 0.45f => "müde", _ => "wach",
    };

    /// <summary>Gesundheit als Wort; der Wert sinkt, bei 0 stirbt das Lebewesen.</summary>
    public static string Gesundheit(float v) => v switch
    {
        >= 0.8f => "gesund", >= 0.5f => "noch gut in Form", >= 0.25f => "angeschlagen", _ => "sehr angeschlagen",
    };

    /// <summary>Merkmale eines Förmlings als Worte.</summary>
    public static string Mut(float v) => v switch { >= 0.7f => "tapfer", >= 0.35f => "mutig", _ => "zaghaft" };

    public static string Fleiss(float v) => v switch { >= 0.7f => "unermüdlich", >= 0.35f => "fleißig", _ => "gemütlich" };

    public static string Gesellig(float v) => v switch { >= 0.7f => "sehr gesellig", >= 0.35f => "gesellig", _ => "still" };

    /// <summary>Wind am Feld als Wort (Freiluft gegen Schutz).</summary>
    public static string WindExposure(float x) => x switch
    {
        < 0.6f => "geschützt", < 0.9f => "etwas geschützt", < 1.15f => "offen", _ => "ausgesetzt",
    };

    /// <summary>Feuchtigkeit eines Feldes als Wort.</summary>
    public static string Moisture(float x) => x switch
    {
        < 0.15f => "sehr trocken", < 0.35f => "trocken", < 0.6f => "ausgewogen", < 0.8f => "feucht", _ => "sehr feucht",
    };

    /// <summary>Dichte von Bewuchs oder Fischen als Wort.</summary>
    public static string Density(float x) => x switch
    {
        < 0.1f => "vereinzelt", < 0.3f => "spärlich", < 0.6f => "mäßig", _ => "dicht",
    };

    /// <summary>Name des Symbols unter assets/ui/symbole.</summary>
    public static string WeatherSymbol(WeatherState w, bool night) => w.Kind switch
    {
        WeatherKind.Rain => "regen", WeatherKind.Snow => "schnee",
        _ when w.Mist > 0.3f => "nebel",
        WeatherKind.Cloudy => "wolke", _ => night ? "mond" : "sonne",
    };

    /// <summary>So viele Tage reicht das Essen im Lager für alle lebenden Förmlinge; 0 ohne Dorf oder Essen.</summary>
    public static float FoodDays(World world)
    {
        var v = world.Village;
        float need = v.Members.Where(m => m.Alive).Sum(m => m.Species.HungerRate);
        if (need <= 0f) return 0f;
        float food = 0f;
        foreach (int f in v.StorageFields)
            foreach (var s in world.Stacks.On(f)) food += s.Amount * s.Good.Nutrition;
        return food / need;
    }

    public static string Food(float days) => days switch
    {
        < 0.05f => "nichts", < 1.5f => "sehr knapp", < 4f => "knapp", < 10f => "genug", _ => "reichlich",
    };
}
