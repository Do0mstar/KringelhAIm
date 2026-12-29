using System.Numerics;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Tests;

/// <summary>Förmlinge laufen auf Stegen und Brücken (ADR 0027).</summary>
public class WegeTests
{
    /// <summary>Drei Felder in einer Reihe, das mittlere ein Bach (0,8 m tief), links und rechts Land.</summary>
    private static (Simulation Sim, int Left, int Brook, int Right) Stream()
    {
        var sim = Lichtung.Create(1);
        var w = sim.World;
        var t = w.Terrain;
        int home = w.Village.StorageFields[0];
        // ein Bach quer über die Karte: eine ganze Spalte von Feldern, sonst ginge jeder außen herum
        int col = home % t.Width - 3;
        for (int row = 0; row < t.Height; row++) w.Ecology.WaterDepth[row * t.Width + col] = w.Ecology.WaterDepth[row * t.Width + col - 1] = 0.8f;
        int brook = home / t.Width * t.Width + col;
        for (int row = 0; row < t.Height; row++) w.Ecology.WaterDepth[row * t.Width + col - 1] = 0f;
        return (sim, brook - 1, brook, brook + 1);
    }

    /// <summary>Brücke mit Rampen von Land zu Land, 25 cm über dem Boden.</summary>
    private static List<CraftPart> Bridge(float reach) =>
        WalkFinderTests.Deck(1, new(-1.6f, 0.15f, 0), new(reach, 0.15f, 0));

    [Fact]
    public void UeberDieBruecke_KommtErAnsAndereUfer_OhneSieNicht()
    {
        foreach (bool built in new[] { false, true })
        {
            var (sim, left, brook, right) = Stream();
            var w = sim.World;
            if (built) Assert.NotNull(w.Building.CommitCraft(w, brook, new[] { brook, left, right }, Bridge(1.6f)));
            var f = w.Village.Members.First(m => !m.IsPlayer);
            var path = new List<int>();
            sim.Creatures!.FindPath(w, f, right, left, path);
            Assert.Equal(built, path.LastOrDefault(-1) == left);
            if (built) Assert.Equal(new[] { brook, left }, path);
        }
    }

    [Fact]
    public void Steg_EndetImWasser_ManKommtHinausUndZurueck()
    {
        var (sim, left, brook, right) = Stream();
        var w = sim.World;
        w.Building.CommitCraft(w, brook, new[] { brook, left, right }, Bridge(0.4f));
        Assert.NotNull(w.Building.DeckOn(brook));
        Assert.NotNull(w.Building.DeckBetween(left, brook));
        Assert.Null(w.Building.DeckBetween(brook, right));
        var step = w.Building.DeckBetween(brook, left)!;
        Assert.True(step.ToGround && !step.FromGround);
        Assert.All(step.Points.Where(p => MathF.Abs(p.X) < 1.4f), p => Assert.True(p.Y > 0.15f));
    }

    [Fact]
    public void WirdDieBrueckeAbgerissen_IstDerWegWeg()
    {
        var (sim, left, brook, right) = Stream();
        var w = sim.World;
        w.Building.CommitCraft(w, brook, new[] { brook, left, right }, Bridge(1.6f));
        w.Building.CommitCraft(w, brook, new[] { brook, left, right }, Array.Empty<CraftPart>());
        Assert.Null(w.Building.DeckBetween(left, brook));
        Assert.Null(w.Building.DeckOn(brook));
    }

    [Fact]
    public void Abgerissen_WaehrendErDraufSteht_SchwimmtErAnsUfer()
    {
        var (sim, left, brook, right) = Stream();
        var w = sim.World;
        w.Building.CommitCraft(w, brook, new[] { brook, left, right }, Bridge(1.6f));
        var ada = w.Village.Player!;
        ada.MoveOrder = brook;
        for (int i = 0; i < w.Calendar.TicksPerDay / 2 && ada.Field != brook; i++) sim.Step();
        Assert.Equal(brook, ada.Field);
        w.Building.CommitCraft(w, brook, new[] { brook, left, right }, Array.Empty<CraftPart>());
        ada.MoveOrder = left;
        for (int i = 0; i < 200 && ada.Field != left; i++) sim.Step();
        Assert.Equal(left, ada.Field);
    }

