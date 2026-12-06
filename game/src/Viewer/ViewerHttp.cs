using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Kringelheim.Game.Viewer;

/// <summary>
/// Winziger HTTP-Server für den Zuschauer-Viewer (Testversion, ohne Vermittlungsserver). Bewusst auf
/// TcpListener gebaut: HttpListener bräuchte unter Windows Adminrechte für Zugriffe von außen.
/// Kennt nur vier Wege: die Seite, Anmelden mit PIN, Gelände und Zustand. Alles andere gibt 404.
/// Läuft auf eigenen Threads; die Daten setzt der Hauptthread als fertige Bytes (<see cref="Terrain"/>, <see cref="State"/>).
/// Ohne Godot, damit es sich außerhalb des Spiels prüfen lässt.
/// </summary>
public sealed class ViewerHttp : IDisposable
{
    /// <summary>Fehlversuche je Adresse, bevor sie gesperrt wird.</summary>
    public const int MaxFailsPerAddress = 5;
    public static readonly TimeSpan AddressLock = TimeSpan.FromMinutes(10);
    /// <summary>Fehlversuche aller Adressen je Minute, ab denen das Anmelden kurz ganz gesperrt wird.</summary>
    public const int MaxFailsPerMinute = 20;
    public const int MaxSessions = 16;
    private const int MaxRequestBytes = 8192;
    private const int MaxConnections = 48;

    private readonly TcpListener _listener;
    private readonly byte[] _page;
    private readonly byte[] _pin;
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _slots = new(MaxConnections);
    private readonly ConcurrentDictionary<string, DateTime> _sessions = new(); // Token → zuletzt gesehen
    private readonly object _lock = new();
    private readonly Dictionary<IPAddress, (int Fails, DateTime Until)> _fails = new();
    private readonly Queue<DateTime> _recentFails = new();
    private DateTime _globalLockUntil;

    public ViewerHttp(int port, string pin, byte[] page)
    {
        Port = port;
        Pin = pin;
        _pin = Encoding.ASCII.GetBytes(pin);
        _page = page;
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        _ = AcceptLoop();
    }

    public int Port { get; }
    public string Pin { get; }
    public volatile ViewerPayload? Terrain;
    public volatile ViewerPayload? State;

    /// <summary>Zuschauer, die sich in den letzten 15 Sekunden gemeldet haben.</summary>
    public int ActiveViewers
    {
        get
        {
            var cutoff = DateTime.UtcNow.AddSeconds(-15);
            int n = 0;
            foreach (var s in _sessions) if (s.Value > cutoff) n++;
            return n;
        }
    }

