using System.Numerics;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Sim.Tests;

/// <summary>Erkennen von Plätzen in frei Gebautem (ADR 0026): großzügig, mehrere je Feld, mit Gründen fürs Scheitern.</summary>
public class SpotFinderTests
{
    public static List<CraftPart> Ring(int firstId, float x, float z, int n = 7, float radius = 0.6f, float wobble = 0f, float skipFrom = 360f)
    {
        var list = new List<CraftPart>();
        for (int i = 0; i < n; i++)
        {
            float deg = i * MathF.Min(360f, skipFrom) / (skipFrom < 360f ? n - 1 : n);
            float a = deg * MathF.PI / 180f, r = radius * (1f + (i % 2 == 0 ? wobble : -wobble));
            list.Add(CraftPart.Stone(firstId + i, new Vector3(x + r * MathF.Cos(a), 0.09f, z + r * MathF.Sin(a))));
        }
        return list;
    }

    /// <summary>Blätterlager aus 2 × 3 überlappenden Bündeln, etwa 1,1 × 0,9 m, drei Lagen hoch.</summary>
    public static List<CraftPart> LeafBed(int firstId, float x, float z, int layers = 3)
    {
        var list = new List<CraftPart>();
        for (int i = 0; i < 6 * layers; i++)
            list.Add(CraftPart.Leaves(firstId + i, new Vector3(x + (i % 6 / 3 - 0.5f) * 0.36f, 0.05f + 0.06f * (i / 6), z + (i % 3 - 1) * 0.24f)));
        return list;
    }

    /// <summary>Zwei eingegrabene Pfosten und eine Stange darauf.</summary>
    public static List<CraftPart> Rack(int firstId, float x, float z, float height = 0.9f, float tilt = 0f, float span = 1f) => new()
    {
        CraftPart.Stick(firstId, new Vector3(x - span / 2f, -0.2f, z), new Vector3(x - span / 2f, height, z), buried: true),
        CraftPart.Stick(firstId + 1, new Vector3(x + span / 2f, -0.2f, z), new Vector3(x + span / 2f, height + tilt, z), buried: true),
        CraftPart.Stick(firstId + 2, new Vector3(x - span / 2f - 0.1f, height + 0.08f, z), new Vector3(x + span / 2f + 0.1f, height + 0.08f + tilt, z)),
    };

    private static SpotShape One(List<CraftPart> parts, SpotKind kind)
    {
        var s = Assert.Single(SpotFinder.Find(parts));
        Assert.Equal(kind, s.Kind);
        return s;
    }

    [Theory]
    [InlineData(5, 0.5f, 0f)]
    [InlineData(7, 0.6f, 0.15f)]
    [InlineData(10, 1.0f, 0.1f)]
    public void Steinkreis_AuchKrumm_IstEineFeuerstelle(int n, float radius, float wobble)
    {
        var s = One(Ring(1, 0.7f, -0.4f, n, radius, wobble), SpotKind.Fireplace);
        Assert.InRange(Vector3.Distance(s.Center, new Vector3(0.7f, 0, -0.4f)), 0f, 0.2f);
        Assert.Null(s.Problem);
        Assert.Equal(n, s.Parts.Count);
    }

    [Theory]
    [InlineData(0.22f)]
    [InlineData(0.32f)]
    public void BrennholzAufDenSteinen_IstKeinFastTrockengestell(float y)
    {
        var parts = Ring(1, 0, 0);
        parts.Add(CraftPart.Stick(20, new Vector3(-0.45f, y, 0), new Vector3(0.45f, y, 0)));
        Assert.DoesNotContain(SpotFinder.FindWithHints(parts).Hints, h => h.Text.Contains("Trockengestell"));
    }

    [Fact]
    public void HalberKreis_Haufen_UndReihe_SindKeineFeuerstelle()
    {
        Assert.Empty(SpotFinder.Find(Ring(1, 0, 0, 7, 0.6f, 0f, skipFrom: 180f)));
        Assert.Empty(SpotFinder.Find(Enumerable.Range(0, 8).Select(i => CraftPart.Stone(i, new Vector3(i * 0.4f, 0.09f, 0))).ToList()));
        Assert.Empty(SpotFinder.Find(Enumerable.Range(0, 9).Select(i => CraftPart.Stone(i, new Vector3(i % 3 * 0.35f, 0.09f, i / 3 * 0.35f))).ToList().Take(5).ToList()));
    }

