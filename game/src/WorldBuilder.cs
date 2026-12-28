using System.Linq;
using Godot;
using Kringelheim.Sim;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>
/// Baut die Welt vor dem Spiel: erzeugt sie aus dem Seed, lässt sie einige Jahre laufen, bis sie
/// eingependelt ist, und lässt dann die Förmlinge ankommen (Ankunft). Läuft im Ladebildschirm im Hintergrund.
/// </summary>
public static class WorldBuilder
{
    public const ulong Seed = StartWorld.Seed;
    /// <summary>Weltgröße in Feldern: Breite entlang der Küste, Tiefe vom Gebirge (Norden) zum Meer (Süden).</summary>
    public const int Width = StartWorld.Width, Depth = StartWorld.Depth;
    /// <summary>Ein Tag (500 Ticks) dauert bei Tempo x1 etwa 4 Minuten.</summary>
    public const double TicksPerSecond = StartWorld.TicksPerSecond;
    /// <summary>So viele Jahre läuft die Welt vor der Ankunft.</summary>
    public const int WarmupYears = StartWorld.WarmupYears;

    /// <summary>Vom Ladebildschirm fertig gebaute Simulation; SimulationHost übernimmt sie.</summary>
    public static Simulation? Prepared { get; set; }
    /// <summary>Spielstand, den der nächste <see cref="Build"/> lädt, statt eine Welt zu bauen; "-- --laden=datei" oder "=neuester" setzt ihn beim Start.</summary>
    public static string? LoadPath { get; set; } = Switches.Text("--laden") is { } name ? SaveStore.Find(name) : null;
    /// <summary>Was das Spiel selbst in den geladenen Spielstand gelegt hat; der Observer übernimmt es.</summary>
    public static byte[]? LoadedGame { get; set; }
    /// <summary>Fortschritt 0..1 des Vorlaufs.</summary>
    public static volatile float Progress;

    /// <summary>"-- --schnell" oder Einstellung Schnellstart im Startmenü: nur wenige Tage Vorlauf.</summary>
    public static bool Quick => Switches.Has("--schnell") || GameSettings.Schnellstart;
    /// <summary>"-- --haus": ein paar Probehäuser (ADR 0010) und Kamera beim ersten Haus.</summary>
    public static bool Houses => Switches.Has("--haus");

    /// <summary>"-- --dachprobe": Probehäuser mit L-, T-, U-Grundriss und Innenhof, Kamera beim ersten Haus.</summary>
    public static bool RoofProbe => Switches.Has("--dachprobe");
    /// <summary>"-- --wandprobe": ein Haus mit allen Wandstößen (Ecke, T, Kreuz, freies Ende), Kamera darauf.</summary>
    public static bool WallProbe => Switches.Has("--wandprobe");
    /// <summary>"-- --beobachter": ohne Ankunft, nur die Welt.</summary>
    public static bool ObserverOnly => Switches.Has("--beobachter");
    /// <summary>"-- --aecker": nach der Ankunft ein paar geplante Äcker (zum Ansehen).</summary>
    public static bool DemoFarms => Switches.Has("--aecker");
    /// <summary>"-- --bauen": nach der Ankunft ein geplantes kleines Haus (zum Ansehen).</summary>
    public static bool DemoBuild => Switches.Has("--bauen");
    /// <summary>So lange bauen die Förmlinge am Probehaus, bevor das Bild erscheint; "-- --bautage=4" zeigt es fertig.</summary>
    public static float DemoBuildDays => Switches.Number("--bautage") ?? 1.5f;
    /// <summary>"-- --boote": nach der Ankunft ein Boot am nächsten Ufer mit Holz daneben (zum Ansehen, ADR 0015).</summary>
    public static bool DemoBoat => Switches.Has("--boote");

    /// <summary>Uhrzeit der Ankunft; "-- --uhr=6" für Bildprüfungen bei Sonnenaufgang.</summary>
    public static double StartHour => Switches.Number("--uhr") ?? StartWorld.StartHour;

