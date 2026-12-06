using Kringelheim.Sim;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Sim.Tests;

/// <summary>Wind: gleitet statt zu springen, und das Gelände lenkt ihn (Kuppen frei, Lee geschützt).</summary>
public class WindTests
{
    [Fact]
    public void Wind_Gleitet_OhneSpruenge()
    {
        var sim = SimulationSetup.CreateStandard(32, 32, 4);
        var w = sim.World.Ecology.Weather;
        float last = w.WindStrength, lastDir = w.WindDirection, maxStep = 0f, maxTurn = 0f, min = 1f, max = 0f;
        for (int i = 0; i < 2 * sim.World.Calendar.TicksPerDay; i++)
        {
            sim.Step();
            maxStep = Math.Max(maxStep, Math.Abs(w.WindStrength - last));
            maxTurn = Math.Max(maxTurn, Math.Abs(MathF.IEEERemainder(w.WindDirection - lastDir, 2f * MathF.PI)));
            min = Math.Min(min, w.WindStrength); max = Math.Max(max, w.WindStrength);
            last = w.WindStrength; lastDir = w.WindDirection;
        }
        Assert.True(maxStep < 0.02f, $"Sprung in der Stärke: {maxStep}");
        Assert.True(maxTurn < 0.02f, $"Sprung in der Richtung: {maxTurn}");
        Assert.True(max - min > 0.05f, "Der Wind sollte über zwei Tage auffrischen und abflauen");
    }

    [Fact]
    public void Gelaende_LenktDenWind()
    {
        var world = new World(24, 24, 9);
        var t = world.Terrain;
        Array.Fill(t.Layers, 4);
        world.Ecology.Plants.Clear();
        // ein Querriegel in Spalte 10, Wind weht nach Osten (+X)
        for (int r = 0; r < t.Height; r++) t.Layers[r * t.Width + 10] = 9;
        world.Ecology.Weather.WindDirection = 0f;
        var exposure = new float[t.FieldCount];
        WindField.Update(world, exposure);

        int row = 12;
        float ridge = exposure[row * t.Width + 10];
        float lee = exposure[row * t.Width + 11];
        float open = exposure[row * t.Width + 5];
        Assert.True(ridge > open, $"Kuppe {ridge} sollte freier liegen als die Ebene {open}");
        Assert.True(lee < open * 0.7f, $"Lee {lee} sollte deutlich geschützter sein als die Ebene {open}");
        Assert.True(exposure[row * t.Width + 9] >= lee, "vor dem Riegel (Luv) ist es nicht geschützt");
    }
}