    [Fact]
    public void SteigtDasWasserErstNachDemBauen_TraegtDieBrueckeDann()
    {
        var (sim, left, brook, right) = Stream();
        var w = sim.World;
        w.Ecology.WaterDepth[brook] = 0f;
        w.Building.CommitCraft(w, brook, new[] { brook, left, right }, Bridge(1.6f));
        Assert.Null(w.Building.DeckBetween(left, brook));
        w.Ecology.WaterDepth[brook] = 0.8f;
        new CraftSystem().Tick(w);
        Assert.NotNull(w.Building.DeckBetween(left, brook));
    }

    [Fact]
    public void Spielfigur_GehtAufBefehlHinueber()
    {
        var (sim, left, brook, right) = Stream();
        var w = sim.World;
        w.Building.CommitCraft(w, brook, new[] { brook, left, right }, Bridge(1.6f));
        var ada = w.Village.Player!;
        ada.MoveOrder = left;
        bool over = false;
        for (int i = 0; i < w.Calendar.TicksPerDay / 2 && ada.Field != left; i++) { sim.Step(); over |= ada.Field == brook; }
        Assert.Equal(left, ada.Field);
        Assert.True(over);
    }

    /// <summary>Brücke aus vier Pfosten (2,6 m auseinander, oder mit <paramref name="middle"/> auch in der Mitte), zwei Balken und Bohlen darauf.</summary>
    private static List<CraftPart> Beams(float radius, bool middle)
    {
        var parts = new List<CraftPart>();
        int id = 1;
        float y = 0.12f;
        foreach (float z in new[] { -0.25f, 0.25f })
        {
            foreach (float x in middle ? new[] { -1.3f, 0f, 1.3f } : new[] { -1.3f, 1.3f })
                parts.Add(CraftPart.Stick(id++, new(x, -0.5f, z), new(x, y - radius, z), 0.04f, buried: true));
            parts.Add(CraftPart.Stick(id++, new(-1.7f, y, z), new(1.7f, y, z), radius));
        }
        for (float x = -1.65f; x <= 1.66f; x += 0.11f) parts.Add(CraftPart.Stick(id++, new(x, y + radius + 0.03f, -0.35f), new(x, y + radius + 0.03f, 0.35f), 0.03f));
        return parts;
    }

    private static (World World, CraftSite Site, bool Over, int Brook) Cross(float radius, bool middle)
    {
        var (sim, left, brook, right) = Stream();
        var w = sim.World;
        var site = w.Building.CommitCraft(w, brook, new[] { brook, left, right }, Beams(radius, middle))!;
        Assert.NotNull(w.Building.DeckBetween(right, brook));
        var ada = w.Village.Player!;
        ada.MoveOrder = left;
        bool over = false;
        for (int i = 0; i < w.Calendar.TicksPerDay / 2 && ada.Field != left && site.LastBreak == null; i++) { sim.Step(); over |= ada.Field == brook; }
        return (w, site, over, brook);
    }

    [Fact]
    public void FesteBruecke_TraegtDenFoermling()
    {
        var (w, site, over, brook) = Cross(0.04f, middle: false);
        Assert.True(over);
        Assert.Null(site.LastBreak);
        Assert.NotNull(w.Building.DeckOn(brook));
    }

    [Fact]
    public void DuenneBalken_BrechenUnterIhm_UndDieChronikSagtWarum_EineStuetzeHilft()
    {
        var (w, site, _, brook) = Cross(0.028f, middle: false);
        Assert.NotNull(site.LastBreak);
        Assert.Contains("Zu schwer beladen", site.LastBreak!.Why);
        Assert.NotEmpty(site.LastBreak.Parts);
        Assert.DoesNotContain(site.Parts, p => site.LastBreak.Parts.Contains(p.Id));
        Assert.Contains(w.Village.Chronicle, e => e.Text.Contains("bricht unter"));

        Assert.Null(Cross(0.028f, middle: true).Site.LastBreak);
    }

    [Fact]
    public void BrichtEinBalken_FallenDieLosenBohlenMit()
    {
        // auf dem anderen Balken allein lägen sie nur an einem Ende auf
        var site = Cross(0.028f, middle: false).Site;
        Assert.True(site.LastBreak!.Parts.Count > 5);
        Assert.DoesNotContain(site.Parts, p => p.Segments.Count > 0 && p.HalfHeight == 0.03f && MathF.Abs(p.Center.X) < 1f);
    }
}
