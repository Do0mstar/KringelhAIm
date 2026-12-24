using System.Linq;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Core;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game;

/// <summary>Was ein Förmling gerade denkt und tut, in Worten: für Gedankenblasen und das Infofenster.</summary>
public static class Thoughts
{
    /// <summary>Not geht vor Gefühl: Durst, Hunger, Kälte und Gefahr stehen immer als Text da.</summary>
    public static bool Urgent(Foermling f, World w) =>
        f.Thirst > 0.75f || f.Hunger > 0.75f || f.Action is ActionKind.Flee or ActionKind.Alert || w.Ecology.Temperature[f.Field] < f.Species.ColdTolerance;

    /// <summary>Kurzer Text für die Gedankenblase, oder null, wenn es nichts zu sagen gibt.</summary>
    public static string? Bubble(Foermling f, World w)
    {
        if (!f.Alive) return null;
        if (f.Seat >= 0 && !Urgent(f, w) && w.Tick >= f.FunUntil) return null; // in der Runde sprechen Blick und Bildblase
        if (f.Thirst > 0.75f) return "Durst!";
        if (f.Hunger > 0.75f) return "Hunger!";
        if (w.Ecology.Temperature[f.Field] < f.Species.ColdTolerance) return "Kalt!";
        if (f.NoticedSpot is { } seen && w.Tick < f.NoticedUntil && f.Action != ActionKind.Sleep && !f.IsPlayer)
            return seen switch { SpotKind.Bed => "Oh, ein Bett!", SpotKind.Fireplace => "Oh, eine Feuerstelle!", SpotKind.Pen => "Oh, ein Gehege!", SpotKind.Jetty => "Oh, ein Angelsteg!", SpotKind.ClayPit => "Oh, Lehm!", SpotKind.PotteryTable => "Oh, ein Töpfertisch!", _ => "Oh, da kann Fisch trocknen!" };
        if (w.Tick < f.FunUntil && f.Action != ActionKind.Sleep && FunWords(f) is { } fun) return fun;
        return f.Action switch
        {
            ActionKind.Sleep when BedOf(f, w) is { } bed => bed.Wet(w) > 0.1f ? "Es tropft!" : bed.Draft(w) > 0.4f ? "Es zieht … Zzz" : "Zzz …",
            ActionKind.Sleep => "Zzz",
            ActionKind.Kindle => f.Carried != null ? "Holz fürs Feuer" : "Feuer machen!",
            ActionKind.Dry => "Fisch trocknen",
            ActionKind.Potter => f.PotteryStep switch { PotteryStep.Dig => w.Tick < f.MuddyUntil ? "Ich steck fest!" : "Lehm!", PotteryStep.Form => "Schön rund …", PotteryStep.Fire => "Ab ins Feuer", _ => "Wasser holen" },
            ActionKind.Catch => f.Leading != null ? "Komm mit!" : f.TargetCreature != null ? "Bleib stehen!" : "Wo sind Tiere?",
            ActionKind.Tend => "Futterzeit!",
            ActionKind.Adorn => f.AtSpot ? "Noch schöner!" : "Ich hab da eine Idee",
            ActionKind.Flee => "Hilfe!",
            ActionKind.Alert => "Vorsicht!",
            ActionKind.Warm => "Feuer!",
            ActionKind.Hunt => "Jagd!",
            ActionKind.Gather when f.UseSpot >= 0 => f.AtSpot ? "Pst, es beißt gleich …" : "Angeln!",
            ActionKind.Gather => f.CarriedAmount > 0 ? null : "Beeren!",
            ActionKind.Fish => f.Boat != null ? null : "Fischen!",
            ActionKind.Haul when f.Carried != null => $"{f.Carried.Name} → Lager",
            ActionKind.Eat when f.Hunger > 0.5f => "Essen …",
            ActionKind.Drink when f.Thirst > 0.5f => "Wasser …",
            ActionKind.Wander when f.Tiredness > 0.7f => "Müde …",
            _ => null,
        };
    }

