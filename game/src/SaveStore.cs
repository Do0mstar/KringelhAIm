using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>
/// Spielstände auf der Platte: je Speichern eine neue Datei unter user://spielstaende
/// (%APPDATA%\Godot\app_userdata\Kringelheim\spielstaende). Überschrieben wird nie, gelöscht nur von Hand in der Liste.
/// </summary>
public static class SaveStore
{
    private const string Ending = ".spielstand";
    private static string Folder => ProjectSettings.GlobalizePath("user://spielstaende");

    /// <summary>Eine Datei der Liste; ohne <paramref name="Info"/> steht in <paramref name="Problem"/>, warum sie sich nicht laden lässt.</summary>
    public sealed record Entry(string Path, SaveInfo? Info, string? Problem);

    /// <summary>Schreibt erst daneben und benennt dann um: Ein Absturz beim Speichern hinterlässt keinen halben Spielstand.</summary>
    /// <returns>Pfad der neuen Datei.</returns>
    public static string Save(Observer game)
    {
        var now = DateTime.Now;
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, now.ToString("yyyy-MM-dd HH-mm-ss") + Ending), part = path + ".neu";
        try
        {
            using (var file = File.Create(part)) game.SaveTo(file, now);
            File.Move(part, path, overwrite: true); // zweimal in derselben Sekunde
        }
        catch { File.Delete(part); throw; }
        return path;
    }

    private static IEnumerable<string> Files() => Directory.Exists(Folder) ? Directory.EnumerateFiles(Folder, "*" + Ending) : Array.Empty<string>();

    public static bool Any() => Files().Any();

    /// <summary>Alle Spielstände, der neueste zuerst; liest nur die Köpfe.</summary>
    public static List<Entry> List() => Files().OrderByDescending(Path.GetFileName, StringComparer.Ordinal).Select(path =>
    {
        try { using var file = File.OpenRead(path); return new Entry(path, SaveGame.ReadInfo(file), null); }
        catch (Exception e) when (e is SnapshotMismatchException or IOException or UnauthorizedAccessException) { return new Entry(path, null, e.Message); }
    }).ToList();

    public static void Delete(Entry entry) => File.Delete(entry.Path);

    /// <summary>Für "--laden=": ein Pfad oder "neuester"; null, wenn es noch keinen gibt.</summary>
    public static string? Find(string name) => name == "neuester" ? Files().OrderBy(Path.GetFileName, StringComparer.Ordinal).LastOrDefault() : name;
}