    [Fact]
    public void FastEinKreis_SagtWasFehlt()
    {
        var (spots, hints) = SpotFinder.FindWithHints(Ring(1, 0, 0, 4));
        Assert.Empty(spots);
        Assert.Contains("noch ein Stein", Assert.Single(hints).Text);
        (_, hints) = SpotFinder.FindWithHints(Ring(1, 0, 0, 7, 0.6f, 0f, skipFrom: 200f));
        Assert.Contains("Lücke", Assert.Single(hints).Text);
    }

    [Fact]
    public void StoeckeImRing_SindBrennholz_LaubDaruebernMachtSieUnbrauchbar()
    {
        var parts = Ring(1, 0, 0);
        parts.Add(CraftPart.Stick(20, new Vector3(-0.3f, 0.05f, 0), new Vector3(0.3f, 0.1f, 0)));
        Assert.Equal(new[] { 20 }, One(parts, SpotKind.Fireplace).Inside);
        parts.Add(CraftPart.Leaves(30, new Vector3(0, 0.9f, 0)));
        Assert.Equal("Laub zu nah am Feuer", One(parts, SpotKind.Fireplace).Problem);
    }

    [Fact]
    public void Blaetterlager_IstEinBett_EinzelnesBuendelNicht()
    {
        var s = One(LeafBed(1, 0.5f, 0.2f), SpotKind.Bed);
        Assert.Equal(0f, s.Cover);
        Assert.All(s.Shelter, x => Assert.Equal(0f, x));
        var (spots, hints) = SpotFinder.FindWithHints(new[] { CraftPart.Leaves(1, new Vector3(0, 0.05f, 0)) });
        Assert.Empty(spots);
        Assert.Contains("mehr Blätter", Assert.Single(hints).Text);
    }

    /// <summary>Gestreutes Laub: kleine Haufen im 20-cm-Raster, <paramref name="height"/> m hoch.</summary>
    private static List<CraftPart> Strewn(int firstId, float height, float y = 0f, int across = 5, int along = 7) =>
        Enumerable.Range(0, across * along).Select(i => CraftPart.Leaves(firstId + i, new Vector3((i % along - (along - 1) / 2f) * 0.2f, y + height / 2f, (i / along - (across - 1) / 2f) * 0.2f), 0f, 0.3f, 0.3f, height)).ToList();

    [Fact]
    public void DuennesLaub_IstNochKeinBett_UndSagtWieVielFehlt()
    {
        var (spots, hints) = SpotFinder.FindWithHints(LeafBed(1, 0, 0, layers: 1));
        Assert.Empty(spots);
        Assert.Contains("noch etwas Laub", Assert.Single(hints).Text);
        int Share(float height)
        {
            var text = Assert.Single(SpotFinder.FindWithHints(Strewn(1, height)).Hints).Text;
            Assert.Contains("noch etwas Laub", text);
            return int.Parse(text.Split('(')[1].Split(' ')[0]);
        }
        Assert.True(Share(0.03f) < Share(0.07f) && Share(0.07f) < Share(0.11f));
        Assert.Contains(SpotFinder.Find(Strewn(1, 0.13f)), s => s.Kind == SpotKind.Bed);
    }

    [Fact]
    public void GrosseLaubflaeche_IstEinDoppelbett_KeineZweiBetten()
    {
        var bed = Assert.Single(SpotFinder.Find(Strewn(1, 0.15f, across: 7, along: 7)), s => s.Kind == SpotKind.Bed);
        Assert.True(bed.Double);
        Assert.Equal("Doppelbett", bed.Name);
    }

    [Fact]
    public void ZweiLagerNebeneinander_SindEinDoppelbett_AuseinanderZweiBetten()
    {
        List<SpotShape> Two(float apart) => SpotFinder.Find(Strewn(1, 0.15f, across: 2, along: 5)
            .Concat(Strewn(100, 0.15f, across: 2, along: 5).Select(p => p.Moved(new Vector3(0, 0, apart)))).ToList()).Where(s => s.Kind == SpotKind.Bed).ToList();
        Assert.True(Assert.Single(Two(0.5f)).Double);
        var far = Two(1f);
        Assert.Equal(2, far.Count);
        Assert.DoesNotContain(far, s => s.Double);
    }

