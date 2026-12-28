using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.OpenTelemetry;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Shouldly;

namespace NetApiFlow.OpenTelemetry.Tests;

public class ErrorOriginExportTests
{
    [Fact]
    public async Task AWrappedException_IsExportedAsAnOriginOnlyOnTheStepThatThrewIt()
    {
        var exported = new List<Activity>();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddNetApiFlow();
        builder.Services.AddNetApiFlowOtlpExport();
        builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(exported));
        await using var app = builder.Build();
        app.MapGet("/run", () => Run("Service", () =>
        {
            try
            {
                Run("Repo", () => throw new InvalidOperationException("repo"));
            }
            catch (InvalidOperationException exception)
            {
                throw new ArgumentException("wrapper", exception);
            }
        }));
        await app.StartAsync();

        await Should.ThrowAsync<ArgumentException>(() => app.GetTestClient().GetAsync("/run"));
        app.Services.GetRequiredService<TracerProvider>().ForceFlush();

        exported
            .Where(activity => (string?)activity.GetTagItem("netapiflow.error.origin") == bool.TrueString)
            .Select(activity => (string?)activity.GetTagItem("netapiflow.component"))
            .ShouldBe(["Repo"]);
    }

    private static void Run(string component, Action action)
    {
        using var step = Flow.Step(component, "Run");
        try
        {
            action();
        }
        catch (Exception exception)
        {
            step.MarkError(exception);
            throw;
        }
    }
}
