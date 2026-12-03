using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Storage.PostgreSql;
using Shouldly;
using Xunit;

namespace NetApiFlow.Storage.Tests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class PostgreSqlTraceStoreTests(PostgreSqlContainerFixture fixture) : TraceStoreTestsBase
{
    protected override ITraceStore CreateStore()
    {
        var services = new ServiceCollection();
        services.AddNetApiFlowPostgreSqlStorage(fixture.ConnectionString, o => o.TablePrefix = $"t{Guid.NewGuid():N}_");
        return services.BuildServiceProvider().GetRequiredService<ITraceStore>();
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("get")]
    public async Task QueriesFilteringByMethod_FindATraceStoredInLowerCase_WhateverTheCasingOfTheFilter(string filter)
    {
        var store = CreateStore();
        var trace = new FlowTrace
        {
            TraceId = "lower-case-method-1",
            Method = "get",
            RouteTemplate = "/api/orders/{id}",
            HttpStatus = 200,
            Status = FlowStatus.Success,
            StartedAt = DateTime.UtcNow,
            EndedAt = DateTime.UtcNow.AddMilliseconds(1),
            DurationMicros = 1_000,
            SpanCount = 0,
            Truncated = false,
            ErrorMessage = null,
            Tags = new Dictionary<string, string>(),
        };
        await store.SaveAsync(trace, [], CancellationToken.None);

        var queried = await store.QueryAsync(new TraceQuery { Method = filter }, CancellationToken.None);
        var lastSuccessful = await store.GetLastSuccessfulAsync(filter, trace.RouteTemplate, CancellationToken.None);
        var map = await store.GetArchitectureMapAsync(filter, trace.RouteTemplate, new StatsQuery(), CancellationToken.None);

        queried.Items.ShouldHaveSingleItem().TraceId.ShouldBe(trace.TraceId);
        lastSuccessful.ShouldNotBeNull().Trace.TraceId.ShouldBe(trace.TraceId);
        map.TotalExecutions.ShouldBe(1);
    }
}
