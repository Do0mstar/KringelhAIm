using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Game.Viewer;

/// <summary>Fertig verpackte Antwort: roh und gzip-komprimiert, damit der Server nur noch Bytes verschickt.</summary>
public sealed class ViewerPayload
{
    public ViewerPayload(string json, long version)
    {
        Raw = Encoding.UTF8.GetBytes(json);
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Fastest)) gz.Write(Raw);
        Gzip = ms.ToArray();
        Version = version;
    }

    public byte[] Raw { get; }
    public byte[] Gzip { get; }
    public long Version { get; }
}

/// <summary>
/// Baut aus der Simulation die Daten für den Zuschauer-Viewer (JSON). Läuft auf dem Hauptthread und liest
/// die Welt nur. Ohne Godot, damit es sich auch außerhalb des Spiels prüfen lässt.
/// Koordinaten wie im Spiel: x = Spalte + 0,5 bei ungeraden Zeilen, z = Zeile · √3/2, y in Schichten.
/// </summary>
public static class ViewerSnapshot
{
    private static readonly string[] SeasonNames = { "Frühling", "Sommer", "Herbst", "Winter" };

    // Farben wie in Views/Palette (dort als Godot-Farben)
    private static readonly Rgb SoilCoast = Rgb.Hex("b3a27a"), SoilLow = Rgb.Hex("7a6a4e"), SoilHigh = Rgb.Hex("7b766c"),
        SoilPeak = Rgb.Hex("9a978f"), Dry = Rgb.Hex("a4995f"), Snow = Rgb.Hex("e6eaec"), SeaBed = Rgb.Hex("8f8466"), Fog = Rgb.Hex("8a8c88");

    /// <summary>Gelände, Farben, Wasser, Bäume und Bekanntes Gebiet. Ändert sich langsam; der Viewer holt es selten.</summary>
    public static ViewerPayload Terrain(Simulation sim)
    {
        var w = sim.World;
        var t = w.Terrain;
        var eco = w.Ecology;
        var village = w.Village;
        var season = w.Date.Season;
        int n = t.FieldCount;
        var sb = new StringBuilder(n * 24);
        var ci = CultureInfo.InvariantCulture;
        sb.Append("{\"v\":").Append(w.Tick).Append(",\"w\":").Append(t.Width).Append(",\"h\":").Append(t.Height)
          .Append(",\"layerCount\":").Append(t.LayerCount).Append(",\"sea\":").Append(EcologyState.SeaLevel.ToString(ci));

        sb.Append(",\"layers\":[");
        for (int i = 0; i < n; i++) { if (i > 0) sb.Append(','); sb.Append(t.Layers[i]); }
        sb.Append(']');

        // Deckfarbe je Feld, vereinfacht wie TerrainView.RefreshTops
        var ground = new Rgb[eco.Plants.Count];
        for (int p = 0; p < ground.Length; p++) ground[p] = Rgb.Hex(eco.Plants[p].Species.Look?.Color ?? "#6f8f4a");
        sb.Append(",\"colors\":\"");
        for (int i = 0; i < n; i++)
        {
            float elev = t.Elevation(i);
            var col = Soil(elev);
            float groundTotal = 0, canopyTotal = 0; Rgb mix = default;
            for (int p = 0; p < eco.Plants.Count; p++)
            {
                float d = eco.Plants[p].Density[i];
                if (eco.Plants[p].Species.Stratum == Stratum.Ground) { mix += ground[p] * d; groundTotal += d; }
                else canopyTotal += d;
            }
            if (groundTotal > 0.001f) col = col.Lerp(mix * (1f / groundTotal), Math.Clamp(groundTotal * 1.2f, 0, 1));
            if (season == Season.Autumn) col = col.Lerp(Dry, 0.15f);
            if (elev > 0) col = col.Lerp(Dry, Math.Clamp((0.3f - eco.Moisture[i]) / 0.3f, 0, 1) * 0.5f);
            col = col * (1f - Math.Clamp(canopyTotal, 0, 1) * 0.12f);
            col = col.Lerp(Snow, Math.Clamp(eco.Snow[i] * 2.5f, 0, 1));
            if (!village.IsKnown(i)) col = col.Lerp(Fog, 0.55f); // Bekanntes Gebiet: Unbekanntes verblasst
            col.AppendHex(sb);
        }
        sb.Append('"');

        // offenes Wasser auf Land in Hundertstel Schichten
        sb.Append(",\"water\":[");
        for (int i = 0; i < n; i++)
        {
            if (i > 0) sb.Append(',');
            float d = t.Layers[i] > 0 && eco.WaterDepth[i] >= (eco.IsStream(i) ? 0.005f : 0.08f) ? Math.Max(eco.WaterDepth[i], 0.12f) : 0;
            sb.Append((int)(d * 100));
        }
        sb.Append(']');

        // Gehölze: je Feld die dichteste Baum-/Buschart und ihre Dichte (0..9), Farbe nach Jahreszeit
        sb.Append(",\"treeKinds\":[");
        var canopy = new System.Collections.Generic.List<PlantPopulation>();
        foreach (var pop in eco.Plants)
        {
            if (pop.Species.Stratum != Stratum.Canopy) continue;
            var look = pop.Species.Look;
            string color = season == Season.Autumn && look?.AutumnColor is { } ac ? ac : look?.Color ?? "#4c6f38";
            bool bare = season == Season.Winter && look?.AutumnColor != null;
            if (canopy.Count > 0) sb.Append(',');
            sb.Append("{\"c\":").Append(bare ? "null" : Json(color)).Append(",\"s\":").Append(Json(look?.Shape ?? "Round")).Append('}');
            canopy.Add(pop);
        }
        sb.Append("],\"trees\":\"");
        for (int i = 0; i < n; i++)
        {
            int best = -1; float bestD = 0.05f;
            for (int k = 0; k < canopy.Count; k++)
                if (canopy[k].Density[i] > bestD) { bestD = canopy[k].Density[i]; best = k; }
            // zwei Zeichen je Feld: Art (a, b, …) oder '-', Dichte 0..9
            if (best < 0) sb.Append("-0");
            else sb.Append((char)('a' + best)).Append((char)('0' + Math.Clamp((int)(bestD * 9.99f), 0, 9)));
        }
        sb.Append("\"}");
        return new ViewerPayload(sb.ToString(), w.Tick);
    }

