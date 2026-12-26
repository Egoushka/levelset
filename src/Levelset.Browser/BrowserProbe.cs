using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Levelset.Browser;

public sealed class BrowserOptions
{
    /// <summary>A Chrome or Chromium binary; defaults to LEVELSET_CHROME_PATH, else the first one found on PATH, in its usual
    /// install folder or among the browsers Playwright downloaded.</summary>
    public string? ExecutablePath { get; init; } = Environment.GetEnvironmentVariable("LEVELSET_CHROME_PATH");

    /// <summary>"chrome" prefers the installed stable Chrome; defaults to LEVELSET_CHROME_CHANNEL.</summary>
    public string? Channel { get; init; } = Environment.GetEnvironmentVariable("LEVELSET_CHROME_CHANNEL");

    public int PageBudgetSeconds { get; init; } = 15;
    public int SettleMilliseconds { get; init; } = 3000;

    // What the lookup reads from the machine; tests replace both to get a machine with and without a browser.
    internal Func<string, string?> Env { get; init; } = Environment.GetEnvironmentVariable;
    internal string[]? KnownFiles { get; init; }
}

/// <summary>
/// Loads a page in headless Chrome with the recorder shim injected first. Nothing on the page is clicked, typed
/// into or submitted, and no tool is executed. One browser per probe, closed after use. Talks Chrome DevTools
/// Protocol directly; no browser is downloaded, a Chrome or Chromium already on the machine is used.
/// </summary>
public sealed class CdpBrowserProbe(BrowserOptions? options = null) : IBrowserProbe
{
    private static readonly string Shim = Resource("recorder.js");
    private static readonly string Collect = Resource("collect.js");
    private readonly BrowserOptions _options = options ?? new BrowserOptions();

    public async Task<BrowserResult> ProbeAsync(Uri url, bool allowPrivate, CancellationToken ct)
    {
        ChromeProcess? chrome = null;
        try
        {
            chrome = await ChromeProcess.LaunchAsync(_options, ct);
            await using var cdp = await CdpConnection.ConnectAsync(chrome.WebSocketUrl, ct);
            var version = (await cdp.SendAsync("Browser.getVersion", null, null, ct))["product"]!.ToString();

            var created = await cdp.SendAsync("Target.createTarget", new JsonObject { ["url"] = "about:blank" }, null, ct);
            var targetId = created["targetId"]!.ToString();
            var attached = await cdp.SendAsync("Target.attachToTarget", new JsonObject { ["targetId"] = targetId, ["flatten"] = true }, null, ct);
            var session = attached["sessionId"]!.ToString();

            var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            cdp.OnEvent += (method, args, sid) =>
            {
                switch (method)
                {
                    case "Fetch.requestPaused" when sid == session:
                        _ = DecideAsync(cdp, session, args, allowPrivate, ct);
                        break;
                    case "Page.javascriptDialogOpening" when sid == session:
                        _ = cdp.TrySendAsync("Page.handleJavaScriptDialog", new JsonObject { ["accept"] = false }, session, ct);
                        break;
                    case "Page.loadEventFired" when sid == session:
                        loaded.TrySetResult();
                        break;
                    case "Page.lifecycleEvent" when sid == session && args["name"]?.ToString() == "networkIdle":
                        idle.TrySetResult();
                        break;
                    case "Target.targetCreated":
                        var info = args["targetInfo"];
                        var newId = info?["targetId"]?.GetValue<string>();
                        if (newId != targetId && info?["type"]?.GetValue<string>() == "page")
                            _ = cdp.TrySendAsync("Target.closeTarget", new JsonObject { ["targetId"] = newId }, null, ct);
                        break;
                }
            };

            await cdp.SendAsync("Target.setDiscoverTargets", new JsonObject { ["discover"] = true }, null, ct);
            await cdp.SendAsync("Browser.setDownloadBehavior", new JsonObject { ["behavior"] = "deny" }, null, ct);
            await cdp.SendAsync("Page.enable", null, session, ct);
            await cdp.SendAsync("Page.setLifecycleEventsEnabled", new JsonObject { ["enabled"] = true }, session, ct);
            await cdp.SendAsync("Network.enable", null, session, ct);
            await cdp.SendAsync("Network.setBypassServiceWorker", new JsonObject { ["bypass"] = true }, session, ct);
            await cdp.SendAsync("Network.setUserAgentOverride",
                new JsonObject { ["userAgent"] = "Levelset/1 (+https://levelset.hrabovskyi.online/about)" }, session, ct);
            await cdp.SendAsync("Fetch.enable", new JsonObject { ["patterns"] = new JsonArray(new JsonObject { ["urlPattern"] = "*" }) }, session, ct);
            await cdp.SendAsync("Page.addScriptToEvaluateOnNewDocument", new JsonObject { ["source"] = Shim }, session, ct);

            var budget = TimeSpan.FromSeconds(_options.PageBudgetSeconds);
            var nav = await cdp.SendAsync("Page.navigate", new JsonObject { ["url"] = url.ToString() }, session, ct);
            if (nav["errorText"]?.ToString() is { Length: > 0 } navError) return Failed(navError);
            if (await Task.WhenAny(loaded.Task, Task.Delay(budget, ct)) != loaded.Task)
                return Failed($"Timeout {_options.PageBudgetSeconds * 1000}ms exceeded.");
            await Task.WhenAny(idle.Task, Task.Delay(5000, ct)); // a page that never idles is still read
            await Task.Delay(_options.SettleMilliseconds, ct);

            var eval = await cdp.SendAsync("Runtime.evaluate",
                new JsonObject { ["expression"] = "(" + Collect + ")()", ["returnByValue"] = true }, session, ct);
            if (eval["exceptionDetails"] is { } ex) return Failed(ex["text"]?.ToString() ?? "evaluation failed");
            return Parse(eval["result"]!["value"]!.ToString(), version);
        }
        catch (Exception e) when (e is CdpException or InvalidOperationException or System.ComponentModel.Win32Exception
                                      or System.Net.WebSockets.WebSocketException or IOException or TimeoutException)
        {
            return Failed(e.Message);
        }
        finally
        {
            chrome?.Dispose();
        }
    }

