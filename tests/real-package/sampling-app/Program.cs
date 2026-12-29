using System.Diagnostics;
using NetApiFlow;
using SamplingApp;

var montage = Montage.Named(args.Single());
await using var downstream = Downstream.Start();
var exported = new ExportedSpans();

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Logging.SetMinimumLevel(LogLevel.Critical);
if (!montage.KeepsTheLogProviders)
{
    builder.Logging.ClearProviders();
}

builder.Services.AddNetApiFlow(options =>
{
    options.EmitTraceIdHeader = true;
    options.ExcludePaths(Requests.ExcludedPath);
});
using var tracingOutsideTheHost = montage.Configure(builder, exported);

await using var app = builder.Build();
using var outbound = new HttpClient();
app.MapGet(Requests.OrdersPath, () => FindOrdersAsync());
app.MapGet(Requests.ExcludedPath, () => FindOrdersAsync());
app.Map(Requests.OutsideAStepPath, CallOutWithoutAStepAsync);
await app.StartAsync();

var seen = await Requests.SendAsync(app.Urls.Single());
await exported.WaitUntilSettledAsync();
await app.StopAsync();

Console.WriteLine(Report.Write(montage.Name, seen, exported));

async Task<RequestSeen> FindOrdersAsync()
{
    using var step = Flow.Step("OrderRepository", "Find");
    return await CallOutAsync();
}

async Task CallOutWithoutAStepAsync(HttpContext context) => await context.Response.WriteAsJsonAsync(await CallOutAsync());

async Task<RequestSeen> CallOutAsync()
{
    var traceId = Activity.Current?.TraceId.ToHexString() ?? string.Empty;
    var outgoing = await outbound.GetStringAsync(downstream.Address);
    return new RequestSeen(traceId, outgoing);
}