    /// <summary>Die aktuelle Handlung mit ihrem Grund, als ganzer Satz.</summary>
    public static string Explain(Foermling f, World w)
    {
        var v = w.Village;
        string p = f.Female ? "sie" : "er";
        string carried = f.Carried != null ? $" ({f.CarriedAmount:0} {f.Carried.Name})" : "";
        if (f.Talk is { } talk && v.Members.Find(m => m.Id == talk.Partner(f.Id)) is { } partner)
            return $"redet mit {partner.Name} über {CreatureSystem.TopicText(w, talk)}";
        return f.Action switch
        {
            ActionKind.Walk => $"geht dorthin, wohin du {p} geschickt hast",
            ActionKind.Idle => "wartet auf deine Anweisung",
            ActionKind.Eat when f.Carried is { IsFood: true } => $"isst, was {p} trägt, weil {p} Hunger hat",
            ActionKind.Eat when f.TargetField >= 0 && v.Storage[f.TargetField] => $"isst aus dem Lager, weil {p} Hunger hat",
            ActionKind.Eat => $"isst Beeren vom Strauch, weil {p} Hunger hat",
            ActionKind.Drink => $"trinkt, weil {p} Durst hat",
            ActionKind.Sleep when BedOf(f, w) is { } bed => $"schläft im {(bed.Owner == f.Id ? "eigenen " : "")}Bett, weil {p} müde ist" + (bed.Wet(w) > 0.1f ? ", aber es tropft herein" : bed.Draft(w) > 0.4f ? ", aber es zieht" : " und es dort weich ist"),
            ActionKind.Sleep when f.UseSpot >= 0 => $"geht zum Bett, weil {p} müde ist",
            ActionKind.Kindle when f.Carried != null => $"bringt {f.Carried.Name}{carried} zur Feuerstelle",
            ActionKind.Kindle => f.WarmBecauseCold ? $"macht Feuer, weil {p} friert" : "macht Feuer, weil es Abend wird",
            ActionKind.Catch when f.Leading is { } led => $"führt ein Tier ({led.Species.Name}) ins Gehege",
            ActionKind.Catch => f.TargetCreature is { } wild ? $"will ein Tier fangen ({wild.Species.Name}), weil im Gehege Platz ist" : "sucht Tiere fürs Gehege",
            ActionKind.Adorn => $"macht das eigene Bett gemütlicher, weil {p} dort gut schläft",
            ActionKind.Tend => "bringt den Tieren im Gehege Wasser und Futter",
            ActionKind.Dry => f.Carried != null ? $"bringt {f.Carried.Name}{carried} zum Trockengestell, damit er sich hält" : "holt Fisch zum Trocknen",
            ActionKind.Potter => f.PotteryStep switch
            {
                PotteryStep.Dig => w.Tick < f.MuddyUntil ? "steckt am Lehmplatz im Lehm fest, ohne Trittfläche" : "sticht Lehm am Lehmplatz, damit am Töpfertisch etwas zu formen ist",
                PotteryStep.Form => $"formt am Töpfertisch eine Schale, weil das Dorf zu wenige hat (Können {f.PotterySkill * 100:0} %)",
                PotteryStep.Fire => "bringt frische Schalen ins Feuer, damit sie hart werden",
                _ => "füllt Schalen am Wasser und stellt sie ins Lager, für trockene Tage",
            },
            ActionKind.Sleep => f.Tiredness > 0.3f ? $"schläft, weil {p} müde ist" : "ruht sich aus",
            ActionKind.Gather when f.UseSpot >= 0 => (f.AtSpot ? $"angelt am Steg{carried}" : "geht zum Angelsteg") + ", weil dort mehr beißt als am Ufer",
            ActionKind.Gather when f.Carried?.Id == "fisch" => $"angelt{carried}, weil das Lager {(v.StorageFood / System.Math.Max(1, v.Members.Count) < 30 ? "fast leer" : "noch nicht voll")} ist",
            ActionKind.Fish when f.Boat != null => $"fischt mit dem Boot{carried}",
            ActionKind.Fish => "geht zum Boot, um zu fischen",
            ActionKind.Work when f.WorkBoat >= 0 && v.BoatById(f.WorkBoat) is { } boat => boat.HasMaterial
                ? "baut ein Boot"
                : f.Carried != null ? $"bringt Holz{carried} zum Boot" : "holt Holz für ein Boot",
            ActionKind.Gather => $"sammelt Beeren{carried}, weil das Lager {(v.StorageFood / System.Math.Max(1, v.Members.Count) < 30 ? "fast leer" : "noch nicht voll")} ist",
            ActionKind.Haul when f.Carried != null => $"trägt {f.Carried.Name}{carried} ins Lager",
            ActionKind.Haul => "holt einen herumliegenden Stapel ins Lager",
            ActionKind.Work when f.WorkForm >= 0 && w.Building.FormPlotById(f.WorkForm) is { } fp && fp.NextBlock(w.Tick) is { } block => block.HasMaterial
                ? $"baut {An(fp)}: {ToolState.FormNameOf(block.Kind)} aus {block.Material.Name}"
                : f.Carried != null ? $"bringt {f.Carried.Name}{carried} {Zu(fp)}" : $"holt {block.Material.Name} {Fuer(fp)}",
            ActionKind.Work when f.WorkGoal >= 0 && v.GatherGoalById(f.WorkGoal) is { } goal => f.Carried == goal.Good
                ? $"bringt {goal.Good.Name}{carried} ins Lager, weil dort erst {goal.Stored(w):0} von {goal.Target:0} liegen"
                : $"sammelt {goal.Good.Name}, weil im Lager erst {goal.Stored(w):0} von {goal.Target:0} liegen",
            ActionKind.Work when f.WorkPlot >= 0 && v.Farms.TryGetValue(f.WorkPlot, out var farm) => farm.Stage == FarmStage.Planned
                ? $"rodet einen Acker, weil du ihn mit Dringlichkeit {farm.Urgency} geplant hast"
                : f.Carried != null ? $"bringt Saatgut{carried} zum Acker" : "holt Saatgut für einen Acker",
            ActionKind.Work when f.WorkPlan >= 0 && w.Building.Plan(f.WorkPlan) is { } plan => BuildText(plan, f, w, carried),
            ActionKind.Work => "arbeitet an einem Bauplan",
            ActionKind.Hunt => $"jagt, weil {p} Hunger hat und nichts anderes zu essen findet",
            ActionKind.Flee => "flieht vor einem Raubtier",
            ActionKind.Alert => "beobachtet wachsam ein Raubtier, das nicht näherkommt",
            ActionKind.Warm => WarmText(f, w, p),
            _ => "zieht in der Nähe des Dorfs umher",
        };
    }

