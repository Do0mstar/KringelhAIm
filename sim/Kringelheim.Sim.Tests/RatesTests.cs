using Kringelheim.Sim.Auswertung;

namespace Kringelheim.Sim.Tests;

/// <summary>Raten je 1.000 Tiertage und Aussterben je Art: Grundlage, um Mechaniken unabhängig vom Bestand zu vergleichen.</summary>
public class RatesTests
{
    [Fact]
    public void Rate_IstAnzahlJeTausendTiertage()
    {
        // 10 Tiere über 30 Tage = 300 Tiertage; 3 Tote sind 10 je 1.000 Tiertage
        Assert.Equal(10.0, Rates.PerThousand(3, 300)!.Value, 6);
        Assert.Equal(2.0, Rates.PerThousand(3, 1500)!.Value, 6);
        Assert.Null(Rates.PerThousand(3, 0)); // ohne Tiere keine Rate
    }

    [Fact]
    public void TagSeitStart_WirdZuJahrUndTag()
    {
        Assert.Equal((1, 1), Rates.YearAndDay(1, 60));
        Assert.Equal((1, 60), Rates.YearAndDay(60, 60));
        Assert.Equal((2, 1), Rates.YearAndDay(61, 60));
        Assert.Equal((3, 14), Rates.YearAndDay(134, 60));
    }

    [Fact]
    public void Aussterben_ErstesUndEndgueltiges_WiederAuftauchenGetrennt()
    {
        var t = new ExtinctionTracker(start: 3);
        int[] counts = { 3, 1, 0, 0, 2, 0, 0 }; // Tage 1–7: stirbt an Tag 3, kommt an Tag 5 wieder, stirbt endgültig an Tag 6
        for (int d = 0; d < counts.Length; d++) t.Count(d + 1, counts[d]);
        Assert.Equal(3, t.FirstDay);
        Assert.Equal(6, t.FinalDay);
        Assert.Equal(2, t.Drops);
        Assert.Equal(1, t.Reappearances);

        var alive = new ExtinctionTracker(start: 2);
        foreach (var (d, c) in new[] { (1, 0), (2, 4) }) alive.Count(d, c);
        Assert.Equal(1, alive.FirstDay);
        Assert.Null(alive.FinalDay); // lebt am Ende wieder

        var absent = new ExtinctionTracker(start: 0);
        absent.Count(1, 0);
        absent.Count(2, 1); // zugewandert, war nie ausgestorben
        Assert.Null(absent.FirstDay);
        Assert.Equal(0, absent.Reappearances);
    }

    [Fact]
    public void Langzeitlauf_TiertageStimmenMitBestandUndJahreszeiten_KontrollrechnungBleibtGruen()
    {
        var r = LongRun.Run(new LongRunOptions(64, 48, 4, Years: 1, Migration: false));
        int days = r.DaysPerYear * r.Options.Years;
        Assert.All(r.Seasons, s => Assert.Equal(0, s.Gap));
        foreach (var sp in r.Species)
        {
            // Tiertage = Mittel × Tage, und die Summe der Jahreszeiten
            Assert.Equal(sp.Mean * days, sp.AnimalDays, 6);
            Assert.Equal(sp.AnimalDays, r.Seasons.Where(s => s.Id == sp.Id).Sum(s => s.AnimalDays), 6);
            Assert.Equal(sp.FinalExtinctionDay != null, sp.End == 0 && sp.FirstExtinctionDay != null);
            if (sp.FirstExtinctionDay is { } first)
            {
                Assert.InRange(first, 1, days);
                Assert.Equal(sp.FirstExtinctionYear!.Value, (float)first / r.DaysPerYear, 4);
            }
        }
    }
}