    /// <summary>Was sich ständig bewegt: Uhrzeit, Wetter, Tiere und Förmlinge.</summary>
    public static ViewerPayload State(Simulation sim, int viewers)
    {
        var w = sim.World;
        var t = w.Terrain;
        var ci = CultureInfo.InvariantCulture;
        var d = w.Date;
        var weather = w.Ecology.Weather;
        float tod = w.Calendar.TimeOfDay(w.Tick);
        string weatherText = weather.Kind switch
        {
            WeatherKind.Rain => "Regen", WeatherKind.Snow => "Schnee", WeatherKind.Cloudy => "bewölkt", _ => "klar",
        };
        float hours = tod * 24f;
        string date = $"Jahr {d.Year + 1} · {SeasonNames[(int)d.Season]}, Tag {d.DayOfSeason + 1}, {(int)hours:00}:{(int)(hours % 1 * 60):00}";
        string wx = $"{weatherText}, {EcologyState.ToCelsius(weather.Temperature).ToString("0", ci)} °C";

        var sb = new StringBuilder(16384);
        sb.Append("{\"tick\":").Append(w.Tick)
          .Append(",\"tod\":").Append(tod.ToString("0.0000", ci))
          .Append(",\"season\":").Append((int)d.Season)
          .Append(",\"weather\":").Append((int)weather.Kind)
          .Append(",\"mist\":").Append(weather.Mist.ToString("0.00", ci))
          .Append(",\"date\":").Append(Json(date))
          .Append(",\"wx\":").Append(Json(wx))
          .Append(",\"speed\":").Append(sim.Paused ? 0 : sim.Speed)
          .Append(",\"viewers\":").Append(viewers);

        // Arten der Tiere einmal als Liste, die Tiere verweisen per Index
        var kinds = new System.Collections.Generic.Dictionary<string, int>();
        var kindList = new StringBuilder();
        sb.Append(",\"animals\":[");
        bool first = true;
        double alpha = sim.Alpha;
        foreach (var c in w.Creatures.All)
        {
            if (c is Foermling || !c.Alive || !w.Village.IsKnown(c.Field)) continue;
            if (!kinds.TryGetValue(c.Species.Id, out int k))
            {
                k = kinds.Count;
                kinds[c.Species.Id] = k;
                if (k > 0) kindList.Append(',');
                kindList.Append("{\"n\":").Append(Json(c.Species.Name)).Append(",\"c\":").Append(Json(c.Species.Look?.Color ?? "#888888"))
                        .Append(",\"s\":").Append((c.Species.Look?.Size ?? 0.2f).ToString("0.00", ci)).Append('}');
            }
            var (x, y, z) = PositionOf(t, c, alpha);
            if (!first) sb.Append(',');
            first = false;
            // [id, Art, x, y, z, schläft]
            sb.Append('[').Append(c.Id).Append(',').Append(k).Append(',').Append(x.ToString("0.###", ci)).Append(',')
              .Append(y.ToString("0.###", ci)).Append(',').Append(z.ToString("0.###", ci)).Append(',')
              .Append(c.Action == Sim.Lebewesen.ActionKind.Sleep ? 1 : 0).Append(']');
        }
        sb.Append("],\"kinds\":[").Append(kindList).Append(']');

        sb.Append(",\"villagers\":[");
        first = true;
        foreach (var f in w.Village.Members)
        {
            if (!f.Alive) continue;
            var (x, y, z) = PositionOf(t, f, alpha);
            if (!first) sb.Append(',');
            first = false;
            // [id, x, y, z, Form, Name, Handlung, Spielfigur]
            sb.Append('[').Append(f.Id).Append(',').Append(x.ToString("0.###", ci)).Append(',').Append(y.ToString("0.###", ci)).Append(',')
              .Append(z.ToString("0.###", ci)).Append(',').Append((int)f.Shape).Append(',').Append(Json(f.Name)).Append(',')
              .Append(Json(ActionName(f.Action))).Append(',').Append(f.IsPlayer ? 1 : 0).Append(']');
        }
        sb.Append("]}");
        return new ViewerPayload(sb.ToString(), w.Tick);
    }

