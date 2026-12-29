using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Domain;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class GrpcStatusTests
{
    private const string GrpcStatusTag = "rpc.grpc.status_code";
    private const string MessageTheServiceSent = "the order 42 of maria@example.com is locked";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData("ok", FlowStatus.Success, "0")]
    [InlineData("not-found", FlowStatus.Success, "5")]
    [InlineData("internal", FlowStatus.Error, "13")]
    [InlineData("unavailable", FlowStatus.Error, "14")]
    [InlineData("unhandled", FlowStatus.Error, "2")]
    [InlineData("deadline", FlowStatus.Timeout, "4")]
    [InlineData("cancelled", FlowStatus.Cancelled, "1")]
    [InlineData("stream-then-internal", FlowStatus.Error, "13")]
    public async Task GrpcCall_AnsweredWithHttp200_TakesItsStatusFromTheGrpcStatusAndKeepsTheMessageOut(string scenario, FlowStatus expected, string grpcStatus)
    {
        await using var app = await StartAsync();

        await CallAsync(app, scenario);

        var trace = await StoredTraceAsync(app);
        trace.Trace.HttpStatus.ShouldBe(200);
        trace.Trace.Status.ShouldBe(expected);
        trace.Trace.Tags.GetValueOrDefault(GrpcStatusTag).ShouldBe(grpcStatus);
        trace.Trace.ErrorMessage.ShouldBeNull();
        trace.Spans.ShouldAllBe(span => span.ErrorMessage == null || !span.ErrorMessage.Contains(MessageTheServiceSent));
        trace.Spans.Where(span => span.ParentSpanId == null).ShouldAllBe(span => span.Status == expected);
    }

    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddNetApiFlow();
        builder.Services.AddGrpc();
        var app = builder.Build();
        app.MapGrpcService<OrdersService>();
        await app.StartAsync();
        return app;
    }

    private static async Task CallAsync(WebApplication app, string scenario)
    {
        using var channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions { HttpHandler = app.GetTestServer().CreateHandler() });
        var invoker = channel.CreateCallInvoker();
        try
        {
            if (scenario.StartsWith("stream", StringComparison.Ordinal))
            {
                using var call = invoker.AsyncServerStreamingCall(OrdersMethods.Watch, null, new CallOptions(), scenario);
                while (await call.ResponseStream.MoveNext(CancellationToken.None))
                {
                }

                return;
            }

            var deadline = scenario == "deadline" ? DateTime.UtcNow.AddMilliseconds(300) : (DateTime?)null;
            await invoker.AsyncUnaryCall(OrdersMethods.Find, null, new CallOptions(deadline: deadline), scenario);
        }
        catch (RpcException)
        {
        }
    }

    private static async Task<FlowTraceDetail> StoredTraceAsync(WebApplication app)
    {
        var store = app.Services.GetRequiredService<ITraceStore>();
        var stored = await Eventually.ValueAsync(
            async () => (await store.QueryAsync(new TraceQuery(), CancellationToken.None)).Items is [var only] ? only : null,
            Patience);
        stored.ShouldNotBeNull("the gRPC call was never stored");
        return (await store.GetAsync(stored.TraceId, CancellationToken.None))!;
    }

    private static class OrdersMethods
    {
        private static readonly Marshaller<string> Text = Marshallers.Create(text => Encoding.UTF8.GetBytes(text), bytes => Encoding.UTF8.GetString(bytes));

        public static Method<string, string> Find { get; } = new(MethodType.Unary, "orders.Orders", "Find", Text, Text);

        public static Method<string, string> Watch { get; } = new(MethodType.ServerStreaming, "orders.Orders", "Watch", Text, Text);
    }

    [BindServiceMethod(typeof(OrdersService), nameof(BindService))]
    public class OrdersService
    {
        public static void BindService(ServiceBinderBase binder, OrdersService? service)
        {
            binder.AddMethod(OrdersMethods.Find, service is null ? null! : new UnaryServerMethod<string, string>(service.Find));
            binder.AddMethod(OrdersMethods.Watch, service is null ? null! : new ServerStreamingServerMethod<string, string>(service.Watch));
        }

        public virtual async Task<string> Find(string scenario, ServerCallContext context)
        {
            switch (scenario)
            {
                case "not-found": throw new RpcException(new Status(StatusCode.NotFound, MessageTheServiceSent));
                case "internal": throw new RpcException(new Status(StatusCode.Internal, MessageTheServiceSent));
                case "unavailable": throw new RpcException(new Status(StatusCode.Unavailable, MessageTheServiceSent));
                case "cancelled": throw new RpcException(new Status(StatusCode.Cancelled, MessageTheServiceSent));
                case "unhandled": throw new InvalidOperationException(MessageTheServiceSent);
                case "deadline":
                    await Task.Delay(Patience, context.CancellationToken);
                    return "late";
                default: return "found";
            }
        }

        public virtual async Task Watch(string scenario, IServerStreamWriter<string> writer, ServerCallContext context)
        {
            await writer.WriteAsync("first");
            throw new RpcException(new Status(StatusCode.Internal, MessageTheServiceSent));
        }
    }
}
