using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;

namespace Kringelheim.Sim.Bauen;

/// <summary>Das Feuer einer frei gebauten Feuerstelle (ADR 0026): Brennstoff in Ast-Einheiten, Stärke 0..1.</summary>
public sealed class Fire
{
    /// <summary>Unter dieser Stärke ist das Feuer aus und wärmt nicht mehr.</summary>
    public const float OutBelow = 0.02f;

    /// <summary>Id der Feuerstelle (<see cref="Spot.Id"/>).</summary>
    public int SpotId { get; }
    /// <summary>Feld der Feuerstelle; dort steht die Wärmequelle.</summary>
    public int Field { get; internal set; }
    /// <summary>Brennstoff in Ast-Einheiten, der schon im Feuer liegt.</summary>
    public float Fuel { get; internal set; }
    /// <summary>Stärke 0..1; solange das Feuer brennt oder glüht, ist sie die Wärmequelle am Feld.</summary>
    public float Intensity { get; internal set; }
    /// <summary>Brennt es mit Flamme? Nur solange Brennstoff da ist.</summary>
    public bool Lit => Fuel > 0.01f && Intensity > OutBelow;
    /// <summary>Glut: kein Brennstoff mehr, aber noch Restwärme.</summary>
    public bool Glow => !Lit && Intensity > OutBelow;
    /// <summary>Wärmt es (Flamme oder Glut)?</summary>
    public bool Warm => Intensity > OutBelow;
    /// <summary>Die Wärmequelle, die dieses Feuer gerade ins Ökosystem gelegt hat (zum gezielten Entfernen).</summary>
    internal (int Field, float Strength)? Heat { get; set; }
    /// <summary>Was gerade am Feuer gart (M1 Schritt 5), sonst null.</summary>
    public CookJob? Cooking { get; internal set; }

    internal Fire(int spotId, int field)
    {
        SpotId = spotId;
        Field = field;
    }
}

/// <summary>
/// Feuer (M1 Schritt 4, docs/plan-m1-lagerfeuer.md) auf frei gebauten Feuerstellen (ADR 0026): Es brennt, sobald es jemand
/// anzündet (<see cref="Kindle"/>); die Stöcke im Ring sind sein erster Brennstoff. Ein Ast hält bei voller
/// Stärke etwa 20 Spielminuten; ohne Brennstoff glüht das Feuer noch <see cref="GlowDays"/> und geht aus (Chronik). Die
/// Stärke steht als Wärmequelle am Feld, die das <see cref="Oekosystem.TemperatureSystem"/> verteilt. Nachlegen
/// (<see cref="AddFuel"/>) tun die Spielfigur und die Förmlinge; höchstens <see cref="MaxFuel"/>.
/// Taugt die Feuerstelle gerade nicht (Laub zu nah), ruht das Feuer mit seinem Brennstoff; wird sie abgebaut, bleibt der
/// Rest als Stapel Äste liegen.
/// </summary>
public sealed class FireSystem : ISimSystem
{
    /// <summary>Gut, das brennt.</summary>
    public const string FuelGood = "aeste";
    /// <summary>Verbrauch bei voller Stärke in Ast-Einheiten pro Tag (72 = ein Ast je 20 Minuten).</summary>
    public float FuelPerDay { get; set; } = 72f;
    /// <summary>Höchstmenge Brennstoff, die ein Feuer annehmen kann.</summary>
    public float MaxFuel { get; set; } = 30f;
    /// <summary>Wie lange Glut nach dem letzten Brennstoff hält (Tage); danach ist das Feuer aus.</summary>
    public float GlowDays { get; set; } = 1f / 12f;
    /// <summary>So viel Rohware passt auf einmal ans Feuer.</summary>
    public float MaxCooking { get; set; } = 10f;

    private readonly SortedDictionary<int, Fire> _fires = new();

    /// <summary>Alle Feuer, nach Id der Feuerstelle geordnet.</summary>
    public IReadOnlyCollection<Fire> Fires => _fires.Values;

    /// <summary>Feuer einer Feuerstelle, oder null.</summary>
    public Fire? FireOf(int spotId) => _fires.GetValueOrDefault(spotId);

