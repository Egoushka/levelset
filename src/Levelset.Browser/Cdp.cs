using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Levelset.Browser;

public sealed class CdpException(string message) : Exception(message);

/// <summary>A Chrome DevTools Protocol connection over one WebSocket; commands are matched to replies by id.</summary>
internal sealed class CdpConnection : IAsyncDisposable
{
    private readonly ClientWebSocket _ws = new();
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonNode>> _pending = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private Task _reader = Task.CompletedTask;
    private int _next;

    public event Action<string, JsonNode, string?>? OnEvent;

    public static async Task<CdpConnection> ConnectAsync(string url, CancellationToken ct)
    {
        var c = new CdpConnection();
        await c._ws.ConnectAsync(new Uri(url), ct);
        c._reader = Task.Run(c.ReadLoop);
        return c;
    }

    public async Task<JsonNode> SendAsync(string method, JsonObject? args, string? session, CancellationToken ct)
    {
        var id = Interlocked.Increment(ref _next);
        var tcs = new TaskCompletionSource<JsonNode>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;
        var msg = new JsonObject { ["id"] = id, ["method"] = method, ["params"] = args ?? new JsonObject() };
        if (session is not null) msg["sessionId"] = session;
        var bytes = Encoding.UTF8.GetBytes(msg.ToJsonString());
        await _sendLock.WaitAsync(ct);
        try { await _ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct); }
        finally { _sendLock.Release(); }
        using var reg = ct.Register(() => tcs.TrySetCanceled(ct));
        return await tcs.Task;
    }

    public async Task TrySendAsync(string method, JsonObject? args, string? session, CancellationToken ct)
    {
        try { await SendAsync(method, args, session, ct); }
        catch (Exception e) when (e is CdpException or WebSocketException or OperationCanceledException or InvalidOperationException) { /* best effort: the connection is already gone */ }
    }

    private async Task ReadLoop()
    {
        var buffer = new byte[64 * 1024];
        try
        {
            while (_ws.State == WebSocketState.Open && !_stop.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult r;
                do
                {
                    r = await _ws.ReceiveAsync(buffer, _stop.Token);
                    if (r.MessageType == WebSocketMessageType.Close) return;
                    ms.Write(buffer, 0, r.Count);
                } while (!r.EndOfMessage);

                var node = JsonNode.Parse(ms.ToArray())!;
                if (node["id"] is { } idNode)
                {
                    if (!_pending.TryRemove(idNode.GetValue<int>(), out var tcs)) continue;
                    if (node["error"] is { } err) tcs.TrySetException(new CdpException(err["message"]?.ToString() ?? "protocol error"));
                    else tcs.TrySetResult(node["result"] ?? new JsonObject());
                }
                else if (node["method"] is { } m)
                {
                    OnEvent?.Invoke(m.ToString(), node["params"] ?? new JsonObject(), node["sessionId"]?.ToString());
                }
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or JsonException) { /* reader ends when the socket closes or a frame is not JSON */ }
        finally
        {
            foreach (var p in _pending.Values) p.TrySetException(new CdpException("Target closed"));
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        // derive: a reader that has not ended after the socket closed is stuck; give it a moment, then move on
        try { await _reader.WaitAsync(TimeSpan.FromSeconds(2)); } catch (Exception e) when (e is TimeoutException or OperationCanceledException) { /* a stuck reader must not block disposal */ }
        _ws.Dispose();
        _stop.Dispose();
    }
}

/// <summary>A headless Chrome or Chromium started with a throwaway profile and a DevTools port picked by the OS.</summary>
internal sealed partial class ChromeProcess : IDisposable
{
    private static readonly string[] PathNames =
        ["google-chrome-stable", "google-chrome", "chromium", "chromium-browser", "chrome", "chrome.exe", "msedge"];

    private static readonly string[] KnownFiles =
    [
        "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
        "/Applications/Chromium.app/Contents/MacOS/Chromium",
        @"C:\Program Files\Google\Chrome\Application\chrome.exe",
        @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
    ];

    // Where Playwright keeps a browser inside one "chromium-N" or "chromium_headless_shell-N" folder.
    private static readonly (string Prefix, string[] Binaries)[] PlaywrightBuilds =
    [
        ("chromium_headless_shell-",
        [
            "chrome-headless-shell-linux64/chrome-headless-shell",
            "chrome-headless-shell-mac-arm64/chrome-headless-shell",
            "chrome-headless-shell-mac-x64/chrome-headless-shell",
            "chrome-headless-shell-win64/chrome-headless-shell.exe",
        ]),
        ("chromium-",
        [
            "chrome-linux64/chrome",
            "chrome-linux/chrome",
            "chrome-mac/Chromium.app/Contents/MacOS/Chromium",
            "chrome-win64/chrome.exe",
        ]),
    ];

    internal const string NotFound = "No Chrome or Chromium found; install one, or set LEVELSET_CHROME_PATH to a browser binary "
        + "or PLAYWRIGHT_BROWSERS_PATH to a Playwright browser folder.";

    private readonly Process _process;
    private readonly string _profile;

    public string WebSocketUrl { get; }

    private ChromeProcess(Process process, string profile, string url)
    {
        _process = process;
        _profile = profile;
        WebSocketUrl = url;
    }

    public static async Task<ChromeProcess> LaunchAsync(BrowserOptions options, CancellationToken ct)
    {
        var exe = Find(options) ?? throw new InvalidOperationException(NotFound);
        var profile = Directory.CreateTempSubdirectory("levelset-chrome-").FullName;
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (var a in new[]
                 {
                     "--headless=new", "--remote-debugging-port=0", $"--user-data-dir={profile}", "--no-sandbox", "--disable-dev-shm-usage",
                     "--disable-gpu", "--no-first-run", "--no-default-browser-check", "--disable-extensions", "--mute-audio", "about:blank",
                 })
            psi.ArgumentList.Add(a);

        var process = Process.Start(psi) ?? throw new InvalidOperationException("Chrome did not start.");
        process.OutputDataReceived += static (_, _) => { };
        process.BeginOutputReadLine();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            // derive: Chrome prints its DevTools URL within moments of start; a launch with none is hung
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            while (true)
            {
                var line = await process.StandardError.ReadLineAsync(timeout.Token)
                           ?? throw new InvalidOperationException("Chrome exited before it opened the DevTools port.");
                var m = Listening().Match(line);
                if (m.Success)
                {
                    _ = Task.Run(async () => { while (await process.StandardError.ReadLineAsync() is not null) { } }, CancellationToken.None);
                    return new ChromeProcess(process, profile, m.Groups[1].Value);
                }
            }
        }
        catch
        {
            Kill(process, profile);
            throw;
        }
    }

    internal static string? Find(BrowserOptions o)
    {
        if (!string.IsNullOrWhiteSpace(o.ExecutablePath)) return o.ExecutablePath;
        var names = o.Channel == "chrome" ? PathNames.Where(n => n.StartsWith("google-chrome") || n.StartsWith("chrome")) : PathNames;
        var dirs = (o.Env("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var name in names)
            foreach (var dir in dirs)
            {
                var f = Path.Combine(dir, name);
                if (File.Exists(f)) return f;
            }

        return (o.KnownFiles ?? KnownFiles).FirstOrDefault(File.Exists) ?? FindInPlaywright(o.Env, dirs);
    }

    /// <summary>The newest browser Playwright downloaded, headless shell first: in PLAYWRIGHT_BROWSERS_PATH, in its
    /// default caches, or in an "ms-playwright" folder beside a PATH folder (a tools prefix with bin next to it).</summary>
    private static string? FindInPlaywright(Func<string, string?> env, string[] pathDirs)
    {
        var roots = new List<string>();
        void Add(string? parent, params string[] parts)
        {
            if (!string.IsNullOrWhiteSpace(parent)) roots.Add(Path.Combine([parent, .. parts]));
        }

        Add(env("PLAYWRIGHT_BROWSERS_PATH"));
        Add(env("HOME"), ".cache", "ms-playwright");
        Add(env("HOME"), "Library", "Caches", "ms-playwright");
        Add(env("LOCALAPPDATA"), "ms-playwright");
        foreach (var dir in pathDirs) Add(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(dir)), "ms-playwright");

        foreach (var (prefix, binaries) in PlaywrightBuilds)
            foreach (var root in roots.Where(Directory.Exists))
                foreach (var build in Revisions(root, prefix))
                    if (binaries.Select(b => Path.Combine(build, b)).FirstOrDefault(File.Exists) is { } found)
                        return found;
        return null;
    }

    private static IEnumerable<string> Revisions(string root, string prefix)
    {
        try
        {
            return Directory.GetDirectories(root, prefix + "*")
                .Select(d => (Dir: d, Ok: int.TryParse(Path.GetFileName(d)[prefix.Length..], out var n), Number: n))
                .Where(d => d.Ok).OrderByDescending(d => d.Number).Select(d => d.Dir).ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    public void Dispose() => Kill(_process, _profile);

    private static void Kill(Process p, string profile)
    {
        try { if (!p.HasExited) p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { /* the process already exited */ }
        p.Dispose();
        try { Directory.Delete(profile, recursive: true); } catch (IOException) { /* throwaway profile; a locked file is left to the OS temp cleanup */ } catch (UnauthorizedAccessException) { /* same */ }
    }

    [GeneratedRegex(@"DevTools listening on (ws://\S+)")]
    private static partial Regex Listening();
}
