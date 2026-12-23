using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf „Steg“ ("-- --lichtung --bauphysik=steg:N", ADR 0027): 1 Steg vom Ufer bis in die Teichmitte gebaut
/// und übernommen, 2 die Spielfigur ist unterwegs darauf, 3 sie steht am Ende, 4 sie ist zurück an Land, 5 ein Förmling angelt am Ende.
/// Am besten --uhr=8 --tempo=4.
/// </summary>
public partial class Observer
{
    /// <summary>Uferfeld und die zwei Teichfelder in gerader Linie dahinter.</summary>
    private static (int Shore, int[] Water)? StegPlace(Sim.Core.World w)
    {
        var t = w.Terrain;
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (!w.Building.CanPlanForms(w, i)) continue;
            for (int d = 0; d < 6; d++)
            {
                int a = t.NeighborIndices[i * 6 + d], b = a < 0 ? -1 : t.NeighborIndices[a * 6 + d];
                if (b >= 0 && w.Ecology.WaterDepth[a] > 0.1f && w.Ecology.WaterDepth[b] > 0.1f) return (i, new[] { a, b });
            }
        }
        return null;
    }

    private IEnumerable<double> StegScript()
    {
        var w = _host.Sim.World;
        if (StegPlace(w) is not { } place) yield break;
        var end = FieldOffset(place.Water[1]) with { Y = 0 };
        var along = end.Normalized();
        var side = along.Cross(Vector3.Up);
        foreach (var g in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, g.Good.Id, 0); // Zeit zum Angeln
        yield return 0.3;
        foreach (int f in place.Water) if (!_bpFields.Contains(f)) AddField(f);
        void Rod(float len, float r, Vector3 mid, Vector3 dir, Vector3 up) =>
            AddFixed(MakeStraight(len, r, _pieces.Count), new Transform3D(new Basis(dir, up, dir.Cross(up)), mid), freeze: true);
        const float from = 0.7f, length = 2f;
        for (int n = 0; n < 3; n++)
        {
            for (int k = -3; k <= 3; k++) Rod(length, 0.045f, along * (from + length * (n + 0.5f)) + side * (k * 0.092f) + Vector3.Up * 0.12f, along, Vector3.Up);
            foreach (int s in new[] { -1, 1 }) Rod(1.5f, 0.05f, along * (from + length * (n + 1) - 0.15f) + side * (s * 0.4f) + Vector3.Down * 0.55f, Vector3.Up, along);
            Rod(1f, 0.045f, along * (from + length * (n + 1) - 0.15f) + Vector3.Up * 0.03f, side, Vector3.Up);
        }
        yield return 2.0;
        GD.Print($"MESSUNG-BAU erkannt: {string.Join(" | ", _spots.Select(Plaetze.Describe))}");
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        GD.Print($"MESSUNG-BAU steg: am ende {w.Building.DeckOn(place.Water[1])?.Points[0]}, vom ufer {w.Building.DeckBetween(place.Shore, place.Water[0])?.Points.Count} punkte");
        StepDone("gebaut");
        var ada = w.Village.Player!;
        _rig.Position = InWorld(w, _stands[0].Site, new System.Numerics.Vector3(end.X, 0, end.Z) * 0.6f) + _terrain.Position;
        _cam.Size = 3.2f;
        CreatureSystem.OrderMove(w, place.Water[1]);
        while (ada.PreviousField != place.Water[0] || ada.Field != place.Water[1]) yield return 0.02;
        if (_bpScriptStep + 1 >= _bpScriptStop) _host.Sim.Paused = true;
        StepDone("auf dem steg");
        while (ada.Field != place.Water[1] || ada.MoveProgressAt(1f) < 1f) yield return 0.05;
        yield return 0.3;
        if (_bpScriptStep + 1 >= _bpScriptStop) _host.Sim.Paused = true;
        StepDone("am ende");
        CreatureSystem.OrderMove(w, place.Shore);
        while (ada.Field != place.Shore) yield return 0.05;
        StepDone("zurück an land");
        Sim.Dorf.Foermling? angler = null;
        while ((angler = w.Village.Members.FirstOrDefault(m => m.AtSpot && m.MoveProgressAt(1f) >= 1f && m.Action == ActionKind.Gather)) == null) yield return 0.05;
        _cam.Size = 2.2f;
        yield return 0.6;
        GD.Print($"MESSUNG-BAU {angler.Name} {Thoughts.Explain(angler, w)}");
        if (_bpScriptStep + 1 >= _bpScriptStop) _host.Sim.Paused = true;
        StepDone("angelt");
        yield return 5.0;
    }
}
