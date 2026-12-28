using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf für den Lehm ("-- --bauphysik=lehm"): Klumpen ziehen, Pinsel nehmen, eine Wand aus 10 Ästen und einen
/// Stockboden auf zwei Balken streichen (mit Stein darauf), den Boden der Fläche, dann Regen, Sturm und Umstoßen. Misst, ob es
/// geht: offene Strahlen durch die Wand, was sich beim Streichen bewegt, Gewicht, Regen, Brocken, Zeit. Kein Spieltest.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> LehmScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        var side = Flat(_cam.GlobalBasis.X).Normalized();
        var toCam = Flat(_cam.GlobalBasis.Z).Normalized();
        Vector3 At(float s, float y, float d) => side * s + Vector3.Up * y + toCam * d;
        const float WallD = -0.75f, FloorD = 0.6f; // Wand hinten, Boden vorn: der Boden verdeckt die Wand nicht

        // 1) Klumpen aus dem Baukasten ziehen und fallen lassen; dann die Kachel anklicken: Pinsel
        var slot = _kit.First(s => s.Art.Id == "lehm");
        var center = slot.Box.GetGlobalRect().GetCenter();
        var lump = TakeFromKit(slot, center, ScreenOf(At(0.9f, 0.4f, -0.6f)));
        yield return 0.4;
        ReleasePiece();
        var lumpFrom = lump != null ? LocalOf(lump) : Vector3.Zero;
        yield return 3.0;
        GD.Print($"MESSUNG-LEHM klumpen: {(lump != null ? $"{lump.Body.Mass:0.0} kg, nach dem fallen {Flat(LocalOf(lump) - lumpFrom).Length() * 100:0} cm gerollt, schläft {Asleep(lump)}, binden: „{SpaceAction(lump).Why}“" : "keiner")}");
        OnKitInput(slot, new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, GlobalPosition = center });
        OnKitInput(slot, new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, GlobalPosition = center });
        GD.Print($"MESSUNG-LEHM pinsel nach klick auf die kachel: {_brush}");
        StepDone("klumpen und pinsel");

        // 2) Wand: 10 Äste senkrecht nebeneinander (fest, wie eingegraben), 12 cm Abstand, an einer Stelle eine Lücke (überbrücken)
        var wall = new List<Piece>();
        for (int i = 0; i < 11; i++)
        {
            if (i == 4) continue;
            var st = MakeStick(new System.Random(500 + i));
            var basis = new Basis(Vector3.Up, side, Vector3.Up.Cross(side)).Orthonormalized(); // der Stock steht: seine Länge (x) nach oben
            AddFixed(st, new Transform3D(basis, At(-0.54f + 0.12f * i, st.Length / 2f, WallD)));
            wall.Add(st);
        }
        // Boden davor: zwei feste Balken quer auf 0,45 m, darauf 8 lose Stöcke
        var beams = new List<Piece>();
        foreach (float d in new[] { FloorD - 0.2f, FloorD + 0.2f })
        {
            var b = MakeStick(new System.Random(600 + (int)(d * 10)));
            AddFixed(b, new Transform3D(new Basis(side, Vector3.Up, side.Cross(Vector3.Up)).Orthonormalized(), At(0f, 0.45f, d)));
            beams.Add(b);
        }
        var deck = new List<Piece>();
        for (int i = 0; i < 8; i++)
        {
            var s = MakeStick(new System.Random(700 + i));
            AddFixed(s, new Transform3D(new Basis(toCam, Vector3.Up, toCam.Cross(Vector3.Up)).Orthonormalized(), At(-0.42f + 0.12f * i, 0.53f, FloorD)), freeze: false);
            deck.Add(s);
        }
        yield return 3.0;
        float OpenShare()
        {
            var space = _cam.GetWorld3D().DirectSpaceState;
            int open = 0, all = 0;
            for (float s = -0.5f; s <= 0.28f; s += 0.05f)
                for (float y = 0.1f; y <= 0.55f; y += 0.05f)
                {
                    var p = PhysOrigin + At(s, y, WallD);
                    all++;
                    if (space.Ray(p + toCam * 0.4f, p - toCam * 0.4f, PieceLayer) == null) open++;
                }
            return (float)open / all;
        }
        float openBefore = OpenShare();
        var before = _pieces.ToDictionary(p => p, LocalOf);

        // Wand streichen (Zeilen, von vorn)
        BeginStroke(false);
        for (float y = 0.08f; y <= 0.6f; y += 0.07f)
            for (float s = -0.54f; s <= 0.32f; s += 0.07f) // rechts bleibt ein Stück offen
            {
                _scriptMouse = ScreenOf(At(s, y, WallD + 0.06f));
                yield return 0.017;
            }
        EndStroke();
        yield return 2.0;
        var wallClay = _pieces.Where(p => p.Clay != null).ToList();
        GD.Print($"MESSUNG-LEHM wand: offene strahlen vorher {openBefore * 100:0} %, nachher {OpenShare() * 100:0} %; flächen {wallClay.Count}, zellen {wallClay.Sum(p => p.Clay!.Cells.Count)}, überbrückt {wallClay.Sum(p => p.Clay!.Cells.Values.Count(c => !c.Carried))}, haftstellen {wallClay.Sum(p => p.Clay!.Anchors.Count)}, kleckse {_drips.Count}");
        StepDone("wand", true);

        // Boden streichen (von oben)
        BeginStroke(false);
        for (float d = FloorD - 0.3f; d <= FloorD + 0.3f; d += 0.07f)
            for (float s = -0.5f; s <= 0.5f; s += 0.07f)
            {
                _scriptMouse = ScreenOf(At(s, 0.62f, d));
                yield return 0.017;
            }
        EndStroke();
        float moved = before.Where(kv => _pieces.Contains(kv.Key)).Select(kv => LocalOf(kv.Key).DistanceTo(kv.Value)).DefaultIfEmpty(0).Max();
        var floorClay = _pieces.Where(p => p.Clay != null && !wallClay.Contains(p)).ToList();
        GD.Print($"MESSUNG-LEHM boden: flächen {floorClay.Count}, zellen {floorClay.Sum(p => p.Clay!.Cells.Count)}, ebene oben {floorClay.Count(p => p.Body.GlobalBasis.Y.Y > 0.9f)}, haftstellen {floorClay.Sum(p => p.Clay!.Anchors.Count)}; beim streichen bewegt bis {moved * 100:0.0} cm");
        StepDone("boden gestrichen", true);
        yield return 2.0;
        var plate = floorClay.OrderByDescending(p => p.Clay!.Cells.Count).FirstOrDefault();
        float plateY0 = plate != null ? LocalOf(plate).Y : 0f;
        var stone = MakeStone(new System.Random(31), new Color(StoneColors[2]));
        AddFixed(stone, new Transform3D(Basis.Identity, At(0f, 0.95f, FloorD)), freeze: false);
        _allStillSince = -1;
        yield return 5.0;
        GD.Print($"MESSUNG-LEHM stein auf dem boden: stein {stone.Body.Mass:0} kg auf {LocalOf(stone).Y:0.00} m, fläche gesunken {(plate != null && _pieces.Contains(plate) ? (plateY0 - LocalOf(plate).Y) * 100 : -1):0.0} cm, haftstellen {floorClay.Where(_pieces.Contains).Sum(p => p.Clay!.Anchors.Count)}, deck noch oben {deck.Count(p => _pieces.Contains(p) && LocalOf(p).Y > 0.4f)}/8");
        StepDone("stein", true);

        // Boden der Fläche streichen, bis rund 10 m² beisammen sind (direkt auf Erde)
        // ein Nachbarfeld dazu, damit genug Boden da ist
        foreach (var nf in NeighborsOf(_bpField).ToList()) if (AddProblem(nf) == null) { AddField(nf); break; }
        yield return 0.5;
        BeginStroke(false);
        foreach (var fc in _fieldAt.Values.ToList())
        for (float x = fc.X - 1.5f; x <= fc.X + 1.5f; x += 0.15f)
            for (float z = fc.Z - 1.5f; z <= fc.Z + 1.5f; z += 0.15f)
            {
                if (!OnArea(new Vector3(x, 0, z), -0.1f)) continue;
                var at = new Vector3(x, fc.Y + 0.02f, z);
                float ss = at.Dot(side), dd = at.Dot(toCam);
                if (Mathf.Abs(ss) < 0.75f && dd > WallD - 0.25f && dd < FloorD + 0.45f) continue; // Wand und Boden auslassen
                _scriptMouse = ScreenOf(at);
                yield return 0.009;
            }
        EndStroke();
        yield return 3.0;
        GD.Print($"MESSUNG-LEHM fläche gesamt: {ClayArea():0.0} m² in {_pieces.Count(p => p.Clay != null)} flächen, kästen {_pieces.Where(p => p.Clay != null).Sum(p => p.Body.GetChildCount())}, teile {_pieces.Count}");
        // Leistung: 5 s, alles soll schlafen
        ProfReset();
        _prof = true;
        yield return 5.0;
        _prof = false;
        GD.Print($"MESSUNG-LEHM physik: unruhig {_restless}; schlafen {_pieces.Count(Asleep)}/{_pieces.Count}, lehm schläft {_pieces.Count(p => p.Clay != null && Asleep(p))}/{_pieces.Count(p => p.Clay != null)}; {ProfReport()}");
        var parts = CraftParts();
        GD.Print($"MESSUNG-LEHM craftparts: klumpen {parts.Count(p => p.Kind == CraftKind.Clay)}, flächen {parts.Count(p => p.Kind == CraftKind.ClayLayer)}, umriss {string.Join("/", parts.Where(p => p.Kind == CraftKind.ClayLayer).Select(p => p.Outline!.Count))} ecken");
        StepDone("leistung", true);

        // Kratzen: Umschalt + Rechtsklick an zwei Stellen am Boden
        int cells0 = _pieces.Where(p => p.Clay != null).Sum(p => p.Clay!.Cells.Count);
        float yaw0 = _rig.Yaw;
        _scriptMouse = ScreenOf(new Vector3(-0.9f, 0.02f, 0.3f));
        var scrape = new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, ShiftPressed = true, Position = _scriptMouse.Value, GlobalPosition = _scriptMouse.Value };
        GetViewport().PushInput(scrape, true);
        yield return 0.05;
        bool scraping = _scraping;
        GetViewport().PushInput(new InputEventMouseMotion { Relative = new Vector2(40, 0), Position = _scriptMouse.Value, GlobalPosition = _scriptMouse.Value }, true);
        foreach (var at in new[] { new Vector3(-0.9f, 0.02f, 0.3f), new Vector3(-0.8f, 0.02f, 0.3f) })
        {
            _scriptMouse = ScreenOf(at);
            yield return 0.05;
        }
        MouseEvent(MouseButton.Right, false);
        yield return 0.05;
        GD.Print($"MESSUNG-LEHM kratzen mit umschalt+rechts: kratzt {scraping}, danach {_scraping}, sicht gedreht {_rig.Yaw - yaw0:0}°, zellen {cells0} → {_pieces.Where(p => p.Clay != null).Sum(p => p.Clay!.Cells.Count)}");
        PutBrushAway();
        GD.Print($"MESSUNG-LEHM pinsel weggelegt: {!_brush}");
        yield return 1.0;

        // Regen 5 s: unter dem Boden trocken?
        _rainBtn.ButtonPressed = true;
        yield return 5.0;
        var u0 = At(-0.35f, 0, FloorD - 0.15f); var u1 = At(0.35f, 0, FloorD + 0.15f);
        GD.Print($"MESSUNG-LEHM regen 5 s: nass unter dem lehmboden {WetShare(new Vector2(Mathf.Min(u0.X, u1.X), Mathf.Min(u0.Z, u1.Z)), new Vector2(Mathf.Max(u0.X, u1.X), Mathf.Max(u0.Z, u1.Z))) * 100:0} %, auf dem ganzen feld {WetShare(new Vector2(-9, -9), new Vector2(9, 9)) * 100:0} %");
        _rainBtn.ButtonPressed = false;
        StepDone("regen");

        // Sturm
        int clay0 = _pieces.Count(p => p.Clay != null);
        _windBtn.ButtonPressed = true;
        while (_blowing) yield return 0.2;
        var (gone, mv, tilted, of) = LastWindResult;
        GD.Print($"MESSUNG-LEHM sturm: flächen {clay0} → {_pieces.Count(p => p.Clay != null)}, brocken {_pieces.Count(p => p.Kind == "lehmbrocken")}, weggeweht {gone}, verschoben {mv}, gekippt {tilted} von {of}");
        StepDone("sturm");

        // Umstoßen: die Wand los und oben anstoßen
        foreach (var p in wall.Where(_pieces.Contains)) { foreach (var b in BodiesOf(p)) b.Freeze = false; }
        yield return 0.1;
        foreach (var p in wall.Where(_pieces.Contains)) p.Body.ApplyImpulse(-toCam * 6f, Vector3.Up * 0.5f);
        yield return 4.0;
        GD.Print($"MESSUNG-LEHM umgestoßen: wand-flächen noch {wallClay.Count(_pieces.Contains)}, brocken {_pieces.Count(p => p.Kind == "lehmbrocken")} (zuletzt {LastCrumble.Chunks} brocken, {LastCrumble.Crumbs} krümel), teile {_pieces.Count}");
        StepDone("umgestoßen");
        yield return 5.0;
        GD.Print($"MESSUNG-LEHM danach: schlafen {_pieces.Count(Asleep)}/{_pieces.Count}");
        StepDone("ende");
    }
}