    /// <summary>So viele Ast-Einheiten Brennstoff gibt ein in den Ring gelegter Stock.</summary>
    public float FuelPerStick { get; set; } = 3f;

    /// <summary>Darf dort Feuer brennen: Feuerstelle steht und kein Laub zu nah?</summary>
    private static bool Ready(World w, int id) => SpotOf(w, id) is { Shape.Problem: null };
    private static Spot? SpotOf(World w, int id) => w.Building.SpotById(id) is { Kind: SpotKind.Fireplace } s ? s : null;

    /// <summary>Stöcke, die im Ring liegen und noch nicht verbrannt sind.</summary>
    public static int SticksIn(Spot s) => s.Kind == SpotKind.Fireplace ? s.Shape.Inside.Count(id => !s.Site.Burnt.Contains(id)) : 0;

    /// <summary>
    /// Feuer machen: Die Stöcke im Ring brennen, dazu kommt mitgebrachtes Holz. Gibt
    /// zurück, wie viel davon genommen wurde; ohne Stöcke und ohne Holz passiert nichts.
    /// </summary>
    public float Kindle(World world, Spot spot, float wood)
    {
        if (!Ready(world, spot.Id)) return 0f;
        if (!_fires.TryGetValue(spot.Id, out var fire)) _fires[spot.Id] = fire = new Fire(spot.Id, spot.Field);
        int sticks = SticksIn(spot);
        if (sticks > 0)
        {
            foreach (int id in spot.Shape.Inside) spot.Site.BurntParts.Add(id);
            spot.Site.Version++;
            Feed(world, fire, MathF.Min(sticks * FuelPerStick, MaxFuel - fire.Fuel), $"{spot.Name} auf Feld {spot.Field} brennt.");
            SyncHeat(world, fire);
        }
        return AddFuel(world, spot.Id, wood);
    }

    public Fire? FireAt(int field) => _fires.Values.FirstOrDefault(f => f.Field == field);

    public void Tick(World world)
    {
        float dt = world.Calendar.DayFraction;

        // Feuerstelle abgebaut: Das Feuer geht aus, unverbrannter Brennstoff bleibt als Stapel liegen
        foreach (var id in _fires.Keys.ToList())
        {
            if (SpotOf(world, id) != null) continue;
            var gone = _fires[id];
            RemoveHeat(world, gone);
            if (gone.Fuel > 0.01f) world.Stacks.Put(gone.Field, GoodsCatalog.Get(FuelGood), gone.Fuel);
            if (gone.Cooking is { Raw: > 0.001f } rest) world.Stacks.Put(gone.Field, rest.Recipe.InputGood, rest.Raw); // Rohes bleibt roh liegen
            _fires.Remove(id);
        }

        // Neue Feuerstellen: ohne Feuer, bis jemand es anzündet
        foreach (var spot in world.Building.Spots)
        {
            if (spot.Kind != SpotKind.Fireplace) continue;
            if (!_fires.TryGetValue(spot.Id, out var fire)) _fires[spot.Id] = fire = new Fire(spot.Id, spot.Field);
            if (fire.Field == spot.Field) continue;
            RemoveHeat(world, fire);
            fire.Field = spot.Field;
        }

        foreach (var fire in _fires.Values)
        {
            bool ready = Ready(world, fire.SpotId);
            bool wasWarm = fire.Warm;
            if (!ready)
                fire.Intensity = 0f; // Laub zu nah: das Feuer ruht, der Brennstoff bleibt
            else if (fire.Fuel > 0.01f)
            {
                fire.Fuel = MathF.Max(0f, fire.Fuel - dt * FuelPerDay * MathF.Max(0.2f, fire.Intensity));
                fire.Intensity += (1f - fire.Intensity) * MathF.Min(1f, 6f * dt);
            }
            else
                fire.Intensity = MathF.Max(0f, fire.Intensity - dt / GlowDays);

            if (wasWarm && !fire.Warm)
            {
                string text = $"Feuer auf Feld {fire.Field} ist erloschen.";
                world.Village.Record(world.Tick, text);
                if (world.Log.On(LogTopic.Feuer)) world.Log.Write(world, LogTopic.Feuer, text);
            }
            SyncHeat(world, fire);
            Cook(world, fire, dt);
        }
        world.Building.FireList.Clear();
        world.Building.FireList.AddRange(_fires.Values);
    }

