using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Kringelheim.Sim.Auswertung;

namespace Kringelheim.Sim.Core;

/// <summary>Woraus eine Welt entstanden ist; ein Spielstand wird in eine frisch angelegte Welt derselben Bauart geladen.</summary>
public enum WorldKind { Island, Clearing }

/// <summary>Kopf eines Spielstands: was die Liste beim Laden zeigt und was es zum Anlegen der Welt braucht.</summary>
/// <param name="SavedAt">Wann gespeichert wurde (Ortszeit des Spielers).</param>
public sealed record SaveInfo(DateTime SavedAt, WorldKind Kind, ulong Seed, int Width, int Depth, long Tick, int Year, Season Season, int DayOfSeason, float TimeOfDay, int Villagers);

/// <summary>
/// Spielstand (ADR 0031): Kopf, ganzer Zustand der Simulation und ein Teil, den das Spiel selbst füllt (die Körper der frei
/// gebauten Teile, Kamera). Der Zustand ist wie beim <see cref="WorldSnapshot"/> abgelegt, darf aber aus einem älteren
/// Programmstand stammen.
/// </summary>
public static class SaveGame
{
    private const string Magic = "KringelheimSpielstand";
    /// <summary>Erhöhen, wenn alte Spielstände nicht mehr übernommen werden können, obwohl sie sich lesen ließen (geänderte Bedeutung, andere Feldlängen).</summary>
    public const int Version = 1;

    public static SaveInfo Describe(Simulation sim, DateTime now)
    {
        var w = sim.World;
        var d = w.Date;
        return new SaveInfo(now, w.Kind, w.Seed, w.Terrain.Width, w.Terrain.FieldCount / w.Terrain.Width, w.Tick, d.Year, d.Season, d.DayOfSeason, w.TimeOfDay, w.Village.Members.Count(m => m.Alive));
    }

    /// <param name="game">Was das Spiel dazulegt; der Kern reicht es unbesehen durch.</param>
    public static void Write(Simulation sim, Stream target, DateTime now, byte[] game)
    {
        using (var head = new BinaryWriter(target, Encoding.UTF8, leaveOpen: true))
        {
            head.Write(Magic);
            head.Write(Version);
            head.Write(JsonSerializer.Serialize(Describe(sim, now)));
        }
        using var zip = new BrotliStream(target, CompressionLevel.Fastest, leaveOpen: true); // Speichern hält das Spiel an
        using var w = new BinaryWriter(zip, Encoding.UTF8);
        WorldSnapshot.WriteState(sim, w);
        w.Write(game.Length);
        w.Write(game);
        w.Write(Magic); // Ende: erkennt abgeschnittene Dateien
    }

    /// <summary>Nur den Kopf lesen, für die Liste.</summary>
    /// <exception cref="SnapshotMismatchException">Kein Spielstand oder einer, den dieses Programm nicht übernehmen kann.</exception>
    public static SaveInfo ReadInfo(Stream source)
    {
        using var r = new BinaryReader(source, Encoding.UTF8, leaveOpen: true);
        try
        {
            if (r.ReadString() != Magic) throw new SnapshotMismatchException("Kein Spielstand.");
            int version = r.ReadInt32();
            if (version != Version) throw new SnapshotMismatchException(version > Version ? "Der Spielstand stammt aus einer neueren Version des Spiels." : "Der Spielstand stammt aus einer zu alten Version des Spiels.");
            return JsonSerializer.Deserialize<SaveInfo>(r.ReadString()) ?? throw new SnapshotMismatchException("Kopf fehlt.");
        }
        catch (Exception e) when (e is IOException or JsonException or FormatException) { throw new SnapshotMismatchException("Kein Spielstand oder beschädigt."); }
    }

    public static (Simulation Sim, SaveInfo Info, byte[] Game) Read(Stream source)
    {
        var info = ReadInfo(source);
        var sim = info.Kind == WorldKind.Clearing ? Lichtung.Create(info.Seed) : SimulationSetup.CreateStandard(info.Width, info.Depth, info.Seed);
        using var zip = new BrotliStream(source, CompressionMode.Decompress, leaveOpen: true);
        using var r = new BinaryReader(zip, Encoding.UTF8);
        try
        {
            WorldSnapshot.ReadState(sim, r, strict: false);
            var game = r.ReadBytes(r.ReadInt32());
            if (r.ReadString() != Magic) throw new SnapshotMismatchException("Ende fehlt.");
            // Kurven einer anderen Zusammenstellung (neue Tierart) stünden in der falschen Zeile
            if (sim.Statistics is { } stats) stats.Samples.RemoveAll(s => s.Values.Length != stats.Series.Count);
            return (sim, info, game);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or ArgumentException or IndexOutOfRangeException or InvalidCastException or OverflowException)
        {
            throw new SnapshotMismatchException($"Der Spielstand ist beschädigt ({e.Message})");
        }
    }
}