    [Fact]
    public void SchmalesLager_BleibtEinEinzelbett() =>
        Assert.False(Assert.Single(SpotFinder.Find(Strewn(1, 0.15f, across: 2, along: 5)), s => s.Kind == SpotKind.Bed).Double);

    [Fact]
    public void LuftUnterDemLaub_MachtEsNichtWeicher()
    {
        // zwei dünne Lagen mit viel Luft dazwischen
        Assert.Empty(SpotFinder.Find(Strewn(1, 0.04f).Concat(Strewn(100, 0.04f, y: 0.2f)).ToList()));
    }

    [Fact]
    public void DuennesDach_LaesstRegenDurch_DichtesNicht()
    {
        float Cover(float height) => Assert.Single(SpotFinder.Find(LeafBed(1, 0, 0).Concat(Strewn(100, height, y: 1f, across: 7, along: 8)).ToList()), s => s.Kind == SpotKind.Bed).Cover;
        Assert.Equal(0f, Cover(0.02f));
        Assert.True(Cover(0.05f) > 0.99f);
    }

    [Fact]
    public void SteinImBett_StoertDenSchlaf()
    {
        var parts = LeafBed(1, 0, 0);
        parts.Add(CraftPart.Stone(20, new Vector3(0, 0.18f, 0), 0.5f, 0.45f));
        var (spots, hints) = SpotFinder.FindWithHints(parts);
        Assert.Empty(spots);
        Assert.Contains("Stein", Assert.Single(hints).Text);
    }

    [Fact]
    public void DachUndWand_WirkenAufsBett()
    {
        var parts = LeafBed(1, 0, 0);
        for (int i = 0; i < 16; i++) parts.Add(CraftPart.Leaves(100 + i, new Vector3((i % 4 - 1.5f) * 0.35f, 1.1f, (i / 4 - 1.5f) * 0.25f)));
        // Wand aus Steinen auf der +x-Seite
        for (int i = 0; i < 12; i++) parts.Add(CraftPart.Stone(200 + i, new Vector3(0.9f, 0.09f + 0.18f * (i / 4), (i % 4 - 1.5f) * 0.4f), 0.3f, 0.42f));
        var bed = Assert.Single(SpotFinder.Find(parts), s => s.Kind == SpotKind.Bed);
        Assert.True(bed.Cover > 0.9f, $"Dach zählt nicht: {bed.Cover}");
        Assert.True(bed.Shelter[0] > 0.9f, "Wand hält den Wind nicht ab");
        Assert.Equal(0f, bed.Shelter[SpotFinder.Directions / 2]);
    }

    [Fact]
    public void DreiStangen_SindEinTrockengestell()
    {
        var s = One(Rack(1, 0, 0), SpotKind.DryingRack);
        Assert.InRange(s.Size, 0.7f, 1.05f);
        Assert.Equal(new[] { 1, 2, 3 }, s.Parts);
        One(Rack(1, 0, 0, tilt: 0.15f), SpotKind.DryingRack); // etwas schief geht
    }

    [Theory]
    [InlineData(0.9f, 0.6f, "schief")]
    [InlineData(0.25f, 0f, "niedrig")]
    public void StangeZuSchiefOderZuNiedrig_SagtWarum(float height, float tilt, string why)
    {
        var (spots, hints) = SpotFinder.FindWithHints(Rack(1, 0, 0, height, tilt));
        Assert.Empty(spots);
        Assert.Contains(why, Assert.Single(hints).Text);
    }

    [Fact]
    public void StangeAufNurEinerStuetze_OderMitLaubDarauf_IstKeinTrockengestell()
    {
        var parts = Rack(1, 0, 0);
        Assert.Empty(SpotFinder.Find(parts.Skip(1).ToList()));
        parts.Add(CraftPart.Leaves(20, new Vector3(0, 1.05f, 0)));
        Assert.Empty(SpotFinder.Find(parts)); // das ist ein Dachfirst
    }

    [Fact]
    public void StangeAufSteintuermen_GehtAuch()
    {
        var parts = new List<CraftPart>();
        for (int side = 0; side < 2; side++)
            for (int k = 0; k < 4; k++) parts.Add(CraftPart.Stone(side * 10 + k, new Vector3(side - 0.5f, 0.09f + 0.18f * k, 0)));
        parts.Add(CraftPart.Stick(50, new Vector3(-0.6f, 0.76f, 0), new Vector3(0.6f, 0.76f, 0)));
        One(parts, SpotKind.DryingRack);
    }