    /// <summary>
    /// Brennstoff nachlegen (Spielfigur und Förmlinge): füllt bis <see cref="MaxFuel"/>; ein erloschenes oder
    /// glühendes Feuer flammt wieder auf. Gibt zurück, wie viel genommen wurde (0, wenn dort kein Feuer brennen kann
    /// oder es voll ist); der Rest bleibt beim Aufrufer.
    /// </summary>
    public float AddFuel(World world, int spotId, float amount)
    {
        if (amount <= 0f || !_fires.TryGetValue(spotId, out var fire)) return 0f;
        if (!Ready(world, spotId)) return 0f;
        float take = MathF.Min(amount, MaxFuel - fire.Fuel);
        if (take <= 0.01f) return 0f;
        Feed(world, fire, take, $"Feuerstelle auf Feld {fire.Field} brennt.");
        SyncHeat(world, fire); // Wärmequelle sofort, nicht erst im nächsten Tick
        return take;
    }


    /// <summary>
    /// Rohware ans Feuer legen (Spielfigur, später Förmlinge): Gart nur, solange das Feuer mit Flamme brennt; das
    /// Gegarte liegt als Stapel am Feuer, bis es jemand ins Lager trägt. Ein anderes Rezept geht erst, wenn das
    /// vorige fertig ist; höchstens <see cref="MaxCooking"/> roh auf einmal. Gibt zurück, wie viel genommen wurde.
    /// </summary>
    public float StartCooking(World world, int spotId, Recipe recipe, float amount)
    {
        if (amount <= 0f || !_fires.TryGetValue(spotId, out var fire)) return 0f;
        if (!Ready(world, spotId)) return 0f;
        if (fire.Cooking is { Raw: > 0.001f } busy && busy.Recipe.Id != recipe.Id) return 0f;
        if (fire.Cooking is not { Raw: > 0.001f } || fire.Cooking.Recipe.Id != recipe.Id) fire.Cooking = new CookJob(recipe);
        float take = MathF.Min(amount, MaxCooking - fire.Cooking.Raw);
        if (take <= 0.001f) return 0f;
        fire.Cooking.Raw += take;
        return take;
    }

    private static void Cook(World world, Fire fire, float dt)
    {
        if (fire.Cooking is not { Raw: > 0.001f } job || !fire.Lit) return;
        float n = MathF.Min(job.Raw, dt * job.Recipe.UnitsPerDay);
        job.Raw -= n;
        job.Done += n;
        world.Stacks.Put(fire.Field, job.Recipe.OutputGood, n);
        if (job.Raw > 0.001f) return;
        job.Raw = 0f;
        string text = $"Am Feuer auf Feld {fire.Field}: {job.Recipe.OutputGood.Name} fertig ({job.Done:0}).";
        world.Village.Record(world.Tick, text);
        if (world.Log.On(LogTopic.Feuer)) world.Log.Write(world, LogTopic.Feuer, text);
    }
    private static void Feed(World world, Fire fire, float wood, string igniteText)
    {
        bool wasOut = !fire.Warm;
        bool wasLit = fire.Lit;
        fire.Fuel += wood;
        if (wasLit) return;
        fire.Intensity = MathF.Max(fire.Intensity, 1f);
        if (!wasOut) return; // Glut flammt nur wieder auf: keine Chronik
        world.Village.Record(world.Tick, igniteText);
        if (world.Log.On(LogTopic.Feuer)) world.Log.Write(world, LogTopic.Feuer, igniteText);
    }

    /// <summary>Nur die eigene Wärmequelle austauschen; andere Quellen am Feld (Räume, Tests) bleiben.</summary>
    private static void SyncHeat(World world, Fire fire)
    {
        RemoveHeat(world, fire);
        if (!fire.Warm) return;
        var heat = (fire.Field, fire.Intensity);
        world.Ecology.HeatSources.Add(heat);
        fire.Heat = heat;
    }

    private static void RemoveHeat(World world, Fire fire)
    {
        if (fire.Heat is { } h) world.Ecology.HeatSources.Remove(h);
        fire.Heat = null;
    }
}
