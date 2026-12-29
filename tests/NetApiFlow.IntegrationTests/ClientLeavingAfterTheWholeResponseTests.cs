using System.Net.Sockets;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Domain;
using NetApiFlow.Recording;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class ClientLeavingAfterTheWholeResponseTests
{
    private const string Body = "the whole response";

    public enum Pipeline
    {
        None,
        DeveloperExceptionPage,
        ExceptionHandlerMiddleware,
    }

    [Theory]
    [InlineData(Pipeline.None, "/works-after-next")]
    [InlineData(Pipeline.DeveloperExceptionPage, "/works-after-next")]
    [InlineData(Pipeline.ExceptionHandlerMiddleware, "/works-after-next")]
    [InlineData(Pipeline.None, "/works-after-writing")]
    [InlineData(Pipeline.DeveloperExceptionPage, "/works-after-writing")]
    [InlineData(Pipeline.ExceptionHandlerMiddleware, "/works-after-writing")]
    public async Task ClientThatReadsEverythingAndLeaves_CompletesTraceAsSuccess(Pipeline pipeline, string route)
    {
        var completed = new TaskCompletionSource<FlowTrace>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var host = Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseKestrel();
                webBuilder.UseUrls("http://127.0.0.1:0");
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow(options => options.IncludePaths("/**"));
                });
                webBuilder.Configure(app =>
                {
                    if (pipeline == Pipeline.DeveloperExceptionPage)
                    {
                        app.UseDeveloperExceptionPage();
                    }
                    else if (pipeline == Pipeline.ExceptionHandlerMiddleware)
                    {
                        app.UseExceptionHandler(handler => handler.Run(context => context.Response.WriteAsync("handled")));
                    }

                    app.Use(async (context, next) =>
                    {
                        await next(context);
                        if (context.Request.Path == "/works-after-next")
                        {
                            await UntilTheClientLeaves(context);
                        }
                    });
                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapGet("/works-after-next", () => Results.Text(Body));
                        endpoints.MapGet("/works-after-writing", async (HttpContext context) =>
                        {
                            context.Response.ContentLength = Body.Length;
                            await context.Response.WriteAsync(Body);
                            await context.Response.Body.FlushAsync();
                            await UntilTheClientLeaves(context);
                        });
                    });
                });
            })
            .Build();
        await host.StartAsync();
        host.Services.GetRequiredService<FlowRecorder>().TraceCompleted += trace => completed.TrySetResult(trace);
        var address = new Uri(host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());

        await ReadEverythingAndLeave(address, route);

        (await completed.Task.WaitAsync(TimeSpan.FromSeconds(30))).Status.ShouldBe(FlowStatus.Success);
    }

    private static async Task UntilTheClientLeaves(HttpContext context)
    {
        while (!context.RequestAborted.IsCancellationRequested)
        {
            await Task.Delay(10);
        }
    }

    private static async Task ReadEverythingAndLeave(Uri address, string route)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(address.Host, address.Port);
        var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"GET {route} HTTP/1.1\r\nHost: localhost\r\n\r\n"));
        var received = new StringBuilder();
        var buffer = new byte[1024];
        while (!received.ToString().Contains(Body, StringComparison.Ordinal))
        {
            var read = await stream.ReadAsync(buffer).AsTask().WaitAsync(TimeSpan.FromSeconds(30));
            read.ShouldBeGreaterThan(0);
            received.Append(Encoding.ASCII.GetString(buffer, 0, read));
        }
    }
}
