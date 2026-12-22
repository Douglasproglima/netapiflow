#pragma warning disable CS0618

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
    public void IncludePatterns_AfterIncludePaths_ReturnsTheSameListAsIncludedPaths()
    {
        _subject.IncludePatterns.ShouldBeSameAs(_subject.IncludedPaths);
    }

    [Fact]
    public void ExcludePatterns_AfterExcludePaths_ReturnsTheSameListAsExcludedPaths()
    {
        _subject.ExcludePatterns.ShouldBeSameAs(_subject.ExcludedPaths);
    }

    [Fact]
    public void IncludedPaths_AfterAnotherIncludePaths_SeesThePatternThroughBothNames()
    {
        _subject.IncludePaths("/late");

        _subject.IncludedPaths.ShouldContain("/late");
        _subject.IncludePatterns.ShouldContain("/late");
    }

    [Theory]
    [InlineData(nameof(NetApiFlowOptions.IncludePatterns), "Use IncludedPaths. It is removed in 0.9.0.")]
    [InlineData(nameof(NetApiFlowOptions.ExcludePatterns), "Use ExcludedPaths. It is removed in 0.9.0.")]
    public void FormerName_IsObsoleteWithTheMessageThatNamesTheReplacement(string propertyName, string expectedMessage)
    {
        var obsolete = typeof(NetApiFlowOptions).GetProperty(propertyName)!.GetCustomAttribute<ObsoleteAttribute>().ShouldNotBeNull();

        obsolete.Message.ShouldBe(expectedMessage);
        obsolete.IsError.ShouldBeFalse();
    }

    [Theory]
    [InlineData(nameof(NetApiFlowOptions.IncludedPaths))]
    [InlineData(nameof(NetApiFlowOptions.ExcludedPaths))]
    public void NewName_IsNotObsolete(string propertyName)
    {
        typeof(NetApiFlowOptions).GetProperty(propertyName)!.GetCustomAttribute<ObsoleteAttribute>().ShouldBeNull();
    }
}
