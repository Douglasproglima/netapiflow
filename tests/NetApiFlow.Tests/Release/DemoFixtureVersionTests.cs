using System.Text.Json;
using System.Xml.Linq;
using Shouldly;

namespace NetApiFlow.Tests.Release;

public sealed class DemoFixtureVersionTests
{
    [Fact]
    public void DemoConfigFixture_ShowsTheVersionDeclaredInDirectoryBuildProps()
    {
        var repositoryRoot = RepositoryFolder.Root();

        var declaredVersion = XDocument
            .Load(Path.Combine(repositoryRoot, "Directory.Build.props"))
            .Descendants("Version")
            .Single()
            .Value;

        var fixturePath = Path.Combine(
            repositoryRoot, "src", "NetApiFlow.Dashboard", "ClientApp", "src", "assets", "demo-fixtures", "config.json");
        using var fixture = JsonDocument.Parse(File.ReadAllText(fixturePath));
        var fixtureVersion = fixture.RootElement.GetProperty("version").GetString();

        fixtureVersion.ShouldBe(declaredVersion);
    }
}
