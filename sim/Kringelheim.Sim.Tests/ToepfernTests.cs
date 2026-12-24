using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Sim.Tests;

/// <summary>Töpfern (docs/plan-freies-basteln.md): Lehmufer, Lehmplatz, Töpfertisch, die Kette der Förmlinge, Trinken aus Schalen.</summary>
public class ToepfernTests
{
    /// <summary>Ein trockenes Feld am Teich der Lichtung, als Lehmufer gesetzt.</summary>
    private static (Simulation Sim, int Field) ClayBank(bool clay = true)
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        var t = w.Terrain;
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (w.Ecology.WaterDepth[i] > 0.01f || !w.Building.CanCraftOn(w, i)) continue;
            for (int d = 0; d < 6; d++)
            {
                int j = t.NeighborIndices[i * 6 + d];
                if (j < 0 || w.Ecology.WaterDepth[j] < 0.1f) continue;
                w.Building.SetClay(w, i, clay);
                return (sim, i);
            }
        }
        throw new InvalidOperationException("kein Ufer");
    }

    private static List<SpotShape> Spots(World w, int field, List<CraftPart> parts, SpotKind kind, out List<SpotHint> hints)
    {
        var (spots, h) = BuildingState.FindSpots(w, field, new[] { field }, parts);
        hints = h.Where(x => x.Kind == kind).ToList();
        return spots.Where(s => s.Kind == kind).ToList();
    }

    [Fact]
    public void Lehm_LiegtNurAnTrockenenUfern_UndNichtUeberall()
    {
        var w = SimulationSetup.CreateStandard(64, 64, 3, migration: false).World;
        var t = w.Terrain;
        var clay = Enumerable.Range(0, t.FieldCount).Where(i => w.Building.IsClay(w, i)).ToList();
        Assert.NotEmpty(clay);
        int shores = 0;
        for (int i = 0; i < t.FieldCount; i++)
        {
            bool shore = w.Ecology.WaterDepth[i] <= 0.05f && t.Layers[i] > Welt.TerrainGrid.WaterLayer
                && Enumerable.Range(0, 6).Select(d => t.NeighborIndices[i * 6 + d])
                    .Any(j => j >= 0 && (t.Layers[j] <= Welt.TerrainGrid.WaterLayer || w.Ecology.WaterDepth[j] > 0.05f || t.RiverBed[j]));
            if (shore) shores++;
            if (w.Building.IsClay(w, i)) Assert.True(shore, $"Feld {i} hat Lehm, liegt aber nicht trocken am Wasser");
        }
        Assert.InRange(clay.Count / (float)shores, 0.15f, 0.8f);
    }

    [Fact]
    public void StoeckeInReiheAmLehmufer_SindEinLehmplatz_MitTrittflaeche()
    {
        var (sim, field) = ClayBank();
        var w = sim.World;
        var pit = Assert.Single(Spots(w, field, Toepferei.Pit(w, field), SpotKind.ClayPit, out var hints));
        Assert.Equal(3, pit.Inside.Count);
        Assert.Empty(hints);
        // Die Mitte liegt auf der Landseite der Reihe, der Blick zeigt aufs Wasser
        var site = w.Building.CommitCraft(w, field, new[] { field }, Toepferei.Pit(w, field))!;
        Assert.True(Assert.Single(site.Spots).Footing);
    }

    [Fact]
    public void OhneTrittflaeche_TrotzdemLehmplatz_AberMitHinweis()
    {
        var (sim, field) = ClayBank();
        var w = sim.World;
        var pit = Assert.Single(Spots(w, field, Toepferei.Pit(w, field, footing: false), SpotKind.ClayPit, out var hints));
        Assert.Empty(pit.Inside);
        Assert.Contains("Trittfläche", Assert.Single(hints).Text);
    }

    [Fact]
    public void OhneLehmImBoden_KeinLehmplatz_SondernEinHinweis()
    {
        var (sim, field) = ClayBank(clay: false);
        var w = sim.World;
        Assert.Empty(Spots(w, field, Toepferei.Pit(w, field), SpotKind.ClayPit, out var hints));
        Assert.Contains("kein Lehm", Assert.Single(hints).Text);
    }

    [Fact]
    public void ZweiStoecke_FastEinLehmplatz()
    {
        var (sim, field) = ClayBank();
        var w = sim.World;
        Assert.Empty(Spots(w, field, Toepferei.Pit(w, field, sticks: 2), SpotKind.ClayPit, out var hints));
        Assert.Contains("noch ein Stock", Assert.Single(hints).Text);
    }

    private static int DryField(World w)
    {
        int home = w.Village.StorageFields[0];
        return Enumerable.Range(0, 6).Select(d => w.Terrain.NeighborIndices[home * 6 + d]).First(j => j >= 0 && w.Building.CanCraftOn(w, j));
    }

    [Fact]
    public void LehmklumpenAufDemTisch_IstEinToepfertisch()
    {
        var w = Lichtung.Create(1).World;
        int f = DryField(w);
        var table = Assert.Single(Spots(w, f, Toepferei.Workshop(), SpotKind.PotteryTable, out _));
        Assert.InRange(table.Size, 0.45f, 0.55f);
        Assert.Single(Spots(w, f, Toepferei.Workshop(), SpotKind.Fireplace, out _));
    }

    [Fact]
    public void KlumpenAmBoden_OderAufSchieferPlatte_NurHinweise()
    {
        var w = Lichtung.Create(1).World;
        int f = DryField(w);
        Assert.Empty(Spots(w, f, new List<CraftPart> { CraftPart.Clay(1, new Vector3(0, 0.12f, 0)) }, SpotKind.PotteryTable, out var low));
        Assert.Contains("Tisch", Assert.Single(low).Text);

        // Platte um 40° gekippt
        float a = 40f * MathF.PI / 180f;
        var slab = new CraftPart(2, CraftKind.Stone, new Vector3(0, 0.45f, 0), new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * 0.3f, new Vector3(0, 0, 0.3f), 0.05f, Array.Empty<CraftSegment>());
        var parts = new List<CraftPart> { slab, CraftPart.Clay(3, new Vector3(0, 0.45f + slab.Top - 0.45f + 0.12f, 0)) };
        // der Klumpen liegt mitten auf der Platte, also auf ihrer Mittelebene: nach oben verschoben, bis er sie berührt
        var lump = CraftPart.Clay(3, new Vector3(0, 0.45f + 0.05f / MathF.Cos(a) + 0.12f, 0));
        Assert.Empty(Spots(w, f, new List<CraftPart> { slab, lump }, SpotKind.PotteryTable, out var tilted));
        Assert.Contains("schief", Assert.Single(tilted).Text);
    }

    [Fact]
    public void Foermlinge_StechenLehm_FormenBrennenFuellen_OhneAuftrag()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        foreach (var g in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, g.Good.Id, 0);
        w.Stacks.Put(w.Village.StorageFields[0], GoodsCatalog.Get("aeste"), 60);
        var (pit, shop) = Toepferei.Build(w, forceClay: true);
        Assert.True(pit >= 0 && shop >= 0, $"Lehmplatz {pit}, Werkstatt {shop}");
        bool dug = false, formed = false, fired = false;
        var acts = new Dictionary<string, int>();
        for (int i = 0; i < w.Calendar.TicksPerDay * 6; i++)
        {
            sim.Step();
            foreach (var m in w.Village.Members) { string k = m.Name + ":" + m.Action + (m.Action == ActionKind.Potter ? "/" + m.PotteryStep : ""); acts[k] = acts.GetValueOrDefault(k) + 1; }
            dug |= w.Stacks.Total(w.Village.StorageFields, g => g.Id == "lehm") > 0f;
            formed |= w.Village.Vessels.Count > 0;
            fired |= w.Village.Vessels.Any(x => x.State == VesselState.Fired);
            if (w.Village.Vessels.Any(x => x.Water > 0.5f && w.Village.Storage[x.Field] && x.Carrier < 0)) break;
        }
        string Why() => string.Join("; ", w.Village.Vessels.Select(x => $"{x.State} {x.Burnt:0.00} auf {x.Field} von {x.Carrier}")) + " | Pläne " + string.Join(",", w.Village.Members.SelectMany(m => m.KnownSpots).Select(k => $"{k.Kind} {k.Usable}")) + " | Lehmplatz " + pit + " | " + string.Join(",", acts.OrderByDescending(a => a.Value).Select(a => a.Key + "=" + a.Value)) + " ";
        Assert.True(dug || formed, "kein Lehm gestochen: " + Why()
            + " | Feuer " + string.Join(",", w.Building.Fires.Select(f => $"{f.Field} {f.Fuel:0.0} {f.Lit}"))
            + " | " + string.Join(",", w.Village.Members.Select(m => $"{m.Name} {m.Action} {m.PotteryStep} {m.Field}"))
            + " | Werkstatt " + shop + " Lehm " + w.Stacks.Total(w.Village.StorageFields, g => g.Id == "lehm") + " gestochen " + w.Building.Spots.Where(s => s.Kind == SpotKind.ClayPit).Sum(s => s.Dug) + " | " + string.Join(" / ", w.Village.Chronicle.TakeLast(8).Select(e => e.Text)));
        Assert.True(formed, "keine Schale geformt");
        Assert.True(fired, "keine Schale gebrannt");
        Assert.True(w.Village.Vessels.Any(x => x.Water > 0.5f && w.Village.Storage[x.Field]), "nicht gefüllt: " + Why() + string.Join(",", w.Village.Members.Select(m => $"{m.Name} {m.Action} {m.PotteryStep} {m.Field} W{m.KnownWater}")));
        var potter = w.Village.Members.Single(m => m.PotsMade > 0);
        Assert.True(potter.PotterySkill > 0f);
    }

    [Fact]
    public void Koennen_MachtSchalenGroesserUndSchoener()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        var f = w.Village.Members.First(m => !m.IsPlayer);
        var pottery = sim.Creatures!.Pottery!;
        var first = Enumerable.Range(0, 5).Select(_ => pottery.Form(w, f, f.Field)).ToList();
        for (int i = 0; i < 20; i++) pottery.Form(w, f, f.Field);
        var later = Enumerable.Range(0, 5).Select(_ => pottery.Form(w, f, f.Field)).ToList();
        Assert.True(later.Average(x => x.Size) > first.Average(x => x.Size) + 0.3f);
        Assert.True(later.Average(x => x.Beauty) > first.Average(x => x.Beauty) + 0.3f);
        Assert.Equal("kleine Schale", first[0].Name);
    }

    [Fact]
    public void Durstige_TrinkenAusSchalenImLager_WennDieTrinkstelleTrockenIst()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        var v = w.Village;
        int home = v.StorageFields[0];
        for (int k = 0; k < 3; k++) v.Vessels.Add(new Vessel { Id = v.NextVesselId++, Size = 0.5f, Beauty = 0.5f, Maker = "Test", State = VesselState.Fired, Water = 2.5f, Field = home });
        // der Teich ist ausgetrocknet
        for (int i = 0; i < w.Terrain.FieldCount; i++) { w.Ecology.WaterDepth[i] = 0f; w.Ecology.Moisture[i] = Math.Min(w.Ecology.Moisture[i], 0.3f); }
        var f = v.Members.First(m => !m.IsPlayer);
        f.Thirst = 0.75f;
        f.DecisionCooldown = 0;
        float before = v.Vessels.Sum(x => x.Water);
        for (int i = 0; i < w.Calendar.TicksPerDay / 4 && f.Thirst > 0.1f; i++) sim.Step();
        Assert.True(f.Thirst < 0.45f, $"Durst {f.Thirst}");
        Assert.True(v.VesselSips > 0.5f);
        Assert.True(v.Vessels.Sum(x => x.Water) < before);
    }

    [Fact]
    public void OhneLehmplatz_SagtEinFoermling_WasFehlt()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        var (pit, shop) = Toepferei.Build(w, pit: false);
        Assert.Equal(-1, pit);
        Assert.True(shop >= 0);
        for (int i = 0; i < w.Calendar.TicksPerDay / 2; i++) sim.Step();
        Assert.Contains(w.Village.Chronicle, e => e.Text.Contains("fehlt noch ein Lehmplatz"));
    }

    [Fact]
    public void Toepfern_IstBitgleichWiederholbar()
    {
        static ulong Run()
        {
            var sim = Lichtung.Create(2);
            var w = sim.World;
            w.Stacks.Put(w.Village.StorageFields[0], GoodsCatalog.Get("aeste"), 60);
            Toepferei.Build(w, forceClay: true);
            for (int i = 0; i < w.Calendar.TicksPerDay * 2; i++) sim.Step();
            ulong h = 17;
            foreach (var x in w.Village.Vessels) h = h * 31 + (ulong)BitConverter.SingleToInt32Bits(x.Size) + (ulong)x.Field * 7 + (ulong)x.State;
            return h;
        }
        Assert.Equal(Run(), Run());
    }
}
