using Npgsql;
using NetApiFlow;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.EntityFrameworkCore;
using NetApiFlow.Storage.PostgreSql;
using NetApiFlow.Storage.SqlServer;
using Microsoft.EntityFrameworkCore;

var settings = DatabaseSettings.FromEnvironment();
await DatabasePreparation.PrepareAsync(settings);

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(settings);
builder.Services.AddSingleton<CommandGate>();
builder.Services.AddControllers();
builder.Services.AddNetApiFlow(options =>
{
    options.CaptureSqlText = true;
    options.EmitTraceIdHeader = true;
    options.ExcludePaths("/ready");
    options.ExternalSources = settings.Kind == "postgres" ? ExternalActivitySource.Npgsql : ExternalActivitySource.SqlClient;
});
builder.Services.AddNetApiFlowDashboard();
builder.Services.AddNetApiFlowEntityFrameworkCore();
builder.Services.AddDbContext<DuplicateKeysDbContext>((services, options) =>
{
    _ = settings.Kind == "postgres" ? options.UseNpgsql(settings.ConnectionString) : options.UseSqlServer(settings.ConnectionString);
    options.AddInterceptors(services.GetRequiredService<FlowDbCommandInterceptor>());
});

if (settings.Kind == "postgres")
{
    builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(settings.ConnectionString));
    builder.Services.AddNetApiFlowPostgreSqlStorage(
        settings.ConnectionString,
        options =>
        {
            options.TablePrefix = settings.TablePrefix;
            options.AutoCreateSchema = settings.AutoCreateSchema;
        });
}
else
{
    builder.Services.AddDbContext<SlowOrdersDbContext>((services, options) => options
        .UseSqlServer(settings.ConnectionString)
        .AddInterceptors(services.GetRequiredService<FlowDbCommandInterceptor>()));
    builder.Services.AddNetApiFlowSqlServerStorage(
        settings.ConnectionString,
        options =>
        {
            options.TablePrefix = settings.TablePrefix;
            options.AutoCreateSchema = settings.AutoCreateSchema;
        });
}

var app = builder.Build();
app.MapNetApiFlowDashboard();
app.MapControllers();
app.MapGet("/ready", () => "ready");

if (settings.Kind == "sqlserver")
{
    app.MapGet("/db/sqlserver/minimal-waits", async (HttpContext context) => await RequestDelegateRoutes.WaitsAsync(context));
    app.MapGet("/db/sqlserver/minimal-waits-until-the-command-is-sent", async (HttpContext context) => await RequestDelegateRoutes.UntilTheCommandIsSentAsync(context));
}
app.Run();
