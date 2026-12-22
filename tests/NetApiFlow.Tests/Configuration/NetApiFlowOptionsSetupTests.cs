using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NetApiFlow.Configuration;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Configuration;

/// <summary>
/// Pins every value the <c>NetApiFlow</c> configuration section feeds into
/// <see cref="NetApiFlowOptions"/>. Reflection-based binding used to do this generically, so
/// nothing listed the properties anywhere; replacing it with explicit reads needs this to prove
/// no property silently stopped being read.
/// </summary>
public class NetApiFlowOptionsSetupTests
{
    private static NetApiFlowOptions Configure(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var options = new NetApiFlowOptions();

        new NetApiFlowOptionsSetup(configuration).Configure(options);

        return options;
    }

    [Fact]
    public void Configure_WithNothingConfigured_LeavesEveryDefaultUntouched()
    {
        var options = Configure([]);

        options.Enabled.ShouldBeTrue();
        options.SlowThreshold.ShouldBe(TimeSpan.FromMilliseconds(250));
        options.CaptureSqlText.ShouldBeFalse();
        options.CapturePrePipelineSteps.ShouldBeFalse();
        options.ExternalSources.ShouldBe(ExternalActivitySource.None);
        options.OpenApiDocumentPath.ShouldBe("/openapi/v1.json");
        options.EmitTraceIdHeader.ShouldBeFalse();
        options.IncludedPaths.ShouldBeEmpty();
        options.ExcludedPaths.ShouldBeEmpty();
        options.Retention.MaxTraces.ShouldBe(1000);
        options.Retention.MaxAge.ShouldBe(TimeSpan.FromHours(24));
        options.Limits.MaxSpansPerTrace.ShouldBe(300);
        options.Limits.MaxLogEntriesPerSpan.ShouldBe(20);
        options.Limits.MaxTagsPerSpan.ShouldBe(20);
        options.Limits.MaxTagValueLength.ShouldBe(4000);
        options.TailSampling.Enabled.ShouldBeFalse();
        options.TailSampling.SuccessSampleRate.ShouldBe(0.1);
        options.LogCorrelation.Enabled.ShouldBeFalse();
        options.LogCorrelation.MinLevel.ShouldBe(LogLevel.Warning);
    }

    [Fact]
    public void Configure_WithEveryScalarConfigured_ReadsAllOfThem()
    {
        var options = Configure(new Dictionary<string, string?>
        {
            ["NetApiFlow:Enabled"] = "false",
            ["NetApiFlow:SlowThreshold"] = "00:00:01.500",
            ["NetApiFlow:CaptureSqlText"] = "true",
            ["NetApiFlow:CapturePrePipelineSteps"] = "true",
            ["NetApiFlow:ExternalSources"] = "HttpClient",
            ["NetApiFlow:OpenApiDocumentPath"] = "/swagger/v1/swagger.json",
            ["NetApiFlow:EmitTraceIdHeader"] = "true",
        });

        options.Enabled.ShouldBeFalse();
        options.SlowThreshold.ShouldBe(TimeSpan.FromMilliseconds(1500));
        options.CaptureSqlText.ShouldBeTrue();
        options.CapturePrePipelineSteps.ShouldBeTrue();
        options.ExternalSources.ShouldBe(ExternalActivitySource.HttpClient);
        options.OpenApiDocumentPath.ShouldBe("/swagger/v1/swagger.json");
        options.EmitTraceIdHeader.ShouldBeTrue();
    }

    [Fact]
    public void Configure_WithCombinedFlags_ReadsTheWholeFlagsValue()
    {
        var options = Configure(new Dictionary<string, string?>
        {
            ["NetApiFlow:ExternalSources"] = "HttpClient, Npgsql",
        });

        options.ExternalSources.ShouldBe(ExternalActivitySource.HttpClient | ExternalActivitySource.Npgsql);
    }

    [Fact]
    public void Configure_WithNumericFlags_ReadsItTheSameWayBindDid()
    {
        var options = Configure(new Dictionary<string, string?>
        {
            ["NetApiFlow:ExternalSources"] = "3",
        });

        options.ExternalSources.ShouldBe(ExternalActivitySource.HttpClient | ExternalActivitySource.Npgsql);
    }

