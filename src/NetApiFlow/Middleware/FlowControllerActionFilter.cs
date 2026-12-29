using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging;
using NetApiFlow.Instrumentation;

namespace NetApiFlow.Middleware;

/// <summary>Wraps every controller action execution in a <see cref="ComponentType.Controller"/> step.</summary>
internal sealed partial class FlowControllerActionFilter(ILogger<FlowControllerActionFilter> logger) : IAsyncActionFilter
{
    private const string HttpResultWrapperName = "Microsoft.AspNetCore.Mvc.HttpActionResult, Microsoft.AspNetCore.Mvc.Core";

    private static readonly Type? HttpResultWrapper = Type.GetType(HttpResultWrapperName);

    private static readonly PropertyInfo? HttpResultProperty = Type.GetType(HttpResultWrapperName)?.GetProperty("Result");

    private static int s_unreadableStatusReported;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var component = ReadableTypeName.Of(context.Controller.GetType());
        var operation = (context.ActionDescriptor as ControllerActionDescriptor)?.ActionName
            ?? context.ActionDescriptor.DisplayName
            ?? "Action";

        using var step = Flow.Step(component, operation, ComponentType.Controller);

        try
        {
            var executed = await next();
            if (executed.Exception is not null && !executed.ExceptionHandled)
            {
                step.MarkError(executed.Exception);
            }
            else if (StatusAnsweredBy(executed) >= StatusCodes.Status500InternalServerError)
            {
                step.MarkFailedWithoutException();
            }
        }
        catch (Exception ex)
        {
            step.MarkError(ex);
            throw;
        }
    }

    private int StatusAnsweredBy(ActionExecutedContext executed)
    {
        try
        {
            return (executed.Result as IStatusCodeActionResult)?.StatusCode
                ?? (HttpResultInside(executed.Result) as IStatusCodeHttpResult)?.StatusCode
                ?? executed.HttpContext.Response.StatusCode;
        }
        catch (Exception exception)
        {
            if (Interlocked.Exchange(ref s_unreadableStatusReported, 1) == 0)
            {
                Log.AnsweredStatusUnreadable(logger, exception);
            }

            return executed.HttpContext.Response.StatusCode;
        }
    }

    private static object? HttpResultInside(IActionResult? result) =>
        result?.GetType() == HttpResultWrapper ? HttpResultProperty?.GetValue(result) : null;

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 873214905,
            EventName = "AnsweredStatusUnreadable",
            Level = LogLevel.Warning,
            Message = "NetApiFlow: could not read the status code of an action result, so the status of the response was used. The request was not affected. This is logged once.")]
        public static partial void AnsweredStatusUnreadable(ILogger logger, Exception exception);
    }
}
