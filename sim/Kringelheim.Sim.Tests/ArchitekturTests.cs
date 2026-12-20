using System.Text.RegularExpressions;

namespace Kringelheim.Sim.Tests;

/// <summary>
/// Wachter für die Architektur-Regel aus CLAUDE.md: sim/ darf niemals Godot referenzieren.
/// Der Test liest die Quelldateien des Simulationskerns und meldet jeden Treffer in echtem
/// Code — Kommentare und String-Literale (auch in diesem Wächter selbst) zählen nicht.
/// </summary>
public class ArchitekturTests
{
    [Fact]
    public void SimReferenziertGodotNicht()
    {
        var simWurzel = FindeSimVerzeichnis();
        var verstoesse = new List<string>();
        foreach (var datei in Directory.EnumerateFiles(simWurzel, "*.cs", SearchOption.AllDirectories))
        {
            var relativ = Path.GetRelativePath(simWurzel, datei).Replace('\\', '/');
            if (relativ.Contains("/bin/") || relativ.Contains("/obj/")) continue;
            int nr = 0;
            foreach (var zeile in File.ReadLines(datei))
            {
                nr++;
                var beginsOfLine = zeile.TrimStart();
                if (beginsOfLine.StartsWith("//") || beginsOfLine.StartsWith("/*") || beginsOfLine.StartsWith("*"))
                    continue; // Kommentarzeilen dürfen Godot erklären
                var code = ZeilenOhneKommentare(zeile);
                if (code.Contains("using Godot") || code.Contains("Godot."))
                    verstoesse.Add($"{relativ}:{nr}: {zeile.Trim()}");
            }
        }
        Assert.True(verstoesse.Count == 0, "sim/ darf Godot nicht referenzieren (CLAUDE.md):\n" + string.Join("\n", verstoesse));
    }

    /// <summary>String-Literale und Nachkommentare entfernen, damit der Wächter nur echten Code sieht.</summary>
    private static string ZeilenOhneKommentare(string zeile)
    {
        var ohneStrings = Regex.Replace(zeile, "\"(?:[^\"\\\\]|\\\\.)*\"", "''");
        var comment = ohneStrings.IndexOf("//", StringComparison.Ordinal);
        return comment >= 0 ? ohneStrings[..comment] : ohneStrings;
    }

    private static string FindeSimVerzeichnis()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Kringelheim.sln")))
            dir = dir.Parent;
        Assert.NotNull(dir); // der Test läuft nie außerhalb des Repos
        return Path.Combine(dir!.FullName, "sim");
    }
}