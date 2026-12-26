using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Levelset;

namespace Levelset.Browser;

/// <summary>
/// `levelset doctor`: one paste-able markdown report (tool, platform, configuration names, checks) for a bug report.
/// Nothing leaves the machine: no network call is made. Every line is redacted before it is written.
/// </summary>
public static partial class Doctor
{
    /// <summary>The settings Levelset reads. Only their names and whether they are set are printed, never a value.</summary>
    public static readonly string[] SettingNames =
        ["LEVELSET_CHROME_PATH", "LEVELSET_CHROME_CHANNEL", "PLAYWRIGHT_BROWSERS_PATH", "GITHUB_OUTPUT", "GITHUB_STEP_SUMMARY"];

    public static string Version() =>
        (Assembly.GetEntryAssembly() ?? typeof(Doctor).Assembly).GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            is { } a ? a.InformationalVersion.Split('+')[0] : "unknown";

    private static string Commit()
    {
        var info = (Assembly.GetEntryAssembly() ?? typeof(Doctor).Assembly).GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var i = info?.IndexOf('+') ?? -1;
        return i >= 0 ? info![(i + 1)..] : "unknown";
    }

    /// <summary>Runs the checks, writes the redacted report to <paramref name="output"/> and returns the exit code: 0 all passed, 1 a check failed.</summary>
    public static int Run(Func<string, string?> env, string home, string cwd, TextWriter output)
    {
        var report = new StringBuilder();
        report.AppendLine("## Levelset doctor");
        report.AppendLine();
        report.AppendLine("### Tool");
        report.AppendLine($"- name: levelset");
        report.AppendLine($"- version: {Version()}");
        report.AppendLine($"- commit: {Commit()}");
        report.AppendLine();
        report.AppendLine("### Platform");
        report.AppendLine($"- os: {RuntimeInformation.OSDescription}");
        report.AppendLine($"- arch: {RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}");
        report.AppendLine($"- runtime: {RuntimeInformation.FrameworkDescription}");
        report.AppendLine();
        report.AppendLine("### Configuration");
        foreach (var name in SettingNames)
            report.AppendLine($"- {name}: {(string.IsNullOrWhiteSpace(env(name)) ? "not set" : "set")}");
        report.AppendLine();
        report.AppendLine("### Checks");

        var failed = false;
        foreach (var (name, ok, line) in Checks(env, cwd))
        {
            failed |= !ok;
            report.AppendLine($"- {name}: {(ok ? "ok" : "fail")}: {line}");
        }

        output.Write(Redact(report.ToString(), home));
        return failed ? 1 : 0;
    }

    private static IEnumerable<(string Name, bool Ok, string Line)> Checks(Func<string, string?> env, string cwd)
    {
        var options = new BrowserOptions { ExecutablePath = env("LEVELSET_CHROME_PATH"), Channel = env("LEVELSET_CHROME_CHANNEL"), Env = env };
        var chrome = ChromeProcess.Find(options);
        if (chrome is null)
            yield return ("browser", true, "no Chrome or Chromium found; the WebMCP browser check is skipped (use --no-browser, or set LEVELSET_CHROME_PATH)");
        else if (File.Exists(chrome))
            yield return ("browser", true, $"found {chrome}");
        else
            yield return ("browser", false, $"the Chrome path does not exist: {chrome}");

        var profile = TempDirProblem();
        yield return profile is null
            ? ("temp-dir", true, "a throwaway browser profile can be created")
            : ("temp-dir", false, $"cannot create a temporary directory ({profile})");

        var baseline = Path.Combine(cwd, "levelset-baseline.json");
        if (!File.Exists(baseline))
            yield return ("baseline", true, "no levelset-baseline.json in the current directory");
        else
        {
            string? problem = null;
            try { Baseline.Parse(File.ReadAllText(baseline)); }
            catch (Exception e) when (e is System.Text.Json.JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
            { problem = e.GetType().Name; }
            yield return problem is null
                ? ("baseline", true, "levelset-baseline.json is a valid baseline")
                : ("baseline", false, $"levelset-baseline.json cannot be read ({problem})");
        }
    }

    private static string? TempDirProblem()
    {
        try
        {
            var dir = Directory.CreateTempSubdirectory("levelset-doctor-");
            dir.Delete();
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.GetType().Name;
        }
    }

    /// <summary>Home path to ~, token-shaped strings, credentials in URLs, private and tailnet addresses and non-public host names.</summary>
    public static string Redact(string text, string? home)
    {
        if (!string.IsNullOrEmpty(home) && home != "/")
            text = text.Replace(home.TrimEnd('/', '\\'), "~", StringComparison.Ordinal);
        text = UrlCredentials().Replace(text, "$1<redacted>@");
        text = Tokens().Replace(text, "<redacted>");
        text = PrivateAddress().Replace(text, "<private-address>");
        text = PrivateHost().Replace(text, "<private-host>");
        return text;
    }

    [GeneratedRegex(@"(\b[a-zA-Z][a-zA-Z0-9+.-]*://)[^\s/@:]+(?::[^\s/@]*)?@")]
    private static partial Regex UrlCredentials();

    [GeneratedRegex(@"\b(?:gh[pousr]_[A-Za-z0-9]{8,}|github_pat_[A-Za-z0-9_]{8,}|sk-[A-Za-z0-9_-]{8,}|xox[a-z]-[A-Za-z0-9-]{8,}|AKIA[0-9A-Z]{12,}|eyJ[A-Za-z0-9_-]{6,}\.[A-Za-z0-9_-]{6,}\.[A-Za-z0-9_-]*|(?=[A-Za-z0-9_+=-]*\d)(?=[A-Za-z0-9_+=-]*[A-Za-z])[A-Za-z0-9_+=-]{32,})")]
    private static partial Regex Tokens();

    [GeneratedRegex(@"\b(?:10(?:\.\d{1,3}){3}|192\.168(?:\.\d{1,3}){2}|172\.(?:1[6-9]|2\d|3[01])(?:\.\d{1,3}){2}|100\.(?:6[4-9]|[7-9]\d|1[01]\d|12[0-7])(?:\.\d{1,3}){2}|127(?:\.\d{1,3}){3}|169\.254(?:\.\d{1,3}){2})\b")]
    private static partial Regex PrivateAddress();

    [GeneratedRegex(@"\b[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*\.(?:lab|ts\.net|local|internal|lan|home\.arpa|corp)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PrivateHost();
}
