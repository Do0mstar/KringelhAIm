using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Angelsteg: erkennen und benutzen (ADR 0027).</summary>
public class StegTests
{
    /// <summary>Uferfeld, die zwei Teichfelder in gerader Linie dahinter und die Mitte des letzten (m ab dem Uferfeld).</summary>
    private static (World W, int[] Fields, Vector3 End) Pond(World w)
    {
        var t = w.Terrain;
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (!w.Building.CanPlanForms(w, i)) continue;
            for (int d = 0; d < 6; d++)
            {
                int a = t.NeighborIndices[i * 6 + d], b = a < 0 ? -1 : t.NeighborIndices[a * 6 + d];
                if (b >= 0 && w.Ecology.WaterDepth[a] > 0.1f && w.Ecology.WaterDepth[b] > 0.1f) return (w, new[] { i, a, b }, BuildingState.OffsetOf(t, i, b));
            }
        }
        throw new InvalidOperationException("kein Teich");
    }

    private static List<CraftPart> Jetty(Vector3 end, float from)
    {
        var along = Vector3.Normalize(end);
        return WalkFinderTests.Deck(1, along * from + Vector3.UnitY * 0.12f, along * (end.Length() + 0.3f) + Vector3.UnitY * 0.12f);
    }

    [Fact]
    public void VomUferBisUeberTiefesWasser_IstEinAngelsteg_AmEndeWirdGeangelt()
    {
        var (w, fields, end) = Pond(Lichtung.Create(1).World);
        var site = w.Building.CommitCraft(w, fields[0], fields, Jetty(end, 0.7f))!;
        var spot = Assert.Single(site.Spots);
        Assert.Equal((SpotKind.Jetty, fields[2]), (spot.Kind, spot.Field));
        Assert.Equal(0.5f, spot.Shape.Size);
        Assert.True(Vector3.Distance(spot.Shape.Center, end) < 0.6f);
        // Blick hinaus aufs Wasser, in Richtung des Stegs
        var look = new Vector3(MathF.Cos(spot.Shape.Angle), 0, MathF.Sin(spot.Shape.Angle));
        Assert.True(Vector3.Dot(look, Vector3.Normalize(end)) > 0.9f, $"{look} statt {Vector3.Normalize(end)}");
    }

    [Fact]
    public void OhneVerbindungZumUfer_NurEinHinweis()
    {
        var (w, fields, end) = Pond(Lichtung.Create(1).World);
        var (spots, hints) = BuildingState.FindSpots(w, fields[0], fields, Jetty(end, 3.5f));
        Assert.Empty(spots);
        Assert.Contains("Ufer", Assert.Single(hints).Text);
    }

    [Fact]
    public void ImFlachenWasser_IstEsKeinAngelsteg()
    {
        var (w, fields, end) = Pond(Lichtung.Create(1).World);
        foreach (int f in fields.Skip(1)) w.Ecology.WaterDepth[f] = 0.2f;
        Assert.Empty(BuildingState.FindSpots(w, fields[0], fields, Jetty(end, 0.7f)).Spots);
    }

    [Fact]
    public void Foermlinge_AngelnAmSteg_UndHabenSpass()
    {
        var sim = Lichtung.Create(1);
        var (w, fields, end) = Pond(sim.World);
        foreach (var g in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, g.Good.Id, 0);
        var site = w.Building.CommitCraft(w, fields[0], fields, Jetty(end, 0.7f))!;
        foreach (var m in w.Village.Members) CreatureSystem.Remember(w, m, site);
        bool angled = false, fun = false;
        for (int i = 0; i < w.Calendar.TicksPerDay * 3 && !fun; i++)
        {
            sim.Step();
            angled |= w.Village.Members.Any(m => m.AtSpot && m.Action == ActionKind.Gather && m.Field == fields[2] && m.Carried?.Id == "fisch");
            fun = w.Village.Members.Any(m => m.LastFun == Dorf.FunKind.Angled);
        }
        Assert.True(angled, "niemand angelt am Steg");
        Assert.True(fun, "kein voller Fang");
    }
}