    private static BrowserResult Failed(string message) => new("none", null, [], false, 0, FirstLine(message));

    private static async Task DecideAsync(CdpConnection cdp, string session, JsonNode args, bool allowPrivate, CancellationToken ct)
    {
        var id = args["requestId"]!.ToString();
        try
        {
            if (await Allowed(args["request"]!["url"]!.ToString(), allowPrivate))
                await cdp.SendAsync("Fetch.continueRequest", new JsonObject { ["requestId"] = id }, session, ct);
            else
                await cdp.SendAsync("Fetch.failRequest", new JsonObject { ["requestId"] = id, ["errorReason"] = "BlockedByClient" }, session, ct);
        }
        catch (Exception e) when (e is CdpException or InvalidOperationException or System.Net.WebSockets.WebSocketException or OperationCanceledException)
        {
            // the page or browser is already gone
        }
    }

    private static async Task<bool> Allowed(string raw, bool allowPrivate)
    {
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var u)) return false;
        if (u.Scheme is "data" or "blob" or "about") return true;
        if (!UrlGuard.IsWebUrl(u)) return false;
        if (allowPrivate) return true;
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(u.Host);
            return addresses.Length > 0 && addresses.All(UrlGuard.IsPublic);
        }
        catch (System.Net.Sockets.SocketException) { return false; }
    }

    internal static BrowserResult Parse(string json, string chrome)
    {
        var root = JsonNode.Parse(json)!;
        var tools = new List<ToolDescriptor>();
        foreach (var t in root["tools"]!.AsArray())
            tools.Add(new ToolDescriptor("imperative", t!["name"]?.ToString(), t["description"]?.ToString(), t["inputSchema"]?.DeepClone(),
                t["outputSchema"]?.DeepClone(), t["annotations"] as JsonObject, t["hasExecute"]?.GetValue<bool>() ?? true,
                t["at"]?.GetValue<int>() ?? 0));
        foreach (var f in root["forms"]!.AsArray())
            tools.Add(FormTool(f!));
        return new BrowserResult(root["mode"]!.ToString(), chrome, tools, root["navigatorOnly"]!.GetValue<bool>(),
            root["textLength"]!.GetValue<int>(), null);
    }

    private static ToolDescriptor FormTool(JsonNode f)
    {
        var props = new JsonObject();
        var required = new JsonArray();
        foreach (var field in f["fields"]!.AsArray())
        {
            var type = field!["type"]?.ToString();
            var p = new JsonObject
            {
                ["type"] = type is "number" or "range" ? "number" : type == "checkbox" ? "boolean" : "string",
            };
            if (field["description"]?.ToString() is { Length: > 0 } d) p["description"] = d;
            props[field["name"]!.ToString()] = p;
            if (field["required"]!.GetValue<bool>()) required.Add(field["name"]!.ToString());
        }

        var schema = new JsonObject { ["type"] = "object", ["properties"] = props, ["required"] = required };
        return new ToolDescriptor("declarative", f["name"]?.ToString(), f["description"]?.ToString(), schema, null, null,
            HasExecute: true, AutoSubmit: f["autoSubmit"]!.GetValue<bool>(), Method: f["method"]?.ToString());
    }

    private static string FirstLine(string s) => s.Split('\n')[0].Trim();

    private static string Resource(string name)
    {
        var asm = Assembly.GetExecutingAssembly();
        var full = asm.GetManifestResourceNames().Single(n => n.EndsWith(name, StringComparison.Ordinal));
        using var reader = new StreamReader(asm.GetManifestResourceStream(full)!);
        return reader.ReadToEnd();
    }
}
