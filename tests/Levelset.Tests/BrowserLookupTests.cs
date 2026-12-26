using Levelset.Browser;

namespace Levelset.Tests;

/// <summary>With LEVELSET_CHROME_PATH unset the lookup finds a browser by itself, or says what to set.</summary>
public sealed class BrowserLookupTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("levelset-lookup-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static BrowserOptions Machine(Dictionary<string, string> env) =>
        new() { ExecutablePath = null, Channel = null, Env = k => env.GetValueOrDefault(k), KnownFiles = [] };

    private string File_(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, "");
        return path;
    }

    private string Shell(string cache, int revision) =>
        File_(cache, $"chromium_headless_shell-{revision}", "chrome-headless-shell-linux64", "chrome-headless-shell");

    [Fact]
    public void The_newest_downloaded_browser_is_found_by_number_and_an_empty_build_is_skipped()
    {
        Shell("cache", 999);
        var newest = Shell("cache", 1000);
        Directory.CreateDirectory(Path.Combine(_root, "cache", "chromium_headless_shell-1001"));
        File_("cache", "chromium-2000", "chrome-linux64", "chrome");

        var found = ChromeProcess.Find(Machine(new() { ["PLAYWRIGHT_BROWSERS_PATH"] = Path.Combine(_root, "cache") }));

        Assert.Equal(newest, found);
    }

    [Theory]
    [InlineData("HOME", "home", "home/.cache/ms-playwright")]
    [InlineData("PATH", "tools/bin", "tools/ms-playwright")]
    public void A_browser_is_found_without_any_browser_variable(string variable, string value, string cache)
    {
        var shell = Shell(cache, 7);

        var found = ChromeProcess.Find(Machine(new() { [variable] = Path.Combine(_root, value) }));

        Assert.Equal(Path.GetFullPath(shell), Path.GetFullPath(found!));
    }

    [Fact]
    public void A_browser_on_PATH_comes_before_a_downloaded_one()
    {
        var installed = File_("tools", "bin", "chromium");
        Shell("tools/ms-playwright", 7);

        Assert.Equal(installed, ChromeProcess.Find(Machine(new() { ["PATH"] = Path.Combine(_root, "tools", "bin") })));
    }

    [Fact]
    public async Task With_no_browser_the_probe_fails_and_names_what_to_set()
    {
        var probe = new CdpBrowserProbe(Machine(new() { ["HOME"] = _root }));

        var result = await probe.ProbeAsync(new Uri("http://127.0.0.1:9/"), allowPrivate: true, CancellationToken.None);

        Assert.Contains("LEVELSET_CHROME_PATH", result.Error);
        Assert.Contains("PLAYWRIGHT_BROWSERS_PATH", result.Error);
    }
}