    /// <summary>Position eines Lebewesens wie CreatureView.LocalPositionOf, y in Schichten.</summary>
    private static (float X, float Y, float Z) PositionOf(Sim.Welt.TerrainGrid t, Sim.Lebewesen.Creature c, double alpha)
    {
        var (ax, az) = t.CoordOf(c.PreviousField).Center();
        var (bx, bz) = t.CoordOf(c.Field).Center();
        float k = c.MoveProgressAt(alpha);
        float ay = t.Layers[c.PreviousField], by = t.Layers[c.Field];
        float s = k * k * (3 - 2 * k);
        float ang = c.Id * 2.399f;
        return (ax + (bx - ax) * k + MathF.Cos(ang) * 0.18f, ay + (by - ay) * s, az + (bz - az) * k + MathF.Sin(ang) * 0.18f);
    }

    private static string ActionName(Sim.Lebewesen.ActionKind a) => a switch
    {
        Sim.Lebewesen.ActionKind.Eat => "isst",
        Sim.Lebewesen.ActionKind.Drink => "trinkt",
        Sim.Lebewesen.ActionKind.Sleep => "schläft",
        Sim.Lebewesen.ActionKind.Flee => "flieht",
        Sim.Lebewesen.ActionKind.Hunt => "jagt",
        Sim.Lebewesen.ActionKind.Mate => "turtelt",
        Sim.Lebewesen.ActionKind.Gather => "sammelt",
        Sim.Lebewesen.ActionKind.Haul => "trägt",
        Sim.Lebewesen.ActionKind.Walk => "geht",
        Sim.Lebewesen.ActionKind.Work => "arbeitet",
        Sim.Lebewesen.ActionKind.Idle => "ruht",
        Sim.Lebewesen.ActionKind.Fish => "fischt",
        Sim.Lebewesen.ActionKind.Alert => "ist wachsam",
        _ => "streift umher",
    };

    private static Rgb Soil(float elevation) => elevation switch
    {
        <= 0f => SeaBed,
        < 0.06f => SoilCoast,
        < 0.5f => SoilLow.Lerp(SoilHigh, (elevation - 0.06f) / 0.44f),
        _ => SoilHigh.Lerp(SoilPeak, Math.Clamp((elevation - 0.5f) / 0.5f, 0, 1)),
    };

    private static string Json(string s)
    {
        var sb = new StringBuilder(s.Length + 2).Append('"');
        foreach (char ch in s)
        {
            if (ch == '"' || ch == '\\') sb.Append('\\').Append(ch);
            else if (ch < 0x20 || ch == '<' || ch == '>') sb.Append("\\u").Append(((int)ch).ToString("x4"));
            else sb.Append(ch);
        }
        return sb.Append('"').ToString();
    }

    /// <summary>Kleine Farbe ohne Godot (0..1 je Kanal).</summary>
    private readonly record struct Rgb(float R, float G, float B)
    {
        public static Rgb Hex(string hex)
        {
            hex = hex.TrimStart('#');
            return new Rgb(Convert.ToInt32(hex[..2], 16) / 255f, Convert.ToInt32(hex[2..4], 16) / 255f, Convert.ToInt32(hex[4..6], 16) / 255f);
        }

        public Rgb Lerp(Rgb o, float k) => new(R + (o.R - R) * k, G + (o.G - G) * k, B + (o.B - B) * k);
        public static Rgb operator +(Rgb a, Rgb b) => new(a.R + b.R, a.G + b.G, a.B + b.B);
        public static Rgb operator *(Rgb a, float k) => new(a.R * k, a.G * k, a.B * k);

        public void AppendHex(StringBuilder sb)
        {
            static int B8(float v) => Math.Clamp((int)(v * 255f + 0.5f), 0, 255);
            sb.Append(B8(R).ToString("x2")).Append(B8(G).ToString("x2")).Append(B8(B).ToString("x2"));
        }
    }
}
