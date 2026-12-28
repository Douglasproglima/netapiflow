using System.Reflection;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Configuration;

public class PathOptionNamesTests
{
    private readonly NetApiFlowOptions _subject = new NetApiFlowOptions()
        .IncludePaths("/api/**", "/admin/**")
        .ExcludePaths("/health");

    [Fact]
    public void IncludedPaths_AfterIncludePaths_ReturnsThePatternsInOrder()
    {
        _subject.IncludedPaths.ShouldBe(["/api/**", "/admin/**"]);
    }

    [Fact]
    public void ExcludedPaths_AfterExcludePaths_ReturnsThePatterns()
    {
        _subject.ExcludedPaths.ShouldBe(["/health"]);
    }

    [Fact]
    public void IncludedPaths_AfterAnotherIncludePaths_SeesTheLaterPattern()
    {
        _subject.IncludePaths("/late");

        _subject.IncludedPaths.ShouldContain("/late");
    }

    [Theory]
    [InlineData(nameof(NetApiFlowOptions.IncludedPaths))]
    [InlineData(nameof(NetApiFlowOptions.ExcludedPaths))]
    public void NewName_IsNotObsolete(string propertyName)
    {
        typeof(NetApiFlowOptions).GetProperty(propertyName)!.GetCustomAttribute<ObsoleteAttribute>().ShouldBeNull();
    }
}
