using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Alle Startschalter des Spiels ("… res://scenes/Main.tscn -- --nah --uhr=12"). Neue Schalter hier eintragen und nur
/// über <see cref="Has"/>, <see cref="Text"/> und <see cref="Number"/> lesen: Was nicht in der Liste steht, meldet
/// <see cref="Problems"/> beim Start als Warnung, statt still nichts zu tun. Anleitung: docs/bildpruefung.md.
/// </summary>
public static class Switches
{
    private enum Kind { Flag, Number, Text }

    private static readonly Dictionary<string, Kind> Known = new()
    {
        // Welt und Vorlauf
        ["--schnell"] = Kind.Flag, ["--vorlauf-rechnen"] = Kind.Flag, ["--beobachter"] = Kind.Flag, ["--uhr"] = Kind.Number, ["--tag"] = Kind.Number,
        ["--alles-sichtbar"] = Kind.Flag, ["--tempo"] = Kind.Number, ["--log"] = Kind.Text,
        // Probeaufbauten
        ["--aecker"] = Kind.Flag, ["--bauen"] = Kind.Flag, ["--bautage"] = Kind.Number, ["--boote"] = Kind.Flag,
        ["--haus"] = Kind.Flag, ["--haus-nr"] = Kind.Number, ["--dachprobe"] = Kind.Flag, ["--wandprobe"] = Kind.Flag,
        ["--tierschau"] = Kind.Flag, ["--lichtung"] = Kind.Flag, ["--runde"] = Kind.Flag, ["--ohne-tiere"] = Kind.Flag, ["--formen"] = Kind.Flag, ["--feuerstelle"] = Kind.Flag, ["--toepferei"] = Kind.Flag, ["--kochen"] = Kind.Flag, ["--treffpunkt"] = Kind.Flag, ["--glut"] = Kind.Flag, ["--bauablauf"] = Kind.Text, ["--bauphysik"] = Kind.Text, ["--vorschau"] = Kind.Flag, ["--werkzeug"] = Kind.Text, ["--auswahl"] = Kind.Text, ["--stern"] = Kind.Text, ["--gespraech"] = Kind.Flag,
        // Kamera und Darstellung
        ["--nah"] = Kind.Flag, ["--koerpergroesse"] = Kind.Number, ["--zoom"] = Kind.Number, ["--nebel"] = Kind.Flag, ["--fps"] = Kind.Flag, ["--ohne-hud"] = Kind.Flag, ["--fenster"] = Kind.Text,
        ["--ohne-schnitt"] = Kind.Flag, ["--ohne-baeume"] = Kind.Flag, ["--ohne-dach"] = Kind.Flag, ["--ohne-modelle"] = Kind.Flag,
        // Messung
        ["--messen"] = Kind.Number, ["--messbild"] = Kind.Text, ["--sichtkegel"] = Kind.Text, ["--orte"] = Kind.Text, ["--geruch"] = Kind.Text, ["--revier"] = Kind.Text, ["--wahrnehmung"] = Kind.Text,
        // Zuschauer
        ["--zuschauer"] = Kind.Flag, ["--zuschauer-port"] = Kind.Number,
    };

    private static readonly string[] Args = OS.GetCmdlineUserArgs();

    /// <summary>Ist der Schalter (ohne Wert) gesetzt?</summary>
    public static bool Has(string name) { Require(name, Kind.Flag); return Args.Contains(name); }

    /// <summary>Wert von "name=wert" oder null.</summary>
    public static string? Text(string name) { Require(name, Kind.Text); return Value(name); }

    /// <summary>Zahl aus "name=zahl" (Punkt als Dezimalzeichen) oder null.</summary>
    public static float? Number(string name) { Require(name, Kind.Number); return Parse(Value(name)); }

    private static string? Value(string name) => Args.FirstOrDefault(a => a.StartsWith(name + "="))?[(name.Length + 1)..];

    private static float? Parse(string? s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static void Require(string name, Kind kind)
    {
        if (!Known.TryGetValue(name, out var k) || k != kind)
            throw new InvalidOperationException($"Startschalter {name} ({kind}) fehlt in Switches.Known");
    }

    /// <summary>Unbekannte oder falsch benutzte Schalter dieses Starts, je eine Zeile; leer, wenn alles passt.</summary>
    public static IReadOnlyList<string> Problems { get; } = Args.Select(Check).OfType<string>().ToList();

    private static string? Check(string arg)
    {
        int eq = arg.IndexOf('=');
        string name = eq < 0 ? arg : arg[..eq];
        if (!Known.TryGetValue(name, out var kind))
        {
            string near = Known.Keys.OrderBy(k => Distance(k, name)).ThenByDescending(k => k.Intersect(name).Count()).First(); // bei Gleichstand: mehr gemeinsame Buchstaben
            return $"Unbekannter Startschalter {arg}" + (Distance(near, name) <= 3 ? $", gemeint {near}?" : "");
        }
        return kind switch
        {
            Kind.Flag when eq >= 0 => $"Startschalter {name} nimmt keinen Wert: {arg}",
            Kind.Number when Parse(eq < 0 ? null : arg[(eq + 1)..]) == null => $"Startschalter {name} braucht eine Zahl, z. B. {name}=4: {arg}",
            Kind.Text when eq < 0 => $"Startschalter {name} braucht einen Wert: {name}=…",
            _ => null,
        };
    }

    private static bool _reported;

    /// <summary>Probleme einmal je Start als Warnung nach stderr und ins Log schreiben.</summary>
    public static void Report()
    {
        if (_reported) return;
        _reported = true;
        foreach (string p in Problems) { GD.PushWarning(p); GD.Print("SCHALTER-WARNUNG " + p); }
    }

    /// <summary>Levenshtein-Abstand, für den Vorschlag bei Tippfehlern.</summary>
    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int diagonal = row[0];
            row[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int up = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = up;
            }
        }
        return row[b.Length];
    }
}
