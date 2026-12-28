using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.EntityFrameworkCore;
using NetApiFlow.OpenTelemetry;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Shouldly;

namespace NetApiFlow.OpenTelemetry.Tests;

public class SqlStatementExportTests
{
    private const string Statement = "SELECT Id FROM Orders";
    private const string StatementTag = "sql";
    private const string QueryTextTag = "db.query.text";
    private const string OperationTag = "netapiflow.operation";
    private const string TraceIdTag = "netapiflow.trace_id";
    private const string TraceIdHeader = "X-NetApiFlow-TraceId";
    private const string SqlClientListenerName = "SqlClientDiagnosticListener";
    private const string CommandBefore = "Microsoft.Data.SqlClient.WriteCommandBefore";
    private const string CommandAfter = "Microsoft.Data.SqlClient.WriteCommandAfter";

    [Fact]
    public async Task Export_OfASqlClientCommandWithCaptureSqlTextOn_CarriesTheStatementOnlyUnderDbQueryText()
    {
        var command = await ExportTheDatabaseSpanOfOneCommandAsync(captureSqlText: true);

        command.GetTagItem(StatementTag).ShouldBeNull();
        command.GetTagItem(QueryTextTag).ShouldBe(Statement);
    }

    [Fact]
    public async Task Export_OfASqlClientCommandWithCaptureSqlTextOff_CarriesNeitherName()
    {
        var command = await ExportTheDatabaseSpanOfOneCommandAsync(captureSqlText: false);

        command.GetTagItem(StatementTag).ShouldBeNull();
        command.GetTagItem(QueryTextTag).ShouldBeNull();
    }

    [Fact]
    public async Task Export_OfAnEfCoreCommandWithCaptureSqlTextOn_CarriesTheStatementOnlyUnderDbQueryText()
    {
        var command = await ExportTheDatabaseSpanOfOneEfCoreQueryAsync();

        command.GetTagItem(StatementTag).ShouldBeNull();
        command.GetTagItem(QueryTextTag).ShouldBeOfType<string>().ShouldContain("FROM \"Orders\"");
    }

    [Theory]
    [InlineData(ComponentType.Service, "mine-sql", null)]
    [InlineData(ComponentType.Database, "mine-sql", null)]
    [InlineData(ComponentType.Service, null, "mine-query")]
    [InlineData(ComponentType.Database, null, "mine-query")]
    [InlineData(ComponentType.Service, "mine-sql", "mine-query")]
    [InlineData(ComponentType.Database, "mine-sql", "mine-query")]
    public async Task Export_OfAStepOfTheUser_CarriesTheTagsAsTheUserWroteThem(ComponentType type, string? sql, string? queryText)
    {
        var step = await ExportTheSpanOfTheOperationAsync("Build", captureSqlText: true, () => RunOneUserStep(type, sql, queryText));

        (step.GetTagItem(StatementTag) as string).ShouldBe(sql);
        (step.GetTagItem(QueryTextTag) as string).ShouldBe(queryText);
    }

    private static string RunOneUserStep(ComponentType type, string? sql, string? queryText)
    {
        using var step = Flow.Step("Billing", "Build", type);
        if (sql is not null)
        {
            step.Tag(StatementTag, sql);
        }

        if (queryText is not null)
        {
            step.Tag(QueryTextTag, queryText);
        }

        return "ok";
    }

    private static async Task<Activity> ExportTheDatabaseSpanOfOneEfCoreQueryAsync()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var exported = new List<Activity>();
        using var host = await StartHostAsync(
            exported,
            captureSqlText: true,
            endpoints => endpoints.MapGet("/orders", async (OrdersContext context) => await context.Orders.CountAsync()).WithNetApiFlowTracking(),
            services =>
            {
                services.AddNetApiFlowEntityFrameworkCore();
                services.AddDbContext<OrdersContext>((provider, options) =>
                    options.UseSqlite(connection).AddInterceptors(provider.GetRequiredService<FlowDbCommandInterceptor>()));
            });
        using (var scope = host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<OrdersContext>().Database.EnsureCreatedAsync();
        }

