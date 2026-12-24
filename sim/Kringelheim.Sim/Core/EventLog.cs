using System.Globalization;
using System.Text;

namespace Kringelheim.Sim.Core;

/// <summary>Themen des Ereignis-Logs; jedes lässt sich einzeln abschalten.</summary>
public enum LogTopic
{
    /// <summary>Tagesbilanz: Bestände je Art, Bewuchs, Lager.</summary>
    Bilanz,
    Wetter,
    /// <summary>Überflutete Landfelder.</summary>
    Wasser,
    /// <summary>Tode von Tieren mit Ursache und Zustand.</summary>
    Tiere,
    /// <summary>Aussterben und Zuwanderung von Arten.</summary>
    Arten,
    /// <summary>Förmlinge: Tode, Chronik.</summary>
    Dorf,
    /// <summary>Förmlinge: jeder Wechsel der Handlung mit den besten Nutzenwerten.</summary>
    Entscheidung,
    Bau,
    Acker,
    /// <summary>Feuer auf Feuerstellen: Entzündung, Erlöschen, Nachlegen.</summary>
    Feuer,
    /// <summary>Förmlinge untereinander: zusammensitzen, später Gefühle und Erlebnisse.</summary>
    Beziehung,
}

/// <summary>Ziel der Log-Zeilen, z. B. rollende Dateien (<see cref="RollingFileLog"/>) oder eine Liste im Test.</summary>
public interface ILogSink
{
    void WriteLine(string line);
    void Flush();
}

/// <summary>
/// Ereignis-Log: hält fest, was in der Welt passiert und warum (Tode und Ursachen, Aussterben, Zuwanderung,
/// Fluten, Entscheidungen der Förmlinge, Bau und Äcker). Ohne Ziel ist es abgeschaltet und kostet fast nichts;
/// Aufrufer prüfen <see cref="On"/>, bevor sie Text bauen. Das Log liest den Zustand nur und ändert ihn nie,
/// der Ablauf der Welt bleibt mit und ohne Log gleich.
/// </summary>
public sealed class EventLog
{
    private static readonly string[] SeasonNames = { "Frühling", "Sommer", "Herbst", "Winter" };
    private readonly bool[] _topics = Enumerable.Repeat(true, Enum.GetValues<LogTopic>().Length).ToArray();
    private readonly StringBuilder _sb = new();

    public ILogSink? Sink { get; set; }

    /// <summary>Schaltet ein Thema an oder ab.</summary>
    public void Enable(LogTopic topic, bool on) => _topics[(int)topic] = on;

    /// <summary>true, wenn Zeilen zu diesem Thema geschrieben werden.</summary>
    public bool On(LogTopic topic) => Sink != null && _topics[(int)topic];

    public void Write(World world, LogTopic topic, string text)
    {
        if (!On(topic)) return;
        var d = world.Date;
        float tod = world.Calendar.TimeOfDay(world.Tick) * 24f;
        _sb.Clear();
        _sb.Append('J').Append(d.Year + 1).Append(' ').Append(SeasonNames[(int)d.Season]).Append(" T")
            .Append((d.DayOfSeason + 1).ToString("00", CultureInfo.InvariantCulture)).Append(' ')
            .Append(((int)tod).ToString("00", CultureInfo.InvariantCulture)).Append(':')
            .Append(((int)(tod % 1 * 60)).ToString("00", CultureInfo.InvariantCulture))
            .Append(" #").Append(world.Tick).Append(" [").Append(topic).Append("] ").Append(text);
        Sink!.WriteLine(_sb.ToString());
    }

    public void Flush() => Sink?.Flush();

    /// <summary>Zahl mit Komma wie im HUD, für Log-Texte.</summary>
    public static string Num(float v, string format = "0.00") => v.ToString(format, CultureInfo.GetCultureInfo("de-DE"));
}
