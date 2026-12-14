using Kringelheim.Sim.Bauen;

namespace Kringelheim.Sim.Tests;

public class WallJointsTests
{
    private const WallArms E = WallArms.East, S = WallArms.South, W = WallArms.West, N = WallArms.North;

    [Theory]
    [InlineData(WallArms.None, WallJointKind.None)]
    [InlineData(E, WallJointKind.End)]
    [InlineData(N, WallJointKind.End)]
    [InlineData(E | W, WallJointKind.Straight)]
    [InlineData(N | S, WallJointKind.Straight)]
    [InlineData(E | S, WallJointKind.Corner)]
    [InlineData(S | W, WallJointKind.Corner)]
    [InlineData(W | N, WallJointKind.Corner)]
    [InlineData(N | E, WallJointKind.Corner)]
    [InlineData(E | W | S, WallJointKind.Tee)]
    [InlineData(N | S | W, WallJointKind.Tee)]
    [InlineData(E | S | W | N, WallJointKind.Cross)]
    public void Stosstyp_FolgtAusDenRichtungen(WallArms arms, WallJointKind kind) => Assert.Equal(kind, WallJoints.KindOf(arms));

    [Fact]
    public void Richtungen_KommenAusDenAngrenzendenKanten()
    {
        Assert.Equal(E, WallJoints.ArmsAt(e => e == new GridEdge(2, 3, true), 2, 3));
        Assert.Equal(W, WallJoints.ArmsAt(e => e == new GridEdge(1, 3, true), 2, 3));
        Assert.Equal(S, WallJoints.ArmsAt(e => e == new GridEdge(2, 3, false), 2, 3));
        Assert.Equal(N, WallJoints.ArmsAt(e => e == new GridEdge(2, 2, false), 2, 3));
    }

    [Fact]
    public void ZweiRaeume_HabenVierEckenUndZweiTStoesse()
    {
        var edges = BuildSite.RectangleRoom(0, 0, 3, 3).Concat(BuildSite.RectangleRoom(3, 0, 3, 3, door: false))
            .Where(p => p.OnEdge).Select(p => p.Edge).ToHashSet();
        var kinds = WallJoints.All(edges).ToDictionary(j => j.Key, j => WallJoints.KindOf(j.Value));
        Assert.Equal(new[] { (0, 0), (0, 3), (6, 0), (6, 3) }, kinds.Where(k => k.Value == WallJointKind.Corner).Select(k => k.Key).Order());
        Assert.Equal(new[] { (3, 0), (3, 3) }, kinds.Where(k => k.Value == WallJointKind.Tee).Select(k => k.Key).Order());
        Assert.All(kinds.Values, k => Assert.NotEqual(WallJointKind.End, k));
    }

    /// <summary>
    /// Bei jedem Stoß mit Querwand muss das Quadrat aus halben Wandstärken um den Gitterpunkt genau einmal gefüllt sein:
    /// keine Lücke, keine doppelte Fläche (die würde flimmern).
    /// </summary>
    [Fact]
    public void Querstoesse_FuellenDasEckquadratGenauEinmal()
    {
        for (int a = 1; a < 16; a++)
        {
            var arms = (WallArms)a;
            if (WallJoints.KindOf(arms) is WallJointKind.End or WallJointKind.Straight) continue;
            int x = WallJoints.Extension(arms, alongX: true), z = WallJoints.Extension(arms, alongX: false);
            for (int qx = -1; qx <= 1; qx += 2)
            for (int qz = -1; qz <= 1; qz += 2)
            {
                // Ein Arm füllt ein Viertel, wenn er bis dorthin reicht
                int cover = (Reaches(arms, E, x, qx) ? 1 : 0) + (Reaches(arms, W, x, -qx) ? 1 : 0)
                          + (Reaches(arms, S, z, qz) ? 1 : 0) + (Reaches(arms, N, z, -qz) ? 1 : 0);
                Assert.True(cover == 1, $"{arms}: Viertel ({qx},{qz}) {cover}-mal gefüllt");
            }
        }
    }

    /// <summary>side: +1 = Viertel auf der Seite des Arms, -1 = jenseits des Gitterpunkts.</summary>
    private static bool Reaches(WallArms arms, WallArms arm, int extension, int side) =>
        (arms & arm) != 0 && (side > 0 ? extension >= 0 : extension > 0);
}
