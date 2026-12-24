using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Kringelheim.Game.Views;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;
using Kringelheim.Sim.Welt;

namespace Kringelheim.Game.Ui;

/// <summary>
/// Infofenster (ADR 0017) rechts unter der oberen Leiste: Reiter für Tier und Feld,
/// Knöpfe für Kamerafolge und Schließen. Worte statt Zahlen (ADR 0017); die Rohwerte
/// der Auswahl stehen in der Entwickleransicht auf F3. Ersetzt das alte Textpanel
/// des <see cref="Observer"/>.
/// </summary>
public partial class InfoWindow : PanelContainer
{
    private Observer _observer = null!;
    private SimulationHost _host = null!;
    private Label _titel = null!, _tierText = null!, _feldText = null!;
    private TabContainer _reiter = null!;
    private Button _folgen = null!, _sicht = null!;
    private VBoxContainer _leute = null!;
    private Label _leuteTitel = null!, _sternText = null!;
    private StarView _stern = null!;
    private const int SternReiter = 2;

    private Creature? _gezeigtesTier;
    private int _gezeigtesFeld = -2;
    private string _titelGezeigt = "", _tierGezeigt = "", _feldGezeigt = "";

    // Anzeigetexte aus Namen: Godot-frei, Kringelheim.Game.Tests prüft, dass jeder ActionKind einen Eintrag hat
    private static readonly Dictionary<ActionKind, string> ActionNames = Namen.Aktionen;
    private static readonly Dictionary<DeathCause, string> DeathNames = Namen.Todesursachen;