    /// <summary>Wird bei Ereignissen aufgerufen (Anmeldung, Sperre); auf einem Hintergrund-Thread.</summary>
    public Action<string>? Log;

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        _sessions.Clear();
    }

    private async Task AcceptLoop()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_stop.Token); }
            catch { break; }
            if (!await _slots.WaitAsync(0)) { client.Dispose(); continue; }
            _ = Task.Run(async () =>
            {
                try { await Handle(client); }
                catch { /* abgebrochene Verbindungen sind normal */ }
                finally { client.Dispose(); _slots.Release(); }
            });
        }
    }

    private sealed record Request(string Method, string Path, Dictionary<string, string> Headers, string Body);

    private async Task Handle(TcpClient client)
    {
        client.NoDelay = true;
        var remote = (client.Client.RemoteEndPoint as IPEndPoint)?.Address ?? IPAddress.None;
        if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
        using var stream = client.GetStream();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        var req = await Read(stream, timeout.Token);
        if (req == null) { await Send(stream, 400, "text/plain", "Bad Request"u8.ToArray(), false, timeout.Token); return; }

        bool gzip = req.Headers.TryGetValue("accept-encoding", out var enc) && enc.Contains("gzip");
        string path = req.Path.Split('?')[0];
        switch (req.Method, path)
        {
            case ("GET", "/"):
            case ("GET", "/index.html"):
                await Send(stream, 200, "text/html; charset=utf-8", _page, false, timeout.Token);
                return;
            case ("POST", "/api/login"):
                var (status, body) = Login(remote, req.Body);
                await Send(stream, status, "application/json", Encoding.UTF8.GetBytes(body), false, timeout.Token);
                return;
            case ("GET", "/api/terrain"):
            case ("GET", "/api/state"):
                if (!Authorized(req)) { await Send(stream, 401, "application/json", "{\"error\":\"Bitte neu anmelden.\"}"u8.ToArray(), false, timeout.Token); return; }
                var payload = path == "/api/terrain" ? Terrain : State;
                if (payload == null) { await Send(stream, 503, "application/json", "{\"error\":\"Noch keine Daten.\"}"u8.ToArray(), false, timeout.Token); return; }
                // Gelände nur schicken, wenn es neuer ist als das, was der Viewer schon hat
                if (path == "/api/terrain" && Query(req.Path, "v") is { } v && long.TryParse(v, out var have) && have == payload.Version)
                { await Send(stream, 204, "application/json", Array.Empty<byte>(), false, timeout.Token); return; }
                await Send(stream, 200, "application/json", gzip ? payload.Gzip : payload.Raw, gzip, timeout.Token);
                return;
            default:
                await Send(stream, 404, "text/plain", "Not Found"u8.ToArray(), false, timeout.Token);
                return;
        }
    }

    private bool Authorized(Request req)
    {
        if (!req.Headers.TryGetValue("x-token", out var token) || !_sessions.ContainsKey(token)) return false;
        _sessions[token] = DateTime.UtcNow;
        return true;
    }

    /// <summary>Prüft die PIN mit Sperren gegen Durchprobieren: je Adresse und insgesamt.</summary>
    private (int Status, string Body) Login(IPAddress remote, string body)
    {
        string pin = "";
        foreach (var part in body.Split('&'))
            if (part.StartsWith("pin=")) pin = Uri.UnescapeDataString(part[4..]).Trim();

        lock (_lock)
        {
            var now = DateTime.UtcNow;
            if (now < _globalLockUntil) return (429, "{\"error\":\"Zu viele Fehlversuche. Bitte in einer Minute noch mal.\"}");
            if (_fails.TryGetValue(remote, out var f) && now < f.Until) return (429, "{\"error\":\"Gesperrt. Bitte später noch mal.\"}");

            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(pin), _pin))
            {
                int fails = (f.Until != default && now >= f.Until ? 0 : f.Fails) + 1;
                _fails[remote] = (fails, fails >= MaxFailsPerAddress ? now + AddressLock : default);
                _recentFails.Enqueue(now);
                while (_recentFails.Count > 0 && now - _recentFails.Peek() > TimeSpan.FromMinutes(1)) _recentFails.Dequeue();
                if (_recentFails.Count >= MaxFailsPerMinute)
                {
                    _globalLockUntil = now.AddMinutes(1);
                    Log?.Invoke("Zuschauer: viele falsche PINs, Anmelden für eine Minute gesperrt");
                }
                if (fails >= MaxFailsPerAddress) Log?.Invoke($"Zuschauer: {remote} nach {fails} falschen PINs gesperrt");
                return (403, "{\"error\":\"Falsche PIN.\"}");
            }
            _fails.Remove(remote);
            if (_sessions.Count >= MaxSessions)
            {
                // die am längsten stille Sitzung fliegt raus
                string? oldest = null; DateTime t = DateTime.MaxValue;
                foreach (var s in _sessions) if (s.Value < t) { t = s.Value; oldest = s.Key; }
                if (oldest != null) _sessions.TryRemove(oldest, out _);
            }
            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            _sessions[token] = now;
            Log?.Invoke($"Zuschauer angemeldet: {remote}");
            return (200, $"{{\"token\":\"{token}\"}}");
        }
    }

    private static string? Query(string path, string key)
    {
        int q = path.IndexOf('?');
        if (q < 0) return null;
        foreach (var part in path[(q + 1)..].Split('&'))
            if (part.StartsWith(key + "=")) return Uri.UnescapeDataString(part[(key.Length + 1)..]);
        return null;
    }

    private static async Task<Request?> Read(NetworkStream stream, CancellationToken ct)
    {
        var buf = new byte[MaxRequestBytes];
        int len = 0, headerEnd = -1;
        while (headerEnd < 0)
        {
            if (len == buf.Length) return null;
            int r = await stream.ReadAsync(buf.AsMemory(len), ct);
            if (r == 0) return null;
            len += r;
            for (int i = Math.Max(0, len - r - 3); i + 3 < len; i++)
                if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n') { headerEnd = i; break; }
        }
        var lines = Encoding.ASCII.GetString(buf, 0, headerEnd).Split("\r\n");
        var first = lines[0].Split(' ');
        if (first.Length < 3) return null;
        var headers = new Dictionary<string, string>();
        foreach (var l in lines[1..])
        {
            int c = l.IndexOf(':');
            if (c > 0) headers[l[..c].Trim().ToLowerInvariant()] = l[(c + 1)..].Trim();
        }
        int bodyStart = headerEnd + 4;
        int contentLength = headers.TryGetValue("content-length", out var cl) && int.TryParse(cl, out var n) ? n : 0;
        if (contentLength < 0 || bodyStart + contentLength > buf.Length) return null;
        while (len < bodyStart + contentLength)
        {
            int r = await stream.ReadAsync(buf.AsMemory(len, bodyStart + contentLength - len), ct);
            if (r == 0) return null;
            len += r;
        }
        return new Request(first[0], first[1], headers, Encoding.UTF8.GetString(buf, bodyStart, contentLength));
    }

    private static async Task Send(NetworkStream stream, int status, string type, byte[] body, bool gzip, CancellationToken ct)
    {
        string reason = status switch
        {
            200 => "OK", 204 => "No Content", 400 => "Bad Request", 401 => "Unauthorized", 403 => "Forbidden",
            404 => "Not Found", 429 => "Too Many Requests", _ => "Service Unavailable",
        };
        var head = new StringBuilder()
            .Append($"HTTP/1.1 {status} {reason}\r\n")
            .Append($"Content-Type: {type}\r\n")
            .Append($"Content-Length: {body.Length}\r\n")
            .Append(gzip ? "Content-Encoding: gzip\r\n" : "")
            .Append("Cache-Control: no-store\r\n")
            .Append("X-Content-Type-Options: nosniff\r\n")
            .Append("Referrer-Policy: no-referrer\r\n")
            .Append("Connection: close\r\n\r\n");
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head.ToString()), ct);
        if (body.Length > 0) await stream.WriteAsync(body, ct);
    }
}
