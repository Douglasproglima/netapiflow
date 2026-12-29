using Microsoft.AspNetCore.HttpOverrides;
using NetApiFlow;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Marking;
using NetApiFlow.Storage.PostgreSql;
using NetApiFlow.Storage.SqlServer;

var row = MatrixRow.FromEnvironment();

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
OpenApiDocument.Add(builder.Services);
builder.Services.AddNetApiFlow(options =>
{
    options.OpenApiDocumentPath = OpenApiDocument.Path;
    options.EmitTraceIdHeader = true;
    options.ExcludePaths("/ready");
    if (row.HasWritePolicy)
    {
        options.DashboardWritePolicy = MatrixAuthentication.WritePolicy;
    }
});
builder.Services.AddNetApiFlowDashboard();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.TrackFlowByConvention();

switch (row.Storage)
{
    case Storage.PostgreSql:
        builder.Services.AddNetApiFlowPostgreSqlStorage(row.ConnectionString, options => options.TablePrefix = row.TablePrefix);
        break;
    case Storage.SqlServer:
        builder.Services.AddNetApiFlowSqlServerStorage(row.ConnectionString, options => options.TablePrefix = row.TablePrefix);
        break;
}

MatrixAuthentication.Add(builder.Services, row);

if (row.Address == Address.Proxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options => options.ForwardedHeaders = ForwardedHeaders.XForwardedPrefix);
}

var app = builder.Build();

switch (row.Address)
{
    case Address.Proxy:
        app.UseForwardedHeaders();
        break;
    case Address.PathBase:
        app.UsePathBase(MatrixRow.PathPrefix);
        break;
    case Address.RoutingThenPathBase:
        app.UseRouting();
        app.UsePathBase(MatrixRow.PathPrefix);
        break;
    case Address.PathBaseThenRouting:
        app.UsePathBase(MatrixRow.PathPrefix);
        app.UseRouting();
        break;
}

if (row.Access != Access.Open)
{
    app.UseAuthentication();
    app.UseAuthorization();
}

if (app.Environment.IsDevelopment())
{
    OpenApiDocument.Map(app);
}

var dashboard = row.Address == Address.Group
    ? app.MapGroup(MatrixRow.GroupPrefix).MapNetApiFlowDashboard()
    : app.MapNetApiFlowDashboard();
if (row.Access != Access.Open)
{
    dashboard.RequireAuthorization(MatrixAuthentication.DashboardPolicy);
}

app.MapControllers();
app.MapGet("/orders/{id:int}/name", (int id, IOrderService orders) => orders.Find(id).Name);
app.MapGet("/ready", () => "ready");
MatrixAuthentication.MapSignIn(app, row);

app.Run();