    [Fact]
    public void MehrereAufEinemFeld_UndReihenfolgeEgal()
    {
        var parts = Ring(1, -0.8f, -0.7f, 6, 0.4f).Concat(Ring(20, 0.8f, -0.7f, 6, 0.4f)).Concat(LeafBed(40, -0.8f, 0.7f)).Concat(Rack(60, 0.7f, 0.7f, span: 0.8f)).ToList();
        var a = SpotFinder.Find(parts);
        Assert.Equal(new[] { SpotKind.Fireplace, SpotKind.Fireplace, SpotKind.Bed, SpotKind.DryingRack }, a.Select(s => s.Kind));
        parts.Reverse();
        Assert.Equal(a.Select(s => (s.Kind, s.Center, s.Size)), SpotFinder.Find(parts).Select(s => (s.Kind, s.Center, s.Size)));
    }

    // ---------- Gehege ----------

    /// <summary>Zaun im Kreis: Pfosten im Abstand <paramref name="spacing"/>, auf Wunsch mit Querstangen; <paramref name="open"/> Pfosten fehlen.</summary>
    public static List<CraftPart> Fence(int firstId, float x, float z, float radius = 1.2f, float spacing = 0.4f, float height = 0.8f, bool rails = false, int open = 0)
    {
        var list = new List<CraftPart>();
        int n = (int)MathF.Round(2f * MathF.PI * radius / spacing);
        Vector3 P(int i, float y) => new(x + radius * MathF.Cos(i * MathF.Tau / n), y, z + radius * MathF.Sin(i * MathF.Tau / n));
        for (int i = open; i < n; i++) list.Add(CraftPart.Stick(firstId + i, P(i, -0.2f), P(i, height), buried: true));
        if (rails) for (int i = open; i < n; i++) list.Add(CraftPart.Stick(firstId + n + i, P(i, 0.5f), P(i + 1, 0.5f)));
        return list;
    }

    private static List<SpotShape> PensIn(List<CraftPart> parts) => SpotFinder.Find(parts).Where(s => s.Kind == SpotKind.Pen).ToList();

    [Fact]
    public void GeschlossenerZaun_IstGehege_AuchMitQuerstangen()
    {
        var pen = Assert.Single(PensIn(Fence(1, 0, 0)));
        Assert.InRange(pen.Size, 3.5f, 4.8f); // π · 1,2²
        Assert.All(pen.Floor, p => Assert.True(p.Length() < 1.1f));
        Assert.Single(PensIn(Fence(1, 0, 0, spacing: 1.2f, radius: 1.6f, rails: true)));
        Assert.Equal(2, PensIn(Fence(1, 0, 0).Concat(Fence(100, 3f, 0)).ToList()).Count);
    }

    [Fact]
    public void ZaunMitLuecke_IstKeinGehege_UndDerHinweisZeigtDorthin()
    {
        var parts = Fence(1, 0, 0, radius: 1.5f, open: 1); // der Pfosten bei (1,5 | 0) fehlt
        Assert.Empty(PensIn(parts));
        var hint = Assert.Single(SpotFinder.FindWithHints(parts).Hints, h => h.Kind == SpotKind.Pen);
        Assert.True(Vector3.Distance(hint.Center, new Vector3(1.5f, 0, 0)) < 0.5f, $"{hint.Center}");
    }

    [Fact]
    public void ZuNiedrig_ZuKlein_OderEineHuette_IstKeinGehege()
    {
        Assert.Empty(PensIn(Fence(1, 0, 0, height: 0.2f)));
        Assert.Empty(PensIn(Fence(1, 0, 0, radius: 0.6f)));
        var hut = Fence(1, 0, 0);
        for (int i = 0; i < 49; i++) hut.Add(CraftPart.Leaves(200 + i, new Vector3((i % 7 - 3) * 0.4f, 0.9f, (i / 7 - 3) * 0.4f)));
        Assert.Empty(PensIn(hut));
        Assert.Empty(PensIn(Ring(1, 0, 0, 12, 1.2f)));
    }
}
