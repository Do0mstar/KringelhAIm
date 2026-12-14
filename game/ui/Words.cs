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

    public static string Warmth(WeatherState w) => EcologyState.ToCelsius(w.Temperature) switch
    {
        < -5f => "eisig", < 1f => "frostig", < 8f => "kalt", < 14f => "frisch", < 21f => "mild", < 27f => "warm", _ => "heiß",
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
