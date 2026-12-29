using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf „-- --lichtung --bauphysik=ueber:N[:duenn][-offen]“: baut im Baumodus eine Brücke über ein Wasserfeld, von Land
/// zu Land, vergleicht die Auslastung mit der Simulation und schickt die Spielfigur hinüber. Mit „duenn“ brechen die Balken
/// unter ihr: Die Teile fallen, sie schwimmt ans Ufer, der Bau lässt sich wieder öffnen. 1 gebaut, 2 auf der Brücke oder
/// gebrochen, 3 am Ufer, 4 wieder geöffnet, 5 gespeichert. „offen“ dazu: Der Baumodus ist währenddessen offen.
/// </summary>
public partial class Observer
{
    /// <summary>Land, ein bis drei Wasserfelder, Land in gerader Linie; das schmalste Wasser, dann das nächste.</summary>
    private static (int From, int[] Waters, int To)? CrossingPlace(Sim.Core.World w)
    {
        var t = w.Terrain;
        int near = w.Village.Player?.Field ?? 0;
        (int, int[], int)? best = null;
        int bestD = int.MaxValue;
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (!w.Building.IsDryAndFree(w, i)) continue;
            for (int d = 0; d < 6; d++)
            {
                var wet = new List<int>();
                int n = t.NeighborIndices[i * 6 + d];
                while (n >= 0 && wet.Count < 3 && w.Ecology.WaterDepth[n] > 0.1f && w.Building.CanCraftOn(w, n)) { wet.Add(n); n = t.NeighborIndices[n * 6 + d]; }
                if (n < 0 || wet.Count == 0 || !w.Building.IsDryAndFree(w, n) || t.Layers[n] != t.Layers[i]) continue;
                int far = wet.Count * 1000 + t.CoordOf(near).DistanceTo(t.CoordOf(i));
                if (far < bestD) (bestD, best) = (far, (i, wet.ToArray(), n));
            }
        }
        return best;
    }

    private IEnumerable<double> UeberScript()
    {
        var w = _host.Sim.World;
        if (CrossingPlace(w) is not { } place) { GD.Print("MESSUNG-UEBER kein Wasserfeld zwischen zwei Landfeldern"); yield break; }
        bool thin = _bpScriptArg.Contains("duenn");
        yield return 0.3;
        foreach (int f in place.Waters) AddField(f);
        int middle = place.Waters[place.Waters.Length / 2];
        AddField(place.To);
        var c = FieldOffset(place.To) with { Y = 0 } / 2f; // Mitte des Wassers
        var along = c.Normalized();
        var side = along.Cross(Vector3.Up);
        Vector3 P(float x, float y, float z) => c + along * x + side * z + Vector3.Up * y;
        const float z0 = 0.3f, top = 0.12f;
        float half = 1.5f * place.Waters.Length + 0.4f;
        int bays = Mathf.CeilToInt(half * 2f / 1.95f);
        float bay = half * 2f / bays;
        var posts = new Dictionary<(int, int), Piece>();
        for (int i = 0; i <= bays; i++)
            for (int k = -1; k <= 1; k += 2)
            {
                var at = P(i * bay - half, 0, k * (z0 + 0.09f));
                float ground = GroundBelow(at + PhysOrigin + Vector3.Up * 2f) is { } g ? g - PhysOrigin.Y : 0f;
                float len = top + 0.05f - ground + 0.4f;
                var p = MakeStraight(len, 0.045f, i);
                AddFixed(p, new Transform3D(new Basis(Vector3.Up, along, Vector3.Up.Cross(along)), at with { Y = top + 0.05f - len / 2f }), freeze: false);
                Bury(p, new Buried(-1, Vector3.Up, at with { Y = ground } + PhysOrigin, 0.4f));
                posts[(i, k)] = p;
            }
        yield return 0.3;
        var beams = new List<Piece>();
        for (int i = 0; i < bays; i++)
            for (int k = -1; k <= 1; k += 2)
            {
                var b = MakeStraight(bay + 0.2f, thin ? 0.026f : 0.04f, i);
                if (SpanBetween(b, posts[(i, k)], P(i * bay - half, top, k * (z0 + 0.09f)), posts[(i + 1, k)], P((i + 1) * bay - half, top, k * (z0 + 0.09f)))) beams.Add(b);
                yield return 0.1;
            }
        // Bohlen lose darauf
        for (float x = -half; x <= half + 0.01f; x += 0.115f)
            AddFixed(MakeStraight(1.1f, 0.03f, _pieces.Count), new Transform3D(new Basis(side, Vector3.Up, side.Cross(Vector3.Up)), P(x, top + 0.09f, 0)), freeze: false);
        yield return 3.0;
        GD.Print($"MESSUNG-UEBER gebaut: wasserfelder {place.Waters.Length}, länge {half * 2f:0.0} m, stützweite {bay:0.0} m, balken {beams.Count}/{bays * 2}, starr {_rigid.Count}/{_pieces.Count}, auslastung bis {_frame.Values.Max(r => r.Use) * 100:0} %");

        // Baumodus: dieselben Regeln, einmal leer, einmal mit einem Förmling mitten auf dem ersten Balken
        var target = beams[0];
        var spot = At(target, Vector3.Zero) - PhysOrigin;
        Dictionary<int, float> Editor(bool loaded)
        {
            var (wood, members, ties, _, loads) = FrameInput();
            if (loaded) loads.Add(new(wood.IndexOf(target), 0f, Foermling.BodyWeight * 9.8f));
            var r = Sim.Bauen.FrameMath.Solve(members, ties, loads).Members;
            return beams.ToDictionary(b => b.Id, b => r[wood.IndexOf(b)].Use);
        }
        var (empty, full) = (Editor(false), Editor(true));
        int field = _bpField, before = _pieces.Count;
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        var site = w.Building.CraftAt(place.From)!;
        var simEmpty = w.Building.StrainOf(w, site);
        var simFull = w.Building.StrainOf(w, site, new System.Numerics.Vector3(spot.X, spot.Y, spot.Z));
        foreach (var b in beams)
            GD.Print($"MESSUNG-UEBER vergleich balken {b.Id}: leer baumodus {empty[b.Id] * 100:0} % welt {simEmpty[b.Id] * 100:0} %{(b == target ? $", mit förmling auf dem balken {full[b.Id] * 100:0} % / {simFull[b.Id] * 100:0} %" : "")}");
        GD.Print($"MESSUNG-UEBER weg: hin {w.Building.DeckBetween(place.From, place.Waters[0]) != null}, weiter {w.Building.DeckBetween(place.Waters[^1], place.To) != null}");
        StepDone("gebaut");

        foreach (var g in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, g.Good.Id, 0);
        var ada = w.Village.Player!;
        var water = InWorld(w, site, new System.Numerics.Vector3(c.X, 0, c.Z)) + _terrain.Position;
        _rig.MinSize = 1.2f;
        _rig.SetView(water, 2.6f, _rig.Yaw, _rig.Tilt);
        CreatureSystem.OrderMove(w, place.From);
        for (double t0 = Now; ada.Field != place.From && Now - t0 < 40;) { if (ada.MoveOrder < 0) CreatureSystem.OrderMove(w, place.From); yield return 0.05; }
        CreatureSystem.OrderMove(w, place.To);
        bool open = _bpScriptArg.Contains("offen"); // der Baumodus ist offen, während sie hinübergeht
        if (open) StartBauPhysik(field);
        bool over = false;
        float used = 0f;
        for (double t0 = Now; ada.Field != place.To && site.LastBreak == null && Now - t0 < 40;)
        {
            if (ada.MoveOrder < 0) CreatureSystem.OrderMove(w, place.To);
            if (w.Building.OnDeck(w, ada) is { } on) used = Mathf.Max(used, w.Building.StrainOf(w, site, on.At).Values.Max());
            if (!over && ada.Field == middle && ada.MoveProgressAt(1f) > 0.6f)
            {
                over = true;
                if (!thin && _bpScriptStep + 1 >= _bpScriptStop) { _host.Sim.Paused = true; break; }
            }
            yield return 0.02;
        }
        if (site.LastBreak is { } br)
        {
            yield return 0.5;
            var stand = StandAt(place.From);
            GD.Print($"MESSUNG-UEBER gebrochen: „{br.Why}“, {br.Parts.Count} teile, im bau {before} → {stand?.Pieces.Count ?? 0} (simulation {site.Parts.Count}), fallen {_falling.Sum(f => f.Parts.Count)}, bindungen {stand?.Lashings.Count}, ada auf feld {(place.Waters.Contains(ada.Field) ? "wasser" : ada.Field == place.From ? "ufer hier" : ada.Field == place.To ? "ufer drüben" : "anderswo")}");
            if (_bpScriptStep + 1 >= _bpScriptStop) _host.Sim.Paused = true;
        }
        StepDone(site.LastBreak == null ? "auf der brücke" : "gebrochen");
        if (open)
        {
            yield return 3.0;
            GD.Print($"MESSUNG-UEBER offen: baumodus {_bp != null}, {_pieces.Count} teile, starr {_rigid.Count}, bindungen {_lashings.Count}");
            FinishBauPhysik();
            while (_bp != null) yield return 0.1;
        }
        yield return 0.05;
        for (double t0 = Now; w.Ecology.WaterDepth[ada.Field] > 0.1f && Now - t0 < 30;) yield return 0.05;
        for (double t0 = Now; site.LastBreak == null && ada.Field != place.To && Now - t0 < 30;) yield return 0.05;
        GD.Print($"MESSUNG-UEBER ada: lebt {ada.Alive}, an land {w.Ecology.WaterDepth[ada.Field] <= 0.1f}, drüben {ada.Field == place.To}, größte auslastung unterwegs {used * 100:0} %, bruch {site.LastBreak != null}");
        StepDone("am ufer");
        yield return 7.0;
        var gone = site.LastBreak?.Parts ?? Array.Empty<int>();
        GD.Print($"MESSUNG-UEBER aufgeräumt: fallen noch {_falling.Count}");
        StartBauPhysik(field);
        yield return 0.2;
        var at0 = _pieces.ToDictionary(p => p, p => p.Body.GlobalPosition);
        yield return 2.0;
        GD.Print($"MESSUNG-UEBER wieder geöffnet: {_pieces.Count} teile, gebrochene darunter {_pieces.Count(p => gone.Contains(p.Id))}, größte bewegung {at0.Where(x => _pieces.Contains(x.Key)).Max(x => x.Key.Body.GlobalPosition.DistanceTo(x.Value)) * 100:0.0} cm");
        StepDone("wieder geöffnet");
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        var saved = PackGame().Builds.First(b => b.Site == site.Id);
        GD.Print($"MESSUNG-UEBER spielstand: {saved.Pieces.Count} teile, gebrochene darunter {saved.Pieces.Count(p => gone.Contains(p.Id))}");
        StepDone("gespeichert");
    }
}
