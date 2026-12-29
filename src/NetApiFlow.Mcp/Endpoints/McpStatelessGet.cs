using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.AspNetCore;

namespace NetApiFlow.Mcp.Endpoints;

internal static class McpStatelessGet
{
    public static void MapWhereTheSdkOpensNoStream(RouteGroupBuilder group, IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptions<HttpServerTransportOptions>>().Value;
        if (options.SessionMode == HttpServerSessionMode.Stateless)
        {
            group.MapGet(string.Empty, AnswerThatGetIsNotAllowed);
        }
    }

    private static IResult AnswerThatGetIsNotAllowed(HttpContext context)
    {
        context.Response.Headers[HeaderNames.Allow] = HttpMethods.Post;
        return Results.StatusCode(StatusCodes.Status405MethodNotAllowed);
    }
}