    public void Setup(Observer observer, SimulationHost host)
    {
        _observer = observer;
        _host = host;
        _titel = GetNode<Label>("%Titel");
        _reiter = GetNode<TabContainer>("%Reiter");
        _tierText = GetNode<Label>("%TierText");
        _feldText = GetNode<Label>("%FeldText");
        _folgen = GetNode<Button>("%FolgenKnopf");
        _sicht = GetNode<Button>("%SichtKnopf");
        _sicht.Pressed += () => _vermutung = !_vermutung;
        _leute = GetNode<VBoxContainer>("%Leute");
        _leuteTitel = GetNode<Label>("%LeuteTitel");
        _stern = GetNode<StarView>("%Stern");
        // Das Fenster wächst mit dem Inhalt, schrumpft aber nicht von selbst
        _reiter.TabChanged += _ => SetDeferred(Control.PropertyName.Size, new Vector2(Size.X, 0));
        _sternText = GetNode<Label>("%SternText");
        for (int i = 0; i < MaxLeute; i++)
        {
            int k = i;
            var knopf = new Button { Visible = false, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, TooltipText = "Beziehung ansehen", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            knopf.AddThemeFontSizeOverride("font_size", 16); // Anlass und Zeit sollen in eine Zeile passen
            knopf.Pressed += () => WaehlePerson(k);
            _leute.AddChild(knopf);
            _leuteKnoepfe.Add(knopf);
        }
        _folgen.Pressed += () => _observer.WechsleFollow();
        GetNode<Button>("%SchliessenKnopf").Pressed += () => _observer.AuswahlAufheben();
    }

    public override void _Process(double delta)
    {
        var tier = _observer.Auswahl;
        int feld = _observer.Feldauswahl;
        if (tier == null && feld < 0) { Visible = false; return; }
        Visible = true;

        // rechts unter der oberen Leiste; das Fenster wächst mit dem Inhalt nach unten
        var sicht = GetViewport().GetVisibleRect().Size;
        var leiste = GetNodeOrNull<Control>("../TopBar");
        float oben = leiste is { Visible: true } ? leiste.Size.Y + 12 : 12;
        Position = new Vector2(sicht.X - Size.X - 12, oben);

        // Reiter nur bei neuer Auswahl wechseln, damit man den anderen Reiter in Ruhe ansehen kann
        if (!ReferenceEquals(tier, _gezeigtesTier) || feld != _gezeigtesFeld)
        {
            _gezeigtesTier = tier;
            _gezeigtesFeld = feld;
            _reiter.CurrentTab = tier != null ? 0 : 1;
        }

        // Stern nur zwischen der Spielfigur und einem anderen lebenden Förmling
        var ich = _host.Sim.World.Village.Player;
        bool stern = tier is Foermling { Alive: true } && ich != null && tier != ich;
        if (_reiter.IsTabHidden(SternReiter) == stern)
        {
            if (!stern && _reiter.CurrentTab == SternReiter) _reiter.CurrentTab = 0;
            _reiter.SetTabHidden(SternReiter, !stern);
        }
        ZeigeLeute(tier as Foermling);
        if (stern && _reiter.CurrentTab == SternReiter) ZeigeStern((Foermling)tier!, ich!);

        if (tier != null)
        {
            _folgen.Visible = true;
            _folgen.SetPressedNoSignal(_observer.Follow);
            ZeigeTitel(tier is Foermling f ? f.Name : tier.Species.Name);
            var text = DescribeTier(tier);
            if (text != _tierGezeigt) { _tierGezeigt = text; _tierText.Text = text; }
        }
        else
        {
            _folgen.Visible = false;
            ZeigeTitel(_host.Sim.World.Terrain.Layers[feld] == 0 ? "Meer" : "Feld");
            var text = DescribeField(feld);
            if (text != _feldGezeigt) { _feldGezeigt = text; _feldText.Text = text; }
        }
    }

    private void ZeigeTitel(string titel)
    {
        if (titel != _titelGezeigt) { _titelGezeigt = titel; _titel.Text = titel; }
    }

    /// <summary>Das gewählte Tier: Förmling mit Worten für Bedürfnisse, Merkmale und Tragegut; Tier mit Handlung.</summary>
    private string DescribeTier(Creature c)
    {
        var w = _host.Sim.World;
        var sb = new StringBuilder();
        if (c is Foermling f)
        {
            sb.AppendLine($"{Thoughts.ShapeName(f.Shape)}, {(f.Female ? "weiblich" : "männlich")}, {f.Age / w.Calendar.DaysPerYear:0} Jahre");
            if (!f.Alive) { sb.AppendLine(); sb.AppendLine($"ist {VillageSystem.DeathText(f.Cause)}"); return sb.ToString(); }
            sb.AppendLine($"{f.Name} {Thoughts.Explain(f, w)}.");
            sb.AppendLine();
            AppendNeeds(sb, f.Hunger, f.Thirst, f.Tiredness, f.Health);
            sb.AppendLine();
            sb.AppendLine($"Mut: {Words.Mut(f.Courage)}, Fleiß: {Words.Fleiss(f.Diligence)}, Geselligkeit: {Words.Gesellig(f.Sociability)}");
            if (f.Likings.Count > 0) sb.AppendLine(BondWords.Likings(f.Likings));
            if (Thoughts.JoyText(f) is { Length: > 0 } joy) sb.AppendLine(joy);
            sb.AppendLine();
            sb.AppendLine(f.Carried != null ? $"Trägt: {f.CarriedAmount:0} {f.Carried.Name}" : "Trägt nichts");
            sb.AppendLine("Zuhause: noch keins");
            sb.AppendLine($"Temperatur: {Words.Temperature(EcologyState.ToCelsius(w.Ecology.Temperature[f.Field]))}");
            return sb.ToString().TrimEnd();
        }
        sb.AppendLine($"{(c.Female ? "weiblich" : "männlich")}, {(c.Age >= w.Calendar.DaysPerYear ? $"{c.Age / w.Calendar.DaysPerYear:0.0} Jahre" : $"{c.Age:0} Tage")}{(c.IsAdult ? "" : ", Jungtier")}");
        if (!c.Alive) { sb.AppendLine(); sb.AppendLine($"ist {DeathNames.GetValueOrDefault(c.Cause, "gestorben")}"); return sb.ToString(); }
        sb.AppendLine();
        if (c.Pen != null) sb.AppendLine("lebt im Gehege");
        if (c.LedBy is { } by) sb.AppendLine($"wird von {by.Name} ins Gehege geführt");
        sb.AppendLine($"Handlung: {ActionNames[c.Action]}");
        AppendNeeds(sb, c.Hunger, c.Thirst, c.Tiredness, c.Health);
        if (c.IsPregnant) sb.AppendLine($"trächtig ({c.PregnantDays:0.0} von {c.Species.Gestation:0} Tagen)");
        sb.AppendLine($"Temperatur: {Words.Temperature(EcologyState.ToCelsius(w.Ecology.Temperature[c.Field]))}");
        sb.AppendLine();
        sb.Append(_observer.SinnenInfo(c));
        return sb.ToString();
    }

    // ---------- Beziehungen (Plan Beziehungen, 2.10) ----------

    private readonly List<Button> _leuteKnoepfe = new();
    private readonly List<int> _leuteIds = new();
    private bool _vermutung;
    private string _sternGezeigt = "", _leuteGezeigt = "";

    /// <summary>
    /// Bis zu fünf Personen unter den Angaben zu einem Förmling: bei der Spielfigur ihre eigenen Beziehungen, bei anderen nur,
    /// was die Spielfigur gesehen hat. Ein Klick wählt die Person und zeigt den Stern.
    /// </summary>
    private void ZeigeLeute(Foermling? f)
    {
        var w = _host.Sim.World;
        var ich = w.Village.Player;
        _leute.Visible = f is { Alive: true };
        if (!_leute.Visible) return;
        IEnumerable<(int Id, Bond Bond)> alle = f == ich ? f!.Bonds.Select(b => (b.Key, b.Value))
            : ich == null ? System.Array.Empty<(int, Bond)>() : ich.Guesses.Where(g => g.Key.From == f!.Id).Select(g => (g.Key.To, g.Value));
        var liste = alle.Where(b => b.Bond.Experiences.Count > 0)
            .OrderByDescending(b => b.Bond.Experiences.Max(e => e.Tick)).ThenBy(b => b.Id).Take(MaxLeute).ToList();
        string titel = f == ich ? liste.Count > 0 ? "Beziehungen:" : "Beziehungen: noch keine"
            : liste.Count > 0 ? $"Was du von {f!.Name} und anderen weißt:" : $"Du weißt noch nicht, wie {f!.Name} zu den anderen steht";
        if (titel != _leuteGezeigt) _leuteTitel.Text = _leuteGezeigt = titel;
        _leuteIds.Clear();
        for (int i = 0; i < MaxLeute; i++)
        {
            var knopf = _leuteKnoepfe[i];
            knopf.Visible = i < liste.Count;
            if (i >= liste.Count) continue;
            var (id, bond) = liste[i];
            _leuteIds.Add(id);
            string text = $"{(id == ich?.Id ? "du" : bond.Name)}: {BondWords.Reason(bond, w.Tick, w.Calendar)}";
            if (knopf.Text != text) knopf.Text = text;
        }
    }

    private const int MaxLeute = 5;

    private void WaehlePerson(int k)
    {
        if (k >= _leuteIds.Count) return;
        var dorf = _host.Sim.World.Village;
        // „du“ in der Liste eines anderen meint den Stern zwischen beiden, also bei ihm bleiben
        if (dorf.Player?.Id != _leuteIds[k])
        {
            if (dorf.Members.Find(m => m.Id == _leuteIds[k] && m.Alive) is not { } person) return;
            _observer.WaehleTier(person);
            _gezeigtesTier = person;
            _gezeigtesFeld = _observer.Feldauswahl;
        }
        _reiter.CurrentTab = SternReiter;
    }

    /// <summary>Der Stern zwischen der Spielfigur und dem gewählten Förmling, in einer der beiden Blickrichtungen.</summary>
    private void ZeigeStern(Foermling f, Foermling ich)
    {
        var w = _host.Sim.World;
        var bond = _vermutung ? ich.Guesses.GetValueOrDefault((f.Id, ich.Id)) : ich.Bonds.GetValueOrDefault(f.Id);
        _stern.Show(bond, _vermutung, w.Tick, w.Calendar);
        var sb = new StringBuilder(string.Join("\n", BondWords.Sentences(bond, f.Name, _vermutung, w.Tick, w.Calendar)));
        if (bond?.Strongest(w.Tick, w.Calendar) != null) sb.Append($"\n\nErinnerung: {BondWords.Reason(bond, w.Tick, w.Calendar)}");
        string knopf = _vermutung ? $"Wie {f.Name} dich vermutlich sieht" : $"Was du für {f.Name} empfindest";
        if (_sicht.Text != knopf) _sicht.Text = knopf;
        var text = sb.ToString();
        if (text != _sternGezeigt) _sternText.Text = _sternGezeigt = text;
    }

    /// <summary>Für Prüfbilder: den Stern öffnen, wahlweise mit der vermuteten Sicht des anderen.</summary>
    public void OeffneStern(bool vermutung) => (_vermutung, _reiter.CurrentTab) = (vermutung, SternReiter);

    private static void AppendNeeds(StringBuilder sb, float hunger, float durst, float muede, float gesund)
    {
        sb.AppendLine($"Hunger: {Words.Hunger(hunger)}");
        sb.AppendLine($"Durst: {Words.Durst(durst)}");
        sb.AppendLine($"Müde: {Words.Muede(muede)}");
        sb.AppendLine($"Gesundheit: {Words.Gesundheit(gesund)}");
    }

    /// <summary>Das gewählte Feld: Worte für Wind, Feuchte und Bewuchs; Vorräte und Baupläne mit ihren Mengen.</summary>
    private string DescribeField(int i)
    {
        var w = _host.Sim.World;
        var t = w.Terrain;
        var e = w.Ecology;
        var (col, row) = (i % t.Width, i / t.Width);
        var sb = new StringBuilder();
        sb.AppendLine(t.Layers[i] == 0 ? $"Meer ({col}, {row})" : $"Feld ({col}, {row}), Schicht {t.Layers[i]}");
        if (t.Layers[i] == 0) { AppendFish(sb, e, i); return sb.ToString(); }
        if (!w.Village.IsKnown(i)) { sb.Append("Unerforscht: die Spielfigur war noch nicht hier."); return sb.ToString(); }
        sb.AppendLine($"Wind: {Words.WindExposure(e.WindExposure[i])}");
        if (w.Village.Storage[i]) sb.AppendLine("Lager");
        if (w.Village.Farms.TryGetValue(i, out var farm))
        {
            string stage = farm.Stage switch
            {
                FarmStage.Planned => "geplant, noch zu roden",
                FarmStage.Tilled => farm.NoSeedUntil > w.Tick ? "gerodet, kein Saatgut zu finden" : "gerodet, wartet auf Saat",
                _ => "gesät",
            };
            sb.AppendLine($"Acker ({e.Plant(farm.Crop)?.Species.Name}): {stage}, Dringlichkeit {ToolState.DringlichkeitsName(farm.Urgency)}");
        }
        if (w.Village.BoatAt(i) is { } boat)
            sb.AppendLine(boat.Stage == BoatStage.Built
                ? $"Boot: {(boat.UserId >= 0 ? "draußen beim Fischen" : "liegt am Ufer")}"
                : $"Boot geplant: Holz {boat.Delivered:0}/{boat.Cost}, gebaut {boat.Progress / Boat.WorkDays * 100:0} %, Dringlichkeit {ToolState.DringlichkeitsName(boat.Urgency)}" + (boat.NoMaterialUntil > w.Tick ? ", kein Holz zu finden" : ""));
        else if (_observer.Tool.Werkzeug == Werkzeug.Boot && !Boat.IsShore(w, i))
            sb.AppendLine("Hier kann kein Boot liegen: kein tiefes Wasser (ab 30 cm) daneben");
        var fireSys = _host.Sim.Systems.OfType<FireSystem>().FirstOrDefault();
        // Frei Gebautes (ADR 0026): was hier erkannt ist und wie es darum steht
        foreach (var spot in w.Building.CraftAt(i)?.Spots ?? System.Array.Empty<Spot>())
            if (spot.Field == i) sb.AppendLine(Plaetze.Describe(spot, w));
        if (fireSys?.FireAt(i) is { } fire && (fire.SpotId < 0 || fire.Warm))
            sb.AppendLine("Feuer: " + Observer.FireState(fire, fireSys));
        var plaene = w.Building.Plans.Where(p => p.Site.WorkField(t, p.Key) == i).ToList();
        if (plaene.Count > 0)
        {
            sb.AppendLine($"Baupläne: {plaene.Count}");
            foreach (var p in plaene.Take(4))
                sb.AppendLine($"  {ToolState.PartName(p.Key.Kind)} aus {p.Material.Name}: Material {p.Delivered:0}/{p.Cost}, Dringlichkeit {ToolState.DringlichkeitsName(p.Urgency)}" +
                              (p.NoMaterialUntil > w.Tick ? ", kein Material zu finden" : ""));
        }
        if (_observer.Tool.Werkzeug == Werkzeug.Acker && e.Plant(_observer.Tool.Pflanze) is { } crop)
        {
            // wie gut die gewählte Pflanze hier gedeiht: Feuchte und Wärme
            float fit = crop.Species.MoistureFit(e.Moisture[i]);
            float warm = Mathf.Clamp((e.MeanTemperature[i] - crop.Species.MinTemp) / 0.3f, 0f, 1f);
            sb.AppendLine($"Für {crop.Species.Name}: Feuchte {Rate(fit)}, Wärme {Rate(warm)}");
        }
        foreach (var s in w.Stacks.On(i)) sb.AppendLine($"Stapel: {s.Amount:0} {s.Good.Name}");
        sb.AppendLine($"Temperatur: {Words.Temperature(EcologyState.ToCelsius(e.Temperature[i]))}");
        sb.AppendLine($"Feuchtigkeit: {Words.Moisture(e.Moisture[i])}");
        if (e.WaterDepth[i] > 0.005f) sb.AppendLine($"Wasser: {(e.WaterDepth[i] < 0.5f ? "flach" : "tief")}");
        if (e.Snow[i] > 0.01f) sb.AppendLine($"Schnee: {(e.Snow[i] < 0.3f ? "ein wenig" : "viel")}");
        if (e.Springs.Contains(i)) sb.AppendLine("Quelle");
        AppendFish(sb, e, i);
        sb.AppendLine("Bewuchs:");
        foreach (var p in e.Plants.Where(p => p.Density[i] > 0.01f).OrderByDescending(p => p.Density[i]))
            sb.AppendLine($"  {p.Species.Name} {Words.Density(p.Density[i])}");
        var hier = w.Creatures.On(i);
        if (hier.Count > 0)
            sb.AppendLine("Tiere: " + string.Join(", ", hier.GroupBy(c => c.Species.Name).Select(g => $"{g.Count()} {g.Key}")));
        return sb.ToString();
    }

    /// <summary>Fischbestände eines Feldes (ADR 0015).</summary>
    private static void AppendFish(StringBuilder sb, EcologyState e, int i)
    {
        var fish = e.Fish.Where(f => f.Density[i] > 0.01f).OrderByDescending(f => f.Density[i]).ToList();
        if (fish.Count == 0) return;
        sb.AppendLine("Fische:");
        foreach (var f in fish) sb.AppendLine($"  {f.Species.Name} {Words.Density(f.Density[i])}");
    }

    private static string Rate(float x) => x >= 0.7f ? "gut" : x >= 0.35f ? "mäßig" : x > 0.05f ? "schlecht" : "ungeeignet";
}