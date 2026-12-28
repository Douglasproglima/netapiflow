using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Storage.PostgreSql;
using Npgsql;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class PostgreSqlStorageOverloadTests(PostgreSqlContainerFixture fixture)
{
    private static string NewPrefix() => $"o{Guid.NewGuid():N}_";

    private static async Task SaveAndReadAsync(IServiceProvider provider, string traceId)
    {
        var store = provider.GetRequiredService<ITraceStore>();
        await store.SaveAsync(
            SchemaScriptTestData.Trace(traceId, "/api/orders/{id:int}"),
            [SchemaScriptTestData.Span(traceId, "span-1")],
            CancellationToken.None);

        var saved = await store.GetAsync(traceId, CancellationToken.None);

        saved.ShouldNotBeNull();
        saved.Trace.TraceId.ShouldBe(traceId);
    }

    [Fact]
    public async Task WithTheDataSourceOverload_TheStoresSaveAndReadThroughThePoolOfTheApplication()
    {
        await using var dataSource = NpgsqlDataSource.Create(fixture.ConnectionString);
        var services = new ServiceCollection();
        services.AddNetApiFlow();
        services.AddNetApiFlowPostgreSqlStorage(dataSource, options => options.TablePrefix = NewPrefix());

        await using var provider = services.BuildServiceProvider();
        await SaveAndReadAsync(provider, "data-source-1");
    }

    [Fact]
    public async Task WithTheDataSourceOverload_TheStorageDoesNotDisposeTheDataSourceOfTheApplication()
    {
        await using var dataSource = NpgsqlDataSource.Create(fixture.ConnectionString);
        var services = new ServiceCollection();
        services.AddNetApiFlow();
        services.AddNetApiFlowPostgreSqlStorage(dataSource, options => options.TablePrefix = NewPrefix());
        var provider = services.BuildServiceProvider();
        await SaveAndReadAsync(provider, "data-source-2");

        await provider.DisposeAsync();

        await using var stillOpen = await dataSource.OpenConnectionAsync();
        stillOpen.State.ShouldBe(System.Data.ConnectionState.Open);
    }

    [Fact]
    public async Task WithTheOverloadThatResolvesTheDataSourceFromTheContainer_TheStoresSaveAndRead()
    {
        await using var dataSource = NpgsqlDataSource.Create(fixture.ConnectionString);
        var services = new ServiceCollection();
        services.AddSingleton(dataSource);
        services.AddNetApiFlow();
        services.AddNetApiFlowPostgreSqlStorage(options => options.TablePrefix = NewPrefix());

        await using var provider = services.BuildServiceProvider();
        await SaveAndReadAsync(provider, "from-the-container-1");
    }
}
