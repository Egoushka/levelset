using Levelset.Browser;

namespace Levelset.Tests;

public class DoctorTests
{
    private const string Home = "/home/fake-user";
    private static readonly string[] Secrets =
    [
        "ghp_FAKEFAKEFAKEFAKEFAKEFAKEFAKE1234",
        "sk-FAKEFAKEFAKEFAKE9999",
        "hunter2-fake-password",
        "100.64.9.9",
        "192.168.77.5",
        "10.9.8.7",
        "box.fake-tailnet.ts.net",
        "nas.lab",
        "AKIAFAKEFAKEFAKE1234",
        "eyJFAKEHEAD.eyJFAKEBODY.FAKESIG",
    ];

    private static (int Code, string Output) Run(Dictionary<string, string> env, string cwd)
    {
        var writer = new StringWriter();
        var code = Doctor.Run(k => env.GetValueOrDefault(k), Home, cwd, writer);
        return (code, writer.ToString());
    }

    private static string TempDir()
    {
        var dir = Directory.CreateTempSubdirectory("levelset-doctor-test-").FullName;
        return dir;
    }

    [Fact]
    public void Planted_secrets_in_environment_and_config_never_reach_the_report()
    {
        var cwd = TempDir();
        try
        {
            // a baseline that cannot be parsed and carries secrets, plus a Chrome path built from them
            File.WriteAllText(Path.Combine(cwd, "levelset-baseline.json"), "{ not json " + string.Join(' ', Secrets));
            var env = new Dictionary<string, string>
            {
                ["LEVELSET_CHROME_PATH"] = $"{Home}/.cache/{Secrets[0]}/{Secrets[3]}/{Secrets[6]}/chrome",
                ["LEVELSET_CHROME_CHANNEL"] = Secrets[1],
                ["GITHUB_OUTPUT"] = $"https://user:{Secrets[2]}@{Secrets[7]}/out?k={Secrets[8]}&t={Secrets[9]}",
                ["GITHUB_STEP_SUMMARY"] = $"{Secrets[4]} {Secrets[5]}",
                ["GH_TOKEN"] = Secrets[0],
                ["SOME_OTHER_SECRET"] = Secrets[2],
            };

            var (_, output) = Run(env, cwd);

            foreach (var secret in Secrets) Assert.DoesNotContain(secret, output);
            Assert.DoesNotContain(Home, output);
            Assert.DoesNotContain("GH_TOKEN", output);
            Assert.Contains("LEVELSET_CHROME_PATH: set", output);
            Assert.Contains("### Tool", output);
            Assert.Contains("### Platform", output);
            Assert.Contains("### Configuration", output);
            Assert.Contains("### Checks", output);
        }
        finally { Directory.Delete(cwd, recursive: true); }
    }

    [Fact]
    public void Redact_covers_each_class()
    {
        var text = $"{Home}/x https://u:p@example.org {Secrets[0]} 100.64.1.2 192.168.1.1 10.0.0.1 a.b.ts.net printer.lab";
        var redacted = Doctor.Redact(text, Home);
        Assert.StartsWith("~/x", redacted);
        foreach (var gone in new[] { "u:p@", "ghp_", "100.64", "192.168", "10.0.0.1", "ts.net", "printer.lab" })
            Assert.DoesNotContain(gone, redacted);
        Assert.Contains("example.org", redacted);
    }

    [Fact]
    public void Exit_code_is_1_when_a_check_fails_and_0_when_all_pass()
    {
        var cwd = TempDir();
        try
        {
            var (bad, output) = Run(new() { ["LEVELSET_CHROME_PATH"] = Path.Combine(cwd, "no-such-chrome") }, cwd);
            Assert.Equal(1, bad);
            Assert.Contains("browser: fail", output);

            var self = typeof(DoctorTests).Assembly.Location;
            var (good, ok) = Run(new() { ["LEVELSET_CHROME_PATH"] = self }, cwd);
            Assert.Equal(0, good);
            Assert.DoesNotContain(": fail", ok);
        }
        finally { Directory.Delete(cwd, recursive: true); }
    }
}
