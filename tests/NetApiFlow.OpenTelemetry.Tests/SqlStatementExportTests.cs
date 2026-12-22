using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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
    public async Task Export_OfASqlClientCommandWithCaptureSqlTextOn_CarriesTheStatementUnderSqlAndUnderDbQueryText()
    {
        var command = await ExportTheDatabaseSpanOfOneCommandAsync(captureSqlText: true);

        command.GetTagItem(StatementTag).ShouldBe(Statement);
        command.GetTagItem(QueryTextTag).ShouldBe(Statement);
    }

    [Fact]
    public async Task Export_OfASqlClientCommandWithCaptureSqlTextOff_CarriesNeitherName()
    {
        var command = await ExportTheDatabaseSpanOfOneCommandAsync(captureSqlText: false);

        command.GetTagItem(StatementTag).ShouldBeNull();
        command.GetTagItem(QueryTextTag).ShouldBeNull();
    }

    private static async Task<Activity> ExportTheDatabaseSpanOfOneCommandAsync(bool captureSqlText)
    {
        var exported = new List<Activity>();
        using var sqlClientSource = new DiagnosticListener(SqlClientListenerName);
        using var host = await StartHostAsync(exported, sqlClientSource, captureSqlText);

        var response = await host.GetTestServer().CreateClient().GetAsync("/orders");
        var traceId = response.Headers.GetValues(TraceIdHeader).Single();
        host.Services.GetRequiredService<TracerProvider>().ForceFlush();

        return exported.Single(activity =>
            activity.GetTagItem(TraceIdTag) as string == traceId
            && activity.GetTagItem(OperationTag) as string == "SELECT Orders");
    }

    private static async Task<IHost> StartHostAsync(List<Activity> exported, DiagnosticListener sqlClientSource, bool captureSqlText) =>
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
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapGet("/orders", () => RunOneCommand(sqlClientSource)).WithNetApiFlowTracking();
                    });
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