    /// <summary>"-- --tag=30": so viele Tage länger Vorlauf, z. B. um Herbst (Tag 30–44) oder Winter (45–59) zu sehen.</summary>
    public static float ExtraDays => Switches.Number("--tag") ?? 0f;

    /// <summary>"-- --alles-sichtbar": nach der Ankunft ist die ganze Welt bekannt (kein Nebel des Unbekannten, für Bildprüfungen).</summary>
    public static bool RevealAll => Switches.Has("--alles-sichtbar");

    public static float WarmupDays(Simulation sim) => Quick ? 8 : WarmupYears * sim.World.Calendar.DaysPerYear;

    /// <summary>
    /// Ereignis-Log in rollenden Dateien unter user://logs (kringelheim.log, ältere als kringelheim.1.log …;
    /// höchstens 8 Dateien zu 4 MB). "-- --log=aus" schaltet es ab.
    /// </summary>
    public static Sim.Core.RollingFileLog? LogFile { get; private set; }

    private static void AttachLog(Simulation sim)
    {
        if (Switches.Text("--log") == "aus") return;
        LogFile ??= new Sim.Core.RollingFileLog(ProjectSettings.GlobalizePath("user://logs"));
        sim.World.Log.Sink = LogFile;
        LogFile.WriteLine($"=== Kringelheim, Sitzung {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}, Seed {sim.World.Seed}, Welt {sim.World.Terrain.Width}×{sim.World.Terrain.FieldCount / sim.World.Terrain.Width}{(sim.World.Kind == WorldKind.Clearing ? ", Teststand Lichtung" : "")}{(LoadPath != null ? $", geladen aus {System.IO.Path.GetFileName(LoadPath)}, Tick {sim.World.Tick}" : "")} ===");
    }

    /// <summary>"-- --lichtung": statt der Insel der Teststand „Lichtung“ (M1): kleine Waldlichtung, Spielfigur, ein Förmling, Vorrat an Ästen und Feldsteinen.</summary>
    public static bool Clearing => Switches.Has("--lichtung") || Round;
    /// <summary>"-- --runde": die Lichtung um 17 Uhr mit fünf Förmlingen und brennendem Feuer (Plan Beziehungen, Schritt 1).</summary>
    public static bool Round => Switches.Has("--runde") || StarProbe != null || TalkProbe;
    /// <summary>"-- --gespraech": die Runde in dem Moment, in dem zwei am Feuer miteinander reden (Plan Beziehungen, Schritt 3).</summary>
    public static bool TalkProbe => Switches.Has("--gespraech");
    /// <summary>"-- --stern=gefuehl|vermutung|liste": die Runde mit vorgegebenen Beziehungen, zum Ansehen des Sterns im Infofenster.</summary>
    public static string? StarProbe => Switches.Text("--stern");

