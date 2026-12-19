using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Storage.PostgreSql;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class PostgreSqlMissingSchemaQueryTests(PostgreSqlContainerFixture fixture)
{
    private ServiceProvider StartWithoutTheSchema()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddNetApiFlowPostgreSqlStorage(
            fixture.ConnectionString,
            options =>
            {
                options.TablePrefix = $"m{Guid.NewGuid():N}_";
                options.AutoCreateSchema = false;
            });
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task TraceStore_WhenItsTablesDoNotExist_ReportsTheMissingSchemaInsteadOfTheDriverError()
    {
        using var provider = StartWithoutTheSchema();
        var store = provider.GetRequiredService<ITraceStore>();

        var query = async () => await store.QueryAsync(new TraceQuery(), CancellationToken.None);

        var failure = await query.ShouldThrowAsync<TraceStoreSchemaMissingException>();
        failure.Message.ShouldBe(TraceStoreSchemaMissingException.MessageForTheUser);
    }

    [Fact]
    public async Task DeployAnnotationStore_WhenItsTableDoesNotExist_ReportsTheMissingSchemaInsteadOfTheDriverError()
    {
        using var provider = StartWithoutTheSchema();
        var store = provider.GetRequiredService<IDeployAnnotationStore>();

        var query = async () => await store.QueryAsync(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow, CancellationToken.None);

        await query.ShouldThrowAsync<TraceStoreSchemaMissingException>();
    }

    [Fact]
    public async Task TraceStore_ApplyingTheRetentionWhenItsTablesDoNotExist_ReportsTheMissingSchemaInsteadOfTheDriverError()
    {
        using var provider = StartWithoutTheSchema();
        var store = provider.GetRequiredService<ITraceStore>();

        var clear = async () => await store.ApplyRetentionAsync(new RetentionPolicy { MaxTraces = 0, MaxAge = TimeSpan.Zero }, CancellationToken.None);

        await clear.ShouldThrowAsync<TraceStoreSchemaMissingException>();
    }
}