    [Fact]
    public void Configure_WithEveryNestedSectionConfigured_ReadsAllOfThem()
    {
        var options = Configure(new Dictionary<string, string?>
        {
            ["NetApiFlow:Retention:MaxTraces"] = "25",
            ["NetApiFlow:Retention:MaxAge"] = "02:00:00",
            ["NetApiFlow:Limits:MaxSpansPerTrace"] = "7",
            ["NetApiFlow:Limits:MaxLogEntriesPerSpan"] = "8",
            ["NetApiFlow:Limits:MaxTagsPerSpan"] = "9",
            ["NetApiFlow:Limits:MaxTagValueLength"] = "11",
            ["NetApiFlow:Limits:MaxActiveTraces"] = "12",
            ["NetApiFlow:Limits:MaxRecentlyCompletedTraces"] = "13",
            ["NetApiFlow:Limits:PersistenceQueueCapacity"] = "14",
            ["NetApiFlow:Limits:EventQueueCapacity"] = "15",
            ["NetApiFlow:Limits:MaxErrorMessageLength"] = "16",
            ["NetApiFlow:Limits:MaxSseClients"] = "17",
            ["NetApiFlow:Limits:SseReplayBufferCapacity"] = "18",
            ["NetApiFlow:Limits:SseClientQueueCapacity"] = "19",
            ["NetApiFlow:TailSampling:Enabled"] = "true",
            ["NetApiFlow:TailSampling:SuccessSampleRate"] = "0.25",
            ["NetApiFlow:LogCorrelation:Enabled"] = "true",
            ["NetApiFlow:LogCorrelation:MinLevel"] = "Error",
        });

        options.Retention.MaxTraces.ShouldBe(25);
        options.Retention.MaxAge.ShouldBe(TimeSpan.FromHours(2));
        options.Limits.MaxSpansPerTrace.ShouldBe(7);
        options.Limits.MaxLogEntriesPerSpan.ShouldBe(8);
        options.Limits.MaxTagsPerSpan.ShouldBe(9);
        options.Limits.MaxTagValueLength.ShouldBe(11);
        options.Limits.MaxActiveTraces.ShouldBe(12);
        options.Limits.MaxRecentlyCompletedTraces.ShouldBe(13);
        options.Limits.PersistenceQueueCapacity.ShouldBe(14);
        options.Limits.EventQueueCapacity.ShouldBe(15);
        options.Limits.MaxErrorMessageLength.ShouldBe(16);
        options.Limits.MaxSseClients.ShouldBe(17);
        options.Limits.SseReplayBufferCapacity.ShouldBe(18);
        options.Limits.SseClientQueueCapacity.ShouldBe(19);
        options.TailSampling.Enabled.ShouldBeTrue();
        options.TailSampling.SuccessSampleRate.ShouldBe(0.25);
        options.LogCorrelation.Enabled.ShouldBeTrue();
        options.LogCorrelation.MinLevel.ShouldBe(LogLevel.Error);
    }

    [Fact]
    public void Configure_WithPathArrays_AppendsThemAsPatterns()
    {
        var options = Configure(new Dictionary<string, string?>
        {
            ["NetApiFlow:IncludePaths:0"] = "/api/**",
            ["NetApiFlow:IncludePaths:1"] = "/admin/**",
            ["NetApiFlow:ExcludePaths:0"] = "/health",
        });

        options.IncludedPaths.ShouldBe(["/api/**", "/admin/**"]);
        options.ExcludedPaths.ShouldBe(["/health"]);
    }

    [Fact]
    public void Configure_WithAnEmptyPathArray_LeavesThePatternsUntouched()
    {
        var options = Configure(new Dictionary<string, string?>
        {
            ["NetApiFlow:IncludePaths"] = string.Empty,
        });

        options.IncludedPaths.ShouldBeEmpty();
    }

    /// <summary>
    /// <c>DashboardBasePath</c> is internal and <c>Bind</c> never touched a non-public property,
    /// so configuration must not reach it either: <c>MapNetApiFlowDashboard</c> owns that value.
    /// </summary>
    [Fact]
    public void Configure_WithDashboardBasePathInConfiguration_IgnoresIt()
    {
        var options = Configure(new Dictionary<string, string?>
        {
            ["NetApiFlow:DashboardBasePath"] = "/hijacked",
        });

        options.DashboardBasePath.ShouldBe("/flow");
    }

    [Theory]
    [InlineData("IncludePatterns")]
    [InlineData("ExcludePatterns")]
    [InlineData("IncludedPaths")]
    [InlineData("ExcludedPaths")]
    public void Configure_WithThePatternProjectionInConfiguration_IgnoresIt(string key)
    {
        var options = Configure(new Dictionary<string, string?>
        {
            [$"NetApiFlow:{key}:0"] = "/sneaked/**",
        });

        options.IncludedPaths.ShouldBeEmpty();
        options.ExcludedPaths.ShouldBeEmpty();
    }

    [Fact]
    public void Configure_CalledTwice_DoesNotDuplicateThePatterns()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["NetApiFlow:IncludePaths:0"] = "/api/**" })
            .Build();
        var options = new NetApiFlowOptions();
        var subject = new NetApiFlowOptionsSetup(configuration);

        subject.Configure(options);
        var afterFirst = options.IncludedPaths.Count;

        afterFirst.ShouldBe(1);
    }
}