    public static Simulation Build(float? warmupDays = null)
    {
        Progress = 0;
        LoadedGame = null;
        if (LoadPath != null) return LoadSaved(LoadPath);
        if (Round) return BuildRound();
        if (Clearing) return BuildClearing();
        var sim = StartWorld.Create(demoBuildings: Houses);
        // Vorlauf bis zum Morgen (9 Uhr) des Ankunftstags
        long ticks = StartWorld.WarmupTicks(sim.World.Calendar, (warmupDays ?? WarmupDays(sim)) + ExtraDays, StartHour);
        if (!Houses && !RoofProbe && !WallProbe) sim = LoadPrepared(sim, ticks);
        AttachLog(sim);
        if (RoofProbe) Sim.Bauen.DemoBuildings.BuildShapes(sim.World, new Sim.Core.SimRandom(Seed + 81));
        if (WallProbe) Sim.Bauen.DemoBuildings.BuildWallSample(sim.World, new Sim.Core.SimRandom(Seed + 82));
        for (long i = sim.World.Tick; i < ticks; i++)
        {
            sim.Step();
            if (i % 500 == 0) Progress = (float)i / ticks;
        }
        if (!ObserverOnly)
        {
            SimulationSetup.Arrive(sim);
            // Wie auf der Lichtung: Das Dorf sammelt Äste und Feldsteine, sonst hat eine frei gebaute Feuerstelle nichts zu brennen
            var w = sim.World;
            w.Village.SetGatherGoal(w, "aeste", Sim.Auswertung.Lichtung.BranchTarget);
            w.Village.SetGatherGoal(w, "feldstein", Sim.Auswertung.Lichtung.StoneTarget);
        }
        if (DemoFarms && sim.World.Village.HasArrived)
        {
            // ein paar Äcker nah am Lager, dann zwei Tage arbeiten lassen
            var w = sim.World;
            var store = w.Terrain.CoordOf(w.Village.StorageFields[0]);
            foreach (int f in Enumerable.Range(0, w.Terrain.FieldCount).Where(i => w.Village.Known[i] && !w.Village.Storage[i])
                         .OrderBy(i => w.Terrain.CoordOf(i).DistanceTo(store)).Skip(2).Take(10))
                w.Village.PlanFarm(w, f, "wildgetreide", 3);
            for (int i = 0; i < 2 * w.Calendar.TicksPerDay; i++) sim.Step();
        }
        if (DemoBuild && sim.World.Village.HasArrived)
        {
            // ein kleines Haus neben dem Lager planen und anderthalb Tage bauen lassen
            var w = sim.World;
            var c = w.Terrain.CoordOf(w.Village.StorageFields[0]);
            var (x, y) = new Sim.Welt.HexCoord(c.Q + 2, c.R).Center();
            var mat = Sim.Bauen.MaterialCatalog.Get("holz")!;
            w.Building.PlanWall(w, (x, y), (x + 1f, y + 0.4f), mat, 3);
            if (w.Building.Sites.Count > 0)
            {
                var site = w.Building.Sites[^1];
                // nur Boden, Wände und Tür: das Dach plant sich selbst, sobald der Umriss geschlossen ist
                foreach (var k in Sim.Bauen.BuildSite.RectangleRoom(0, 0, 4, 3, roof: false)) w.Building.PlanPart(w, site, k, mat, 3);
                // Holz daneben, damit das Probehaus auch in einem kurzen Vorlauf fertig wird
                if (DemoBuildDays > 2f) w.Stacks.Put(site.WorkField(w.Terrain, new Sim.Bauen.PartKey(Sim.Bauen.PartKind.Floor, 2, 4)), Sim.Dorf.GoodsCatalog.Get("holz"), 60);
            }
            for (int i = 0; i < (int)(DemoBuildDays * w.Calendar.TicksPerDay); i++) sim.Step();
        }
        if (DemoBoat && sim.World.Village.HasArrived)
        {
            // Boot am Ufer, das dem Lager am nächsten liegt, mit Holz daneben; zwei Tage bauen und fischen lassen
            var w = sim.World;
            var t = w.Terrain;
            var store = t.CoordOf(w.Village.StorageFields[0]);
            int dock = Enumerable.Range(0, t.FieldCount).Where(i => Sim.Dorf.Boat.IsShore(w, i))
                .OrderBy(i => t.CoordOf(i).DistanceTo(store)).DefaultIfEmpty(-1).First();
            if (dock >= 0)
            {
                w.Village.Reveal(t, dock, 10);
                w.Stacks.Put(dock, Sim.Dorf.GoodsCatalog.Get("holz"), 10);
                w.Village.PlanBoat(w, dock, 3);
                for (int i = 0; i < 4 * w.Calendar.TicksPerDay; i++) sim.Step();
            }
        }
        // Die Probeläufe oben laufen ganze und halbe Tage weiter ("--bauen" anderthalb Tage): bis zur gewünschten
        // Uhrzeit weiterlaufen lassen, sonst landet z. B. "--bauen --uhr=12" um 00:00 Uhr.
        int perDay = sim.World.Calendar.TicksPerDay;
        long wanted = (long)(StartHour / 24.0 * perDay) % perDay;
        for (long i = ((wanted - sim.World.Tick % perDay) % perDay + perDay) % perDay; i > 0; i--) sim.Step();
        if (RevealAll && sim.World.Village.HasArrived)
            sim.World.Village.Reveal(sim.World.Terrain, sim.World.Village.StorageFields[0], Width + Depth);
        Progress = 1;
        return sim;
    }

