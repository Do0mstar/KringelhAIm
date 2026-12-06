using System;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Godot;

namespace Kringelheim.Game.Viewer;

/// <summary>
/// Zuschauer-Zugang (Testversion): F9 oder "-- --zuschauer" startet einen kleinen Webserver im Spiel.
/// Am Handy öffnet man http://&lt;IP&gt;:8765, gibt die PIN ein und fliegt als Drohne über die Welt, nur zum Ansehen.
/// Die PIN entsteht bei jedem Start neu; F9 beendet den Zugang und meldet alle Zuschauer ab.
/// Port mit "-- --zuschauer-port=N".
/// </summary>
public partial class ViewerServer : Node
{
    [Export] public NodePath HostPath { get; set; } = "../SimulationHost";
    [Export] public NodePath UiPath { get; set; } = "../UI";
    public const int DefaultPort = 8765;
    /// <summary>So oft wird der Zustand (Tiere, Förmlinge, Uhrzeit) neu verpackt.</summary>
    private const double StateInterval = 0.25;
    /// <summary>So oft das Gelände (Farben, Wasser, Bäume); es ändert sich langsam.</summary>
    private const double TerrainInterval = 5;

    private SimulationHost _host = null!;
    private ViewerHttp? _http;
    private Label _label = null!;
    private double _stateTimer, _terrainTimer;
    private string _address = "";
    private string? _error;
    /// <summary>Meldungen des Servers (andere Threads), auf dem Hauptthread ausgegeben.</summary>
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _messages = new();

    public override void _Ready()
    {
        _host = GetNode<SimulationHost>(HostPath);
        _label = new Label
        {
            AnchorLeft = 1, AnchorRight = 1, OffsetLeft = -460, OffsetRight = -12, OffsetTop = 10,
            HorizontalAlignment = HorizontalAlignment.Right, Visible = false,
        };
        _label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.7f));
        _label.AddThemeConstantOverride("outline_size", 6);
        GetNode(UiPath).CallDeferred(Node.MethodName.AddChild, _label); // UI ist beim eigenen _Ready noch nicht fertig
        if (OS.GetCmdlineUserArgs().Contains("--zuschauer")) Start();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        // nicht F8: Damit beendet Godot jedes Spiel, das aus dem Editor gestartet wurde
        if (e is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F9 }) return;
        if (_http == null) Start(); else Stop();
    }

    private static int Port =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--zuschauer-port="))?[17..] is { } p && int.TryParse(p, out var v) ? v : DefaultPort;

    private void Start()
    {
        string pin = System.Security.Cryptography.RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");
        try
        {
            _http = new ViewerHttp(Port, pin, LoadPage()) { Log = _messages.Enqueue };
            _error = null;
        }
        catch (Exception ex)
        {
            _http = null;
            _error = $"Zuschauer-Zugang ging nicht an (Port {Port}): {ex.Message}";
            GD.PrintErr(_error);
        }
        _address = $"http://{LocalAddress()}:{Port}";
        _stateTimer = _terrainTimer = 0;
        _label.Visible = true;
        if (_http != null) GD.Print($"Zuschauer-Zugang an: {_address}  PIN {pin}");
    }

    private void Stop()
    {
        _http?.Dispose();
        _http = null;
        _label.Visible = false;
        GD.Print("Zuschauer-Zugang aus");
    }

    public override void _Process(double delta)
    {
        while (_messages.TryDequeue(out var msg)) GD.Print(msg);
        if (_http == null)
        {
            if (_error != null) _label.Text = _error + "\nF8 erneut versuchen";
            return;
        }
        var sim = _host.Sim;
        _terrainTimer -= delta;
        if (_terrainTimer <= 0)
        {
            _terrainTimer = TerrainInterval;
            _http.Terrain = ViewerSnapshot.Terrain(sim);
        }
        _stateTimer -= delta;
        if (_stateTimer <= 0)
        {
            _stateTimer = StateInterval;
            int viewers = _http.ActiveViewers;
            _http.State = ViewerSnapshot.State(sim, viewers);
            _label.Text = $"Zuschauer: {_address}   PIN {_http.Pin}   ({viewers} da)\nF8 beendet den Zugang";
        }
    }

    public override void _ExitTree() => _http?.Dispose();

    /// <summary>Die Viewer-Seite steckt als eingebettete Ressource in der Assembly (siehe csproj).</summary>
    private static byte[] LoadPage()
    {
        using var s = typeof(ViewerServer).Assembly.GetManifestResourceStream("Kringelheim.Viewer.index.html")
                      ?? throw new InvalidOperationException("Viewer-Seite fehlt in der Assembly");
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>Die Adresse im Heimnetz (für Handys im selben WLAN); von außen gilt die öffentliche IP des Routers.</summary>
    private static string LocalAddress()
    {
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                if (ni.GetIPProperties().GatewayAddresses.Count == 0) continue; // virtuelle Adapter ohne Gateway überspringen
                foreach (var a in ni.GetIPProperties().UnicastAddresses)
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork) return a.Address.ToString();
            }
        }
        catch { /* dann eben localhost */ }
        return "localhost";
    }
}
