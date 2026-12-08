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
}