    /// <exception cref="SnapshotMismatchException">Der Spielstand lässt sich nicht übernehmen; die Meldung ist für den Spieler.</exception>
    private static Simulation LoadSaved(string path)
    {
        using var file = System.IO.File.OpenRead(path);
        var (sim, _, game) = SaveGame.Read(file);
        LoadedGame = game;
        AttachLog(sim);
        Progress = 1;
        return sim;
    }

    /// <summary>Fertig gerechnete Startwelt; liegt nur in der exportierten Datei (tools/export-windows.sh), nicht im Repo.</summary>
    private const string PreparedPath = "res://startwelt.bin";

    /// <summary>
    /// Setzt die beigelegte Startwelt ein, wenn sie nicht hinter dem gewünschten Zeitpunkt liegt. Fehlt sie (im Editor) oder
    /// passt sie nicht, kommt eine frische Welt zurück und der Vorlauf wird gerechnet. "-- --vorlauf-rechnen" erzwingt das.
    /// </summary>
    private static Simulation LoadPrepared(Simulation fresh, long ticks)
    {
        long prepared = StartWorld.WarmupTicks(fresh.World.Calendar, WarmupYears * fresh.World.Calendar.DaysPerYear, StartWorld.StartHour);
        if (ticks < prepared || Switches.Has("--vorlauf-rechnen") || !FileAccess.FileExists(PreparedPath)) return fresh;
        try
        {
            using var file = new System.IO.MemoryStream(FileAccess.GetFileAsBytes(PreparedPath));
            WorldSnapshot.Load(fresh, file);
            GD.Print($"Startwelt geladen: Tick {fresh.World.Tick}");
            return fresh;
        }
        catch (System.Exception e)
        {
            // Ein halb geladener Stand ist unbrauchbar: neu anlegen und rechnen
            GD.PushWarning($"Startwelt passt nicht, der Vorlauf wird gerechnet: {e.Message}");
            return StartWorld.Create();
        }
    }

    /// <summary>Teststand „Runde am Feuer“; "--uhr=H" lässt sie bis dahin laufen (Vorgabe 17 Uhr).</summary>
    private static Simulation BuildRound()
    {
        var (sim, _) = Sim.Auswertung.Runde.Create(Seed, TicksPerSecond);
        AttachLog(sim);
        float until = Switches.Number("--uhr") ?? 0f;
        while (sim.World.TimeOfDay * 24f < until) sim.Step();
        if (TalkProbe)
            for (int i = 0; i < sim.World.Calendar.TicksPerDay && !sim.World.Village.Members.Exists(m => m.Seat >= 0 && m.Talk is { } t && sim.World.Tick < t.Until - 10); i++) sim.Step();
        if (StarProbe != null)
        {
            Sim.Auswertung.Runde.GiveProfiles(sim.World);
            sim.Step(); // gemeldete Begegnungen kommen erst im nächsten Tick an
        }
        Progress = 1;
        return sim;
    }

