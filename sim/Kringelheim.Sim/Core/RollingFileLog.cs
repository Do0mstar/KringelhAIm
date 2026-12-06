using System.Text;

namespace Kringelheim.Sim.Core;

/// <summary>
/// Rollende Logdateien, damit die Platte nicht vollläuft: geschrieben wird in <c>name.log</c>; wird sie größer als
/// <see cref="MaxBytes"/> oder beginnt eine neue Sitzung, rückt sie zu <c>name.1.log</c> auf, die älteren eins weiter,
/// und die älteste über <see cref="MaxFiles"/> fällt weg. Höchstens MaxBytes × MaxFiles liegen also auf der Platte.
/// </summary>
public sealed class RollingFileLog : ILogSink, IDisposable
{
    private readonly string _dir, _name;
    private StreamWriter? _writer;
    private long _bytes;

    /// <param name="directory">Ordner der Dateien; wird angelegt.</param>
    /// <param name="name">Dateiname ohne Endung, z. B. "kringelheim".</param>
    /// <param name="maxBytes">Größe, ab der die nächste Datei beginnt.</param>
    /// <param name="maxFiles">Anzahl Dateien insgesamt, die aktuelle eingeschlossen.</param>
    public RollingFileLog(string directory, string name = "kringelheim", long maxBytes = 4 * 1024 * 1024, int maxFiles = 8)
    {
        if (maxFiles < 1) throw new ArgumentOutOfRangeException(nameof(maxFiles));
        _dir = directory;
        _name = name;
        MaxBytes = maxBytes;
        MaxFiles = maxFiles;
        Directory.CreateDirectory(_dir);
        Roll(); // jede Sitzung beginnt eine eigene Datei, die letzte bleibt als name.1.log erhalten
    }

    public long MaxBytes { get; }
    public int MaxFiles { get; }

    /// <summary>Pfad der Datei, in die gerade geschrieben wird.</summary>
    public string CurrentPath => PathOf(0);

    private string PathOf(int index) => Path.Combine(_dir, index == 0 ? $"{_name}.log" : $"{_name}.{index}.log");

    public void WriteLine(string line)
    {
        if (_writer == null) return;
        if (_bytes >= MaxBytes) Roll();
        _writer.WriteLine(line);
        _bytes += Encoding.UTF8.GetByteCount(line) + Environment.NewLine.Length;
    }

    public void Flush() => _writer?.Flush();

    private void Roll()
    {
        _writer?.Dispose();
        _writer = null;
        try
        {
            File.Delete(PathOf(MaxFiles - 1));
            for (int i = MaxFiles - 2; i >= 0; i--)
                if (File.Exists(PathOf(i))) File.Move(PathOf(i), PathOf(i + 1), overwrite: true);
            _writer = new StreamWriter(new FileStream(CurrentPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite),
                new UTF8Encoding(false), 64 * 1024);
            _bytes = 0;
        }
        catch (IOException)
        {
            // Datei gesperrt (z. B. offen im Editor) oder Platte voll: das Spiel läuft ohne Log weiter
            _writer = null;
        }
    }

    public void Dispose()
    {
        _writer?.Flush();
        _writer?.Dispose();
        _writer = null;
    }
}