        return await ExportTheSpanOfTheRequestAsync(host, exported, "SELECT Orders");
    }

    private sealed class OrdersContext(DbContextOptions<OrdersContext> options) : DbContext(options)
    {
        public DbSet<Order> Orders => Set<Order>();
    }

    private sealed class Order
    {
        public int Id { get; set; }
    }

    private static async Task<Activity> ExportTheDatabaseSpanOfOneCommandAsync(bool captureSqlText)
    {
        using var sqlClientSource = new DiagnosticListener(SqlClientListenerName);
        return await ExportTheSpanOfTheOperationAsync("SELECT Orders", captureSqlText, () => RunOneCommand(sqlClientSource));
    }

    private static async Task<Activity> ExportTheSpanOfTheOperationAsync(string operation, bool captureSqlText, Func<string> handler)
    {
        var exported = new List<Activity>();
        using var host = await StartHostAsync(
            exported,
            captureSqlText,
            endpoints => endpoints.MapGet("/orders", handler).WithNetApiFlowTracking());

        return await ExportTheSpanOfTheRequestAsync(host, exported, operation);
    }

    private static async Task<Activity> ExportTheSpanOfTheRequestAsync(IHost host, List<Activity> exported, string operation)
    {
        var response = await host.GetTestServer().CreateClient().GetAsync("/orders");
        var traceId = response.Headers.GetValues(TraceIdHeader).Single();
        host.Services.GetRequiredService<TracerProvider>().ForceFlush();

        return exported.Single(activity =>
            activity.GetTagItem(TraceIdTag) as string == traceId
            && activity.GetTagItem(OperationTag) as string == operation);
    }

    private static async Task<IHost> StartHostAsync(
        List<Activity> exported,
        bool captureSqlText,
        Action<IEndpointRouteBuilder> mapEndpoints,
        Action<IServiceCollection>? configureServices = null) =>
        await Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow(options =>
                    {
                        options.EmitTraceIdHeader = true;
                        options.CaptureSqlText = captureSqlText;
                        options.ExternalSources = ExternalActivitySource.SqlClient;
                    });
                    services.AddNetApiFlowOtlpExport();
                    services.ConfigureOpenTelemetryTracerProvider(builder => builder.AddInMemoryExporter(exported));
                    configureServices?.Invoke(services);
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(mapEndpoints);
                });
            })
            .StartAsync();

    private static string RunOneCommand(DiagnosticListener sqlClientSource)
    {
        var operationId = Guid.NewGuid();
        var payload = new KeyValuePair<string, object>[]
        {
            new("OperationId", operationId),
            new("Command", new StatementOnlyCommand(Statement)),
        };

        sqlClientSource.Write(CommandBefore, payload);
        sqlClientSource.Write(CommandAfter, payload);
        return "ok";
    }

    private sealed class StatementOnlyCommand(string commandText) : DbCommand
    {
        [AllowNull]
        public override string CommandText { get; set; } = commandText;

        public override int CommandTimeout { get; set; }

        public override CommandType CommandType { get; set; }

        public override bool DesignTimeVisible { get; set; }

        public override UpdateRowSource UpdatedRowSource { get; set; }

        protected override DbConnection? DbConnection { get; set; }

        protected override DbParameterCollection DbParameterCollection { get; } = new NoParameters();

        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel()
        {
        }

        public override int ExecuteNonQuery() => throw new NotSupportedException();

        public override object? ExecuteScalar() => throw new NotSupportedException();

        public override void Prepare()
        {
        }

        protected override DbParameter CreateDbParameter() => throw new NotSupportedException();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    }

    private sealed class NoParameters : DbParameterCollection
    {
        public override int Count => 0;

        public override object SyncRoot => this;

        public override int Add(object value) => throw new NotSupportedException();

        public override void AddRange(Array values) => throw new NotSupportedException();

        public override void Clear()
        {
        }

        public override bool Contains(object value) => false;

        public override bool Contains(string value) => false;

        public override void CopyTo(Array array, int index)
        {
        }

        public override IEnumerator GetEnumerator() => Array.Empty<object>().GetEnumerator();

        public override int IndexOf(object value) => -1;

        public override int IndexOf(string parameterName) => -1;

        public override void Insert(int index, object value) => throw new NotSupportedException();

        public override void Remove(object value)
        {
        }

        public override void RemoveAt(int index)
        {
        }

        public override void RemoveAt(string parameterName)
        {
        }

        protected override DbParameter GetParameter(int index) => throw new NotSupportedException();

        protected override DbParameter GetParameter(string parameterName) => throw new NotSupportedException();

        protected override void SetParameter(int index, DbParameter value) => throw new NotSupportedException();

        protected override void SetParameter(string parameterName, DbParameter value) => throw new NotSupportedException();
    }
}