    /// <summary>Teststand „Lichtung“ ohne Vorlauf; "--tag=N" lässt die Förmlinge vorher N Tage sammeln, "--uhr=H" setzt die Uhrzeit.</summary>
    private static Simulation BuildClearing()
    {
        var sim = Sim.Auswertung.Lichtung.Create(Seed, TicksPerSecond);
        if (!Switches.Has("--ohne-tiere")) Sim.Auswertung.Lichtung.AddAnimals(sim, Seed);
        // "-- --feuerstelle": Feuerstelle neben dem Lager, wie frei gebaut (ADR 0026); abends zünden die Förmlinge sie an
        if (Switches.Has("--feuerstelle")) Sim.Auswertung.Lichtung.BuildFireplace(sim.World);
        // "-- --toepferei": Lehmplatz am Teich, Töpfertisch und Feuerstelle neben dem Lager, Äste im Lager; mit --tag=N töpfern die Förmlinge N Tage
        if (Switches.Has("--toepferei"))
        {
            sim.World.Stacks.Put(sim.World.Village.StorageFields[0], Sim.Dorf.GoodsCatalog.Get("aeste"), 60f);
            Sim.Auswertung.Toepferei.Build(sim.World, forceClay: true);
        }
        AttachLog(sim);
        // "-- --kochen" (mit --feuerstelle): 10 Fisch ins Lager, das Feuer brennt von Anfang an; dann geht die Spielfigur hin und
        // legt 5 davon zum Braten ans Feuer (M1 Schritt 5)
        bool kochen = Switches.Has("--kochen") && Switches.Has("--feuerstelle");
        if (kochen) sim.World.Stacks.Put(sim.World.Village.StorageFields[0], Sim.Dorf.GoodsCatalog.Get("fisch"), 10f);
        var fires = sim.Systems.OfType<Sim.Bauen.FireSystem>().FirstOrDefault();
        bool sent = false, cooking = false;
        // "-- --treffpunkt" (mit --feuerstelle): Das Feuer wird im Vorlauf aus dem Lager versorgt (wie es die Spielfigur täte),
        // damit es abends brennt (M1 Schritt 6)
        bool treffpunkt = Switches.Has("--treffpunkt") && Switches.Has("--feuerstelle");
        // "-- --glut" (mit --treffpunkt): in den letzten 5 Stunden des Vorlaufs nicht mehr nachlegen, damit das Feuer zur
        // Startzeit nur noch glüht (Bildprüfung der Glut)
        long stopFeeding = Switches.Has("--glut") ? (long)(5.0 / 24.0 * sim.World.Calendar.TicksPerDay) : 0;
        long ticks = (long)((ExtraDays + StartHour / 24.0) * sim.World.Calendar.TicksPerDay);
        for (long i = 0; i < ticks; i++)
        {
            sim.Step();
            if (i % 500 == 0) Progress = (float)i / ticks;
            if ((treffpunkt || kochen) && fires != null && ticks - i > stopFeeding)
                foreach (var burning in fires.Fires)
                    if (burning.Fuel < 3f)
                    {
                        var w = sim.World;
                        var aeste = Sim.Dorf.GoodsCatalog.Get("aeste");
                        float got = w.Stacks.Take(w.Village.StorageFields[0], aeste, 10f);
                        if (got < 10f) { w.Stacks.Put(w.Village.StorageFields[0], aeste, 10f - got); got += w.Stacks.Take(w.Village.StorageFields[0], aeste, 10f - got); } // Teststand: notfalls nachfüllen
                        fires.Kindle(w, w.Building.SpotById(burning.SpotId)!, got);
                    }
            if (kochen && fires?.Fires.FirstOrDefault(x => x.Lit) is { } fire)
            {
                var w = sim.World;
                if (!sent || (cooking && w.Village.Player is { MoveOrder: < 0, Field: int pf } && w.Terrain.CoordOf(pf).DistanceTo(w.Terrain.CoordOf(fire.Field)) > 1)) { Sim.Lebewesen.CreatureSystem.OrderMove(w, fire.Field); sent = true; } // bleibt am Feuer
                else if (!cooking && w.Village.Player is { Field: int at } && w.Terrain.CoordOf(at).DistanceTo(w.Terrain.CoordOf(fire.Field)) <= 1)
                {
                    float got = w.Stacks.Take(w.Village.StorageFields[0], Sim.Dorf.GoodsCatalog.Get("fisch"), 5f);
                    fires.StartCooking(w, fire.SpotId, Sim.Bauen.RecipeCatalog.Get("fisch_braten")!, got);
                    cooking = true;
                }
            }
        }
        Progress = 1;
        return sim;
    }
}
