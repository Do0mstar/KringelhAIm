using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Kringelheim.Sim.Core;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf für den Spielstand ("-- --lichtung --bauphysik=speichern:N"): baut etwas aus allen Sorten (Äste mit
/// Gliedern im Boden, gebundener Querast, Lehm auf Stöcken, Laubfläche, Steine), macht es fertig, speichert, stellt den Bau aus dem
/// Gespeicherten neu hin und vergleicht. 1 gebaut, 2 fertig, 3 aus dem Spielstand, 4 weitergebaut. "=speichern:99:datei" legt
/// vor Schritt 2 einen richtigen Spielstand an ("--laden=neuester" öffnet ihn), "=speichern:99:wechsel" lädt ihn gleich im Spiel.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> SpeichernScript()
    {
        _scriptMouse = ScreenOf(new Vector3(0, 0, 2.2f));
        yield return 0.3;
        // zwei Äste, 30 cm im Boden, darüber gebunden ein dritter
        var posts = new List<Piece>();
        foreach (float x in new[] { -0.8f, 0.8f })
        {
            var p = MakeBranch(new Random(x < 0 ? 3 : 7));
            p.Kind = "ast";
            var up = Vector3.Up;
            AddFixed(p, new Transform3D(new Basis(up, Vector3.Left, Vector3.Back), new Vector3(x, FloorLift + p.Length / 2f - 0.3f, -0.9f)), freeze: false);
            (p.Stuck, p.BuriedSign, p.Axis0, p.Hole, p.Depth) = (true, -1, up, PhysOrigin + new Vector3(x, FloorLift, -0.9f), 0.3f);
            EndBody(p, -1).CollisionMask = PieceLayer;
            UpdateHole(p);
            posts.Add(p);
        }
        var bar = MakeBranch(new Random(21));
        AddFixed(bar, new Transform3D(Basis.Identity, new Vector3(0, 1.1f, -0.9f + 0.09f)), freeze: false);
        foreach (var p in posts)
            if (ClosestBind(bar, p) is { } b) Bind(bar, p, b.Pa, b.Pb, b.AxA, b.AxB);
        // Rost aus Stöcken am Boden, darauf Lehm
        for (int i = 0; i < 6; i++)
            AddFixed(MakeStick(new Random(700 + i)), new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), new Vector3(-0.9f + 0.12f * i, 0.1f, 0.5f)), freeze: false);
        for (int i = 0; i < 3; i++)
            AddFixed(MakeStone(new Random(50 + i), new Color(StoneColors[i])), new Transform3D(Basis.Identity, new Vector3(0.3f + 0.45f * i, 0.2f, 1.0f)), freeze: false);
        for (int i = 0; i < 6; i++)
            AddFixed(MakeLeaves(new Random(100 + i)), new Transform3D(new Basis(Vector3.Up, 0.2f * i), new Vector3(0.4f + i % 3 * 0.3f, 0.15f, i / 3 * 0.3f)), freeze: false);
        yield return 3.0;
        ToggleBrush();
        BeginStroke(false);
        for (float x = -0.9f; x <= -0.3f; x += 0.07f)
            for (float z = 0.35f; z <= 0.65f; z += 0.07f) { _scriptMouse = ScreenOf(new Vector3(x, 0.14f, z)); yield return 0.017; }
        PutBrushAway();
        yield return 2.0;
        // gestreutes Laub mit dickerer Schicht
        ToggleLeafBrush();
        HandleLeafBrush(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
        for (int i = 0; i < 40; i++) { _scriptMouse = ScreenOf(new Vector3(-0.2f, FloorLift, -0.2f)); yield return 0.03; }
        EndLeafStroke();
        PutBrushAway();
        _scriptMouse = ScreenOf(new Vector3(0, 0, 2.2f));
        yield return 2.0;
        StepDone("gebaut");
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        yield return 0.5;
        if (_bpScriptArg is "datei" or "wechsel")
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string path = SaveStore.Save(this);
            GD.Print($"MESSUNG-SPEICHERN datei: {new FileInfo(path).Length / 1024} KB in {clock.ElapsedMilliseconds} ms, {path}");
            if (_bpScriptArg == "wechsel")
            {
                // wie der Knopf „Laden“ mitten im Bauen
                StartBauPhysik(_stands[^1].Field);
                yield return 1.0;
                Leave();
                WorldBuilder.LoadPath = path;
                GetTree().ChangeSceneToFile("res://scenes/Boot.tscn");
                yield break;
            }
        }
        StepDone("fertig");

        var stand = _stands[^1];
        var before = Look(stand);
        GD.Print($"MESSUNG-SPEICHERN gebaut: {before}");
        using var file = new MemoryStream();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        SaveTo(file, DateTime.Now);
        long wrote = watch.ElapsedMilliseconds;
        watch.Restart();
        SaveTo(new MemoryStream(), DateTime.Now);
        GD.Print($"MESSUNG-SPEICHERN geschrieben: {file.Length / 1024} KB in {wrote} ms, noch einmal {watch.ElapsedMilliseconds} ms");
        file.Position = 0;
        watch.Restart();
        var (_, info, game) = SaveGame.Read(file);
        GD.Print($"MESSUNG-SPEICHERN gelesen: {info.Villagers} Förmlinge, Bauten {game.Length / 1024} KB, {watch.ElapsedMilliseconds} ms");
        var at = Places(stand);
        stand.Bodies.Free();
        stand.View.Free();
        _stands.Clear();
        WorldBuilder.LoadedGame = game;
        watch.Restart();
        LoadBuilds();
        GD.Print($"MESSUNG-SPEICHERN hingestellt: {watch.ElapsedMilliseconds} ms");
        if (_stands.Count != 1) { GD.Print("MESSUNG-SPEICHERN FEHLER: Bau fehlt"); yield break; }
        var after = Look(_stands[0]);
        var there = Places(_stands[0]);
        float off = at.Count == there.Count ? at.Zip(there).Max(x => x.First.DistanceTo(x.Second)) : float.PositiveInfinity;
        GD.Print($"MESSUNG-SPEICHERN {(before == after && off < 0.001f ? "gut" : "FEHLER")}: Körper versetzt um {off * 1000:0.000} mm{(before == after ? "" : "; jetzt " + after)}");
        yield return 1.0;
        StepDone("aus dem spielstand");

        StartBauPhysik(_stands[0].Field);
        at = _pieces.SelectMany(BodiesOf).Select(b => b.GlobalPosition).ToList();
        yield return 3.0;
        there = _pieces.SelectMany(BodiesOf).Select(b => b.GlobalPosition).ToList();
        GD.Print($"MESSUNG-SPEICHERN weitergebaut: {_pieces.Count} Teile, {_lashings.Count} Bindungen, größte Bewegung {(at.Count == there.Count ? at.Zip(there).Max(x => x.First.DistanceTo(x.Second)) * 100 : -1):0.0} cm, erkannt {_spots.Count}");
        // ein Bündel aus der Fläche ziehen: dafür braucht es sein eigenes Bild
        if (_pieces.FirstOrDefault(p => p.Thatch is { Shingles.Count: > 1 }) is { } roof && PullShingle(roof, roof.Body.GlobalPosition) is { } leaf)
            GD.Print($"MESSUNG-SPEICHERN Bündel herausgezogen: Bild {(IsInstanceValid(leaf.View) && leaf.View.Visible ? "da" : "FEHLER fehlt")}");
        yield return 1.0;
        // mitten im Bauen speichern: der Baumodus geht danach weiter
        SaveTo(new MemoryStream(), DateTime.Now);
        GD.Print($"MESSUNG-SPEICHERN im Baumodus gespeichert: {(BauPhysikAktiv ? $"Baumodus offen, {_pieces.Count} Teile" : "FEHLER Baumodus zu")}");
        yield return 1.0;
        StepDone("weitergebaut");

        List<Vector3> Places(Stand s) => s.Pieces.SelectMany(BodiesOf).Select(b => b.GlobalPosition - s.Phys).ToList();
        string Look(Stand s) => $"{s.Pieces.Count} Teile, {s.Pieces.Sum(p => BodiesOf(p).Count())} Körper, {s.Pieces.Sum(p => BodiesOf(p).Sum(b => b.GetChildren().OfType<CollisionShape3D>().Count()))} Formen, "
            + $"{s.Pieces.Sum(p => BodiesOf(p).Sum(b => b.Mass)):0.00} kg, {s.Pieces.Count(p => p.Stuck && p.HoleMark != null)} stecken, {s.Lashings.Count} Bindungen, {s.Pieces.Count(p => p.Chain != null)} Ketten, "
            + $"Lehm {s.Pieces.Sum(p => p.Clay?.Cells.Count ?? 0)} Zellen {s.Pieces.Sum(p => p.Clay?.Anchors.Count ?? 0)} Haftstellen, Laub {s.Pieces.Count(p => p.Thatch != null)} Flächen {s.Pieces.Sum(p => p.Thatch?.Shingles.Count ?? 0)} Bündel {s.Pieces.Sum(p => p.Thatch?.Shingles.Sum(x => x.Fill) ?? 0):0.0} Lagen, "
            + $"{s.Pieces.Sum(p => BodiesOf(p).Sum(b => b.GetCollisionExceptions().Count(IsInstanceValid)))} Ausnahmen, {s.View.GetChildCount()} Bilder, {s.Pieces.Sum(p => p.View.GetChildren().OfType<MeshInstance3D>().Sum(m => Enumerable.Range(0, m.Mesh.GetSurfaceCount()).Sum(i => m.Mesh is ArrayMesh a ? a.SurfaceGetArrayLen(i) : 0)))} Ecken";
    }
}
