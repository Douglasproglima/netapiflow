using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Domain;
using NetApiFlow.EntityFrameworkCore;
using Shouldly;

namespace NetApiFlow.SqlClient.IntegrationTests;

[Collection(SqlServerTestGroup.Name)]
public sealed class EndpointStepWhenTheClientAbortsIntegrationTests(SqlServerContainerFixture fixture)
{
    private const string WaitingCommand = "WAITFOR DELAY '00:00:20'; SELECT 1";

    private static async Task<string> ScalarAsync(HttpContext context, string commandText, CancellationToken cancellationToken, int commandTimeout = 30)
    {
        var connectionString = context.RequestServices.GetRequiredService<SqlServerConnectionString>().Value;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new SqlCommand(commandText, connection) { CommandTimeout = commandTimeout };
        context.RequestServices.GetRequiredService<RequestInsideTheCommand>().Reached();
        return Convert.ToString(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static async Task<int> EntityFrameworkWaitAsync(HttpContext context)
    {
        await using var dbContext = context.RequestServices.GetRequiredService<SqlServerTestDbContext>();
        context.RequestServices.GetRequiredService<RequestInsideTheCommand>().Reached();
        return await dbContext.Database.ExecuteSqlRawAsync("WAITFOR DELAY '00:00:20'", context.RequestAborted);
    }

    private async Task<(IHost Host, HttpClient Client, RequestInsideTheCommand Inside)> StartHostAsync(bool development)
    {
        var inside = new RequestInsideTheCommand();
        var host = Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseKestrel();
                webBuilder.UseUrls("http://127.0.0.1:0");
                webBuilder.UseEnvironment(development ? Environments.Development : Environments.Production);
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow(options =>
                    {
                        options.IncludePaths("/api/**");
                        options.ExternalSources = ExternalActivitySource.SqlClient;
                    });
                    services.AddNetApiFlowEntityFrameworkCore();
                    services.AddSingleton(new SqlServerConnectionString(fixture.ConnectionString));
                    services.AddSingleton(inside);
                    services.AddTransient(serviceProvider =>
                    {
                        var builder = new DbContextOptionsBuilder<SqlServerTestDbContext>()
                            .UseSqlServer(fixture.ConnectionString)
                            .AddInterceptors(serviceProvider.GetRequiredService<FlowDbCommandInterceptor>());
                        return new SqlServerTestDbContext(builder.Options);
                    });
                });
                webBuilder.Configure(app =>
                {
                    if (development)
                    {
                        app.UseDeveloperExceptionPage();
                    }

                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapGet("/api/request-delegate/raw-wait", async (HttpContext context) => await ScalarAsync(context, WaitingCommand, context.RequestAborted));
                        endpoints.MapGet("/api/request-delegate/command-timeout", async (HttpContext context) => await ScalarAsync(context, WaitingCommand, CancellationToken.None, commandTimeout: 1));
                        endpoints.MapGet("/api/request-delegate/entity-framework-wait", async (HttpContext context) => await EntityFrameworkWaitAsync(context));
                        endpoints.MapGet("/api/request-delegate/task-delay", async (HttpContext context) =>
                        {
                            context.RequestServices.GetRequiredService<RequestInsideTheCommand>().Reached();
                            await Task.Delay(TimeSpan.FromSeconds(20), context.RequestAborted);
                        });
                    });
                });
            })
            .Build();

        await host.StartAsync();
        var address = host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (host, new HttpClient { BaseAddress = new Uri(address) }, inside);
    }

    private async Task<FlowTraceDetail> RunAsync(string path, bool development, bool clientLeaves, bool waitsInTheDatabase)
    {
        var (host, client, inside) = await StartHostAsync(development);
        using var _host = host;
        using var _client = client;

        using var clientSide = new CancellationTokenSource();
        var pending = client.GetAsync(path, clientSide.Token);
        var traceId = await inside.TraceId.WaitAsync(TimeSpan.FromSeconds(60));

        if (clientLeaves)
        {
            if (waitsInTheDatabase)
            {
                await WaitUntilTheServerRunsTheWaitAsync();
            }
            else
            {
                await Task.Delay(500);
            }

            clientSide.Cancel();
        }

        try
        {
            await pending;
        }
        catch (Exception)
        {
        }

        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        while (true)
        {
            var trace = Flow.GetRecentTrace(host.Services, traceId);
            if (trace is not null)
            {
                return trace;
            }

            await Task.Delay(50, patience.Token);
        }
    }

    private async Task WaitUntilTheServerRunsTheWaitAsync()
    {
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync(patience.Token);
        while (true)
        {
            await using var command = new SqlCommand("SELECT count(*) FROM sys.dm_exec_requests WHERE wait_type = 'WAITFOR'", connection);
            if ((int)(await command.ExecuteScalarAsync(patience.Token))! > 0)
            {
                return;
            }

            await Task.Delay(50, patience.Token);
        }
    }

    private static FlowSpan EndpointStep(FlowTraceDetail trace) => trace.Spans.Single(span => span.Type == ComponentType.Endpoint);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestDelegateCommand_WhenTheClientAbortsTheRequestWhileItRuns_KeepsTheEndpointStepAsCancelled(bool development)
    {
        var trace = await RunAsync("/api/request-delegate/raw-wait", development, clientLeaves: true, waitsInTheDatabase: true);

        EndpointStep(trace).Component.ShouldBe("Minimal API");
        EndpointStep(trace).Operation.ShouldBe("GET /api/request-delegate/raw-wait");
        EndpointStep(trace).Status.ShouldBe(FlowStatus.Cancelled);
        trace.Spans.Single(span => span.Component == "SqlClient").Status.ShouldBe(FlowStatus.Cancelled);
        trace.Trace.Status.ShouldBe(FlowStatus.Cancelled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestDelegateEntityFrameworkCommand_WhenTheClientAbortsTheRequestWhileItRuns_KeepsTheEndpointStep(bool development)
    {
        var trace = await RunAsync("/api/request-delegate/entity-framework-wait", development, clientLeaves: true, waitsInTheDatabase: true);

        EndpointStep(trace).Component.ShouldBe("Minimal API");
        trace.Spans.Single(span => span.Type == ComponentType.Database).Status.ShouldBe(FlowStatus.Cancelled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestDelegateTaskDelay_WhenTheClientAbortsTheRequest_KeepsTheEndpointStepAsCancelled(bool development)
    {
        var trace = await RunAsync("/api/request-delegate/task-delay", development, clientLeaves: true, waitsInTheDatabase: false);

        EndpointStep(trace).Status.ShouldBe(FlowStatus.Cancelled);
        trace.Trace.Status.ShouldBe(FlowStatus.Cancelled);
    }

    [Fact]
    public async Task RequestDelegateCommand_WhenTheCommandTimesOutAndTheClientStays_KeepsTheEndpointStepAsError()
    {
        var trace = await RunAsync("/api/request-delegate/command-timeout", development: false, clientLeaves: false, waitsInTheDatabase: false);

        EndpointStep(trace).Status.ShouldBe(FlowStatus.Error);
        trace.Spans.Single(span => span.Component == "SqlClient").Status.ShouldBe(FlowStatus.Error);
    }
}
