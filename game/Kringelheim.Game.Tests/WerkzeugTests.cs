using Kringelheim.Game;

namespace Kringelheim.Game.Tests;

/// <summary>Das Startargument --werkzeug (ADR 0026): "bauen" und "basteln" meinen beide das freie Bauen
/// (Basteln); das alte Ziehwerkzeug bleibt nur als "bauen-alt" für Bildprüfungen erreichbar.</summary>
public class WerkzeugTests
{
    [Fact]
    public void BauenUndBastelnWaehlenBeidesDasFreieBauen()
    {
        Assert.Equal(Werkzeug.Basteln, ToolState.WerkzeugAusText("bauen"));
        Assert.Equal(Werkzeug.Basteln, ToolState.WerkzeugAusText("basteln"));
    }

    [Fact]
    public void AltesZiehwerkzeugBleibtAlsBauenAltErreichbar() =>
        Assert.Equal(Werkzeug.Bauen, ToolState.WerkzeugAusText("bauen-alt"));

    [Theory]
    [InlineData("lager", Werkzeug.Lager)]
    [InlineData("acker", Werkzeug.Acker)]
    [InlineData("boot", Werkzeug.Boot)]
    [InlineData("formen", Werkzeug.Formen)]
    public void UebrigeNamenBleibenWieSieStehen(string text, Werkzeug erwartet) =>
        Assert.Equal(erwartet, ToolState.WerkzeugAusText(text));

    [Fact]
    public void UnbekannterNameHebtNichtsAus()
    {
        Assert.Null(ToolState.WerkzeugAusText(null));
        Assert.Null(ToolState.WerkzeugAusText(""));
        Assert.Null(ToolState.WerkzeugAusText("quatsch"));
    }
}