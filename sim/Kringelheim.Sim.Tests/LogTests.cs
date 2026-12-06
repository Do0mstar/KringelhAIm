using Kringelheim.Sim;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Tests;

/// <summary>Ereignis-Log: rollende Dateien, Inhalt, und dass es den Ablauf der Welt nicht verändert.</summary>
public class LogTests
{
    private sealed class ListSink : ILogSink
    {
        public List<string> Lines { get; } = new();
        public void WriteLine(string line) => Lines.Add(line);
        public void Flush() { }
    }

    [Fact]
    public void RollendeDateien_BleibenInDerAnzahlBegrenzt()
    {
        string dir = Path.Combine(Path.GetTempPath(), "kringelheim-logtest-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var log = new RollingFileLog(dir, "probe", maxBytes: 1000, maxFiles: 3))
                for (int i = 0; i < 200; i++) log.WriteLine($"Zeile {i:000} " + new string('x', 40));
            var files = Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(f => f).ToList();
            Assert.Equal(new[] { "probe.1.log", "probe.2.log", "probe.log" }, files);
            foreach (var f in Directory.GetFiles(dir)) Assert.True(new FileInfo(f).Length < 1100);
            // die jüngste Zeile steht in der aktuellen Datei
            Assert.Contains("Zeile 199", File.ReadAllText(Path.Combine(dir, "probe.log")));

            // eine neue Sitzung beginnt eine eigene Datei, die alte rückt auf
            using (var log = new RollingFileLog(dir, "probe", maxBytes: 1000, maxFiles: 3)) log.WriteLine("neue Sitzung");
            Assert.Equal("neue Sitzung", File.ReadAllText(Path.Combine(dir, "probe.log")).Trim());
            Assert.Contains("Zeile 199", File.ReadAllText(Path.Combine(dir, "probe.1.log")));
            Assert.Equal(3, Directory.GetFiles(dir).Length);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Log_VeraendertDieWeltNicht_UndSchreibtTodeUndBilanz()
    {
        var plain = SimulationSetup.CreateStandard(48, 48, 5);
        var logged = SimulationSetup.CreateStandard(48, 48, 5);
        var sink = new ListSink();
        logged.World.Log.Sink = sink;
        long ticks = 3L * plain.World.Calendar.TicksPerDay;
        for (long i = 0; i < ticks; i++) { plain.Step(); logged.Step(); }
        Assert.Equal(plain.World.Checksum(), logged.World.Checksum());

        Assert.Contains(sink.Lines, l => l.Contains("[Bilanz] Tiere:"));
        Assert.Contains(sink.Lines, l => l.Contains("[Wetter]"));
        Assert.All(sink.Lines, l => Assert.StartsWith("J1 ", l));
    }

    [Fact]
    public void Themen_LassenSichAbschalten()
    {
        var sim = SimulationSetup.CreateStandard(32, 32, 2);
        var sink = new ListSink();
        sim.World.Log.Sink = sink;
        sim.World.Log.Enable(LogTopic.Bilanz, false);
        for (long i = 0; i < 2L * sim.World.Calendar.TicksPerDay; i++) sim.Step();
        Assert.DoesNotContain(sink.Lines, l => l.Contains("[Bilanz]"));
        Assert.Contains(sink.Lines, l => l.Contains("[Wetter]"));
    }
}
