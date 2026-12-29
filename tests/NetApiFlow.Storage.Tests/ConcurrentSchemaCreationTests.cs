using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Storage.PostgreSql;
using NetApiFlow.Storage.SqlServer;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

public abstract class ConcurrentSchemaCreationTestsBase
{
    private const int Instances = 8;
    private const int Deployments = 5;

    protected abstract IServiceCollection AddStorage(IServiceCollection services, string tablePrefix);

    [Fact]
    public async Task FirstUse_ByInstancesStartingTogetherOnAnEmptyDatabase_SucceedsInAllOfThem()
    {
        for (var deployment = 0; deployment < Deployments; deployment++)
        {
            var tablePrefix = $"c{Guid.NewGuid():N}_";
            var instances = Enumerable.Range(0, Instances)
                .Select(_ => AddStorage(new ServiceCollection(), tablePrefix).BuildServiceProvider())
                .ToList();

            var firstUses = instances.Select(instance => Task.Run(async () =>
            {
                await instance.GetRequiredService<ITraceStore>().GetAsync("warm-up", CancellationToken.None);
                await instance.GetRequiredService<IDeployAnnotationStore>()
                    .QueryAsync(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow, CancellationToken.None);
            }));

            await Should.NotThrowAsync(() => Task.WhenAll(firstUses));
        }
    }
}

[Collection(PostgreSqlTestGroup.Name)]
public sealed class PostgreSqlConcurrentSchemaCreationTests(PostgreSqlContainerFixture fixture) : ConcurrentSchemaCreationTestsBase
{
    protected override IServiceCollection AddStorage(IServiceCollection services, string tablePrefix) =>
        services.AddNetApiFlowPostgreSqlStorage(fixture.ConnectionString, options => options.TablePrefix = tablePrefix);
}

[Collection(MsSqlTestGroup.Name)]
public sealed class SqlServerConcurrentSchemaCreationTests(MsSqlContainerFixture fixture) : ConcurrentSchemaCreationTestsBase
{
    protected override IServiceCollection AddStorage(IServiceCollection services, string tablePrefix) =>
        services.AddNetApiFlowSqlServerStorage(fixture.ConnectionString, options => options.TablePrefix = tablePrefix);
}
