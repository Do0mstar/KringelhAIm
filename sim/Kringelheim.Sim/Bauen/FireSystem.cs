using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Bauen;

/// <summary>Ein Feuer auf einem fertigen Bauraum (M1 Schritt 4): Brennstoff in Ast-Einheiten, Stärke 0..1.</summary>
public sealed class Fire
{
    /// <summary>Id des Bauraums, auf dem das Feuer brennt.</summary>
    public int PlotId { get; }
    /// <summary>Feld des Bauraums; dort steht die Wärmequelle.</summary>
    public int Field { get; }
    /// <summary>Brennstoff in Ast-Einheiten; bei voller Stärke brennt 1 Einheit etwa einen Tag.</summary>
    public float Fuel { get; internal set; }
    /// <summary>Stärke 0..1; solange das Feuer brennt, ist sie die Wärmequelle am Feld.</summary>
    public float Intensity { get; internal set; }
    /// <summary>Brennt es? Unter der Glut-Schwelle ist es erloschen.</summary>
    public bool Lit => Intensity > 0.02f;
    /// <summary>Glut: kein Brennstoff mehr, aber noch Restwärme.</summary>
    public bool Glow => !Lit && Fuel <= 0.01f && Intensity > 0f;

    internal Fire(int plotId, int field, float fuel)
    {
        PlotId = plotId;
        Field = field;
        Fuel = fuel;
    }
}

/// <summary>
/// Feuer (M1 Schritt 4, docs/plan-m1-lagerfeuer.md): Eine fertige Feuerstelle zündet mit dem eingebauten
/// Brennholz und verbrennt ihren Brennstoff; ohne Brennstoff glimmt sie etwa <see cref="GlowDays"/> und geht aus
/// (Chronik). Die Stärke steht als Wärmequelle am Feld, die das <see cref="Oekosystem.TemperatureSystem"/> auf
/// die Nachbarfelder verteilt. Nachlegen (<see cref="AddFuel"/>) tut die Spielfigur, später auch die Förmlinge;
/// der Brennstoff ist auf <see cref="MaxFuel"/> begrenzt. Ein Feuer ohne fertigen Bauraum erlischt.
/// </summary>
public sealed class FireSystem : ISimSystem
{
    /// <summary>Id des Gebäudetyps, der Feuer hat.</summary>
    public const string FireplaceId = "feuerstelle";
    /// <summary>Verbrauch bei voller Stärke in Ast-Einheiten pro Tag.</summary>
    public float FuelPerDay { get; set; } = 1f;
    /// <summary>Höchstmenge Brennstoff, die ein Feuer annehmen kann.</summary>
    public float MaxFuel { get; set; } = 30f;
    /// <summary>Wie lange Glut nach dem letzten Brennstoff hält (Tage); danach ist das Feuer aus.</summary>
    public float GlowDays { get; set; } = 0.5f;

    private readonly Dictionary<int, Fire> _fires = new();

    /// <summary>Alle Feuer, nach Bauraum-Id geordnet.</summary>
    public IReadOnlyCollection<Fire> Fires => _fires.Values;

    public Fire? FireOf(int plotId) => _fires.GetValueOrDefault(plotId);

    public Fire? FireAt(int field) => _fires.Values.FirstOrDefault(f => f.Field == field);

    public void Tick(World world)
    {
        float dt = world.Calendar.DayFraction;

        // Fertige Feuerstellen zünden mit ihrem eingebauten Brennholz
        foreach (var plot in world.Building.Completed(FireplaceId))
        {
            if (_fires.ContainsKey(plot.Id)) continue;
            float fuel = plot.Shapes.Where(s => s.Built && s.Material.Good == "aeste").Sum(s => s.Cost);
            var fire = new Fire(plot.Id, plot.Field, MathF.Min(MaxFuel, fuel));
            _fires[plot.Id] = fire;
            if (fuel > 0.01f) Ignite(world, fire, $"{plot.Name} auf Feld {plot.Field} brennt.");
        }

        // Ein Feuer ohne fertigen Bauraum (entfernt oder wieder geöffnet) geht aus
        foreach (var id in _fires.Keys.ToList())
        {
            if (world.Building.FormPlotById(id) is { Complete: true }) continue;
            world.Ecology.HeatSources.RemoveAll(h => h.Field == _fires[id].Field);
            _fires.Remove(id);
        }

        foreach (var fire in _fires.Values)
        {
            if (fire.Fuel > 0.01f)
            {
                fire.Fuel = MathF.Max(0f, fire.Fuel - dt * FuelPerDay);
                fire.Intensity += (1f - fire.Intensity) * MathF.Min(1f, 6f * dt); // eingeschossen
            }
            else
            {
                bool wasLit = fire.Lit;
                fire.Intensity = MathF.Max(0f, fire.Intensity - dt / GlowDays);
                if (wasLit && !fire.Lit)
                {
                    var plot = world.Building.FormPlotById(fire.PlotId);
                    string text = $"{plot?.Name ?? "Feuer"} auf Feld {fire.Field} ist erloschen.";
                    world.Village.Record(world.Tick, text);
                    if (world.Log.On(LogTopic.Feuer)) world.Log.Write(world, LogTopic.Feuer, text);
                }
            }
        }

        SyncHeat(world);
    }

    /// <summary>
    /// Brennstoff nachlegen (Spielfigur, später Förmlinge): füllt bis <see cref="MaxFuel"/>; ein erloschenes
    /// Feuer wird wieder entfacht. Gibt false zurück, wenn es kein Feuer gibt oder nichts gelegt wurde.
    /// </summary>
    public bool AddFuel(World world, int plotId, float amount)
    {
        if (amount <= 0f || !_fires.TryGetValue(plotId, out var fire)) return false;
        bool wasOut = !fire.Lit;
        fire.Fuel = MathF.Min(MaxFuel, fire.Fuel + amount);
        if (wasOut)
        {
            Ignite(world, fire, $"Feuerstelle auf Feld {fire.Field} wieder entfacht.");
            SyncHeat(world); // Wärmequelle sofort zurück, nicht erst im nächsten Tick
        }
        return true;
    }

    private static void Ignite(World world, Fire fire, string text)
    {
        fire.Intensity = 1f;
        world.Village.Record(world.Tick, text);
        if (world.Log.On(LogTopic.Feuer)) world.Log.Write(world, LogTopic.Feuer, text);
    }

    /// <summary>Die Wärmequellen der Feuer ins Ökosystem schreiben; andere Quellen (Räume, Tests) bleiben.</summary>
    private void SyncHeat(World world)
    {
        var heat = world.Ecology.HeatSources;
        foreach (var fire in _fires.Values)
        {
            heat.RemoveAll(h => h.Field == fire.Field);
            if (fire.Lit) heat.Add((fire.Field, fire.Intensity));
        }
    }
}