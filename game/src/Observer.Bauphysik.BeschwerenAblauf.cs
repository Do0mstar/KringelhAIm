using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf "-- --bauphysik=beschweren": drei Sparrenpaare (fest), auf jedem ein Blätterbündel. Paar 1 und 2
/// liegen 30° schräg, 30 cm auseinander; Paar 3 waagrecht, 30 cm auseinander; Paar 4 waagrecht, 42 cm
/// auseinander (das Bündel liegt nur knapp auf). Auf Bündel 2 bis 4 kommt ein Stein. Dann die Windprobe bis zum Sturm: Bleiben die beschwerten Bündel liegen, fliegt das freie davon?
/// </summary>
public partial class Observer
{
    private IEnumerable<double> BeschwerenScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        var setups = new[]
        {
            (Z: -1.2f, Deg: 30f, Apart: 0.3f, Stone: false, Name: "frei 30°"),
            (Z: -0.6f, Deg: 30f, Apart: 0.3f, Stone: true, Name: "stein 30°"),
            (Z: 0.6f, Deg: 0f, Apart: 0.3f, Stone: true, Name: "stein flach"),
            (Z: 1.2f, Deg: 0f, Apart: 0.42f, Stone: true, Name: "stein flach knapp"),
        };
        var bundles = new List<Piece>();
        var stones = new List<Piece?>();
        int seed = 0;
        foreach (var s in setups)
        {
            var slope = new Basis(Vector3.Back, Mathf.DegToRad(s.Deg));
            var normal = slope * Vector3.Up;
            var mid = new Vector3(0, 0.8f, s.Z);
            foreach (float dz in new[] { -s.Apart / 2f, s.Apart / 2f })
                AddFixed(MakeStick(new System.Random(21 + seed++)), new Transform3D(slope, mid + new Vector3(0, 0, dz)));
            var leaves = MakeLeaves(new System.Random(501 + seed++));
            AddFixed(leaves, new Transform3D(slope * new Basis(Vector3.Up, Mathf.Pi / 2f), mid + normal * 0.08f), freeze: false);
            bundles.Add(leaves);
        }
        yield return 2.0;
        for (int i = 0; i < setups.Length; i++)
        {
            if (!setups[i].Stone) { stones.Add(null); continue; }
            var slope = new Basis(Vector3.Back, Mathf.DegToRad(setups[i].Deg));
            var st = MakeStone(new System.Random(31 + i), new Color(StoneColors[2]));
            AddFixed(st, new Transform3D(slope, LocalOf(bundles[i]) + slope * Vector3.Up * 0.2f), freeze: false);
            stones.Add(st);
        }
        yield return 3.0;
        var start = bundles.Select(LocalOf).ToList();
        string State() => string.Join(", ", setups.Select((s, i) => $"{s.Name} {Away(bundles[i], start[i]):0.00} m"));
        GD.Print($"MESSUNG-BESCHWEREN vor dem wind: steine {string.Join("/", stones.Where(x => x != null).Select(x => $"{x!.Body.Mass:0}"))} kg, bündel {bundles[0].Body.Mass:0.00} kg; schon verrutscht: {State()}");
        start = bundles.Select(LocalOf).ToList();
        _windBtn.ButtonPressed = true;
        int stage = -1;
        while (_blowing)
        {
            yield return 0.1;
            if (_windStage != stage && _windStage >= 0)
            {
                stage = _windStage;
                GD.Print($"MESSUNG-BESCHWEREN {Wind.Stages[stage].Name}: {State()}");
            }
        }
        GD.Print($"MESSUNG-BESCHWEREN nach dem sturm: {State()}; auf dem dach {string.Join("/", bundles.Select(b => _pieces.Contains(b) && LocalOf(b).Y > 0.5f))}");
        StepDone("sturm", true);
    }

    /// <summary>Wie weit das Teil von seinem Platz weg ist (99, wenn es ganz weg ist).</summary>
    private float Away(Piece p, Vector3 from) => _pieces.Contains(p) ? LocalOf(p).DistanceTo(from) : 99f;
}
