namespace Levelset.Tests;

public class ReleaseBinaryTests
{
    [Fact]
    public void TheCliRunsWithoutLibicu()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Levelset.Cli", "Levelset.Cli.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var csproj = File.ReadAllText(Path.Combine(dir!.FullName, "src", "Levelset.Cli", "Levelset.Cli.csproj"));
        Assert.Contains("<InvariantGlobalization>true</InvariantGlobalization>", csproj);
    }

    // global.json pins SDK 11 while the apps target net10.0: on a box with that SDK alone (the README quickstart) they end with
    // exit 150 unless they roll forward to the newer runtime.
    [Fact]
    public void TheAppsStartOnALaterRuntimeMajor()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        Assert.Contains("<RollForward>Major</RollForward>", File.ReadAllText(Path.Combine(dir!.FullName, "Directory.Build.props")));
    }
}
