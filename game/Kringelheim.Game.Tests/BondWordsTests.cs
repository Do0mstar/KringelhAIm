using System.Linq;
using Kringelheim.Game.Ui;
using Kringelheim.Sim.Auswertung;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Game.Tests;

/// <summary>Die Sätze zum Beziehungsstern (docs/beziehungsstern.md, 5): ohne Zahlen, und jedes Profil klingt anders.</summary>
public class BondWordsTests
{
    private static readonly Calendar Cal = new();

    private static string Text(string profile, bool supposed = false) =>
        string.Join(" ", BondWords.Sentences(Runde.ProfileBond(profile, "Fenja"), "Fenja", supposed, 0, Cal));

    [Fact]
    public void Vergleichsprofile_KlingenAlleVerschieden_UndNennenKeineZahlen()
    {
        foreach (bool supposed in new[] { false, true })
        {
            var texts = Runde.Profiles.Select(p => Text(p.Name, supposed)).ToList();
            Assert.Equal(texts.Count, texts.Distinct().Count());
            Assert.All(texts, t => Assert.False(t.Any(char.IsDigit), t));
        }
    }

    [Fact]
    public void FrischVerliebt_KlingtAndersAlsBesterFreund()
    {
        Assert.Contains("verliebt", Text("Frisch verliebt"));
        Assert.DoesNotContain("verliebt", Text("Bester Freund"));
        Assert.Contains("Auf Fenja ist Verlass.", Text("Bester Freund"));
    }

    [Fact]
    public void Unbekanntes_HeisstUnbekannt()
    {
        Assert.Equal("Du weißt noch nicht, wie Fenja dich sieht.", Assert.Single(BondWords.Sentences(null, "Fenja", true, 0, Cal)));
    }
}