    /// <summary>Was ihm gerade Spaß gemacht hat, für die Gedankenblase.</summary>
    private static string? FunWords(Foermling f) => f.LastFun switch
    {
        FunKind.Bed => "Herrlich geschlafen!", FunKind.BadBed => "Was für eine Nacht …", FunKind.Fire => "Juhu, es brennt!",
        FunKind.Rack => "Das wird lecker!", FunKind.Taste => "Mmh!",
        FunKind.Caught => "Hab dich!", FunKind.Penned => "Willkommen zu Hause!", FunKind.Angled => "Was für ein Fang!", FunKind.OwnBed => "Das ist jetzt mein Bett!",
        FunKind.Cozy => "So ist es gemütlich!", FunKind.LostBed => "Mein Bett ist weg …", FunKind.Tended => "Lasst es euch schmecken!", _ => null,
    };

    /// <summary>Wie groß die Freude ist, woher sie kommt und was sie bewirkt, fürs Infofenster; leer ohne Freude.</summary>
    public static string JoyText(Foermling f)
    {
        if (f.Joy <= 0.05f) return "";
        string size = f.Joy > 0.66f ? "groß" : f.Joy > 0.33f ? "spürbar" : "ein wenig";
        var liked = f.KnownSpots.Where(k => k.Fun > 0.3f).OrderByDescending(k => k.Fun).FirstOrDefault();
        return $"Freude: {size} (packt lieber an, arbeitet {f.Joy * 25f:0} % schneller, ermüdet {f.Joy * 25f:0} % langsamer)"
            + (liked != null ? $"\nIst gern hier: {Spot.NameOf(liked.Kind)}" : "");
    }

    /// <summary>Das Bett, in dem er gerade liegt, oder null.</summary>
    private static Spot? BedOf(Foermling f, World w) => f is { Action: ActionKind.Sleep, AtSpot: true } ? w.Building.SpotById(f.UseSpot) : null;

    private static string BuildText(Kringelheim.Sim.Bauen.BuildPlan plan, Foermling f, World w, string carried)
    {
        // Akkusativ mit Artikel: eine Wand, eine Tür, einen Boden, eine Decke
        string part = (plan.Key.Kind == Kringelheim.Sim.Bauen.PartKind.Floor ? "einen " : "eine ") + ToolState.PartName(plan.Key.Kind);
        var t = w.Terrain;
        if (plan.Site.FieldsUnder(t, plan.Key).Any(i => i >= 0 && t.Layers[i] != plan.Site.Layer)) return $"ebnet den Boden für {part} ein";
        if (!plan.HasMaterial)
            return f.Carried?.Id == plan.Material.Good ? $"bringt {plan.Material.Name}{carried} für {part}" : $"holt {plan.Material.Name} für {part}";
        return $"baut {part} aus {plan.Material.Name} (Dringlichkeit {ToolState.DringlichkeitsName(plan.Urgency)})";
    }

    // Bauräume ohne Gebäudetyp heißen „Bau“ (der), Gebäudetypen wie die Feuerstelle sind weiblich.

    /// <summary>Am Feuer (M1 Schritt 6): wohin, warum, und ob er schon da ist.</summary>
    private static string WarmText(Foermling f, World w, string p)
    {
        string why = f.WarmBecauseCold ? $"weil {p} friert" : "weil es Abend ist";
        bool there = f.TargetField >= 0 && w.Terrain.CoordOf(f.Field).DistanceTo(w.Terrain.CoordOf(f.TargetField)) <= 1;
        return there ? $"wärmt sich am Feuer, {why}, und freut sich darüber" : $"geht ans Feuer, {why}";
    }
    private static string An(Kringelheim.Sim.Bauen.FormPlot p) => p.Type == null ? "am Bau" : $"an der {p.Name}";
    private static string Zu(Kringelheim.Sim.Bauen.FormPlot p) => p.Type == null ? "zum Bau" : $"zur {p.Name}";
    private static string Fuer(Kringelheim.Sim.Bauen.FormPlot p) => p.Type == null ? "für den Bau" : $"für die {p.Name}";

    public static string ShapeName(FormShape s) => s switch
    {
        FormShape.Circle => "Kreis", FormShape.Triangle => "Dreieck", _ => "Quadrat",
    };
}
