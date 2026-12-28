using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace NetApiFlow.Middleware;

/// <summary>Wraps every controller action execution in a <see cref="ComponentType.Controller"/> step.</summary>
internal sealed class FlowControllerActionFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var component = context.Controller.GetType().Name;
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

    private static int StatusAnsweredBy(ActionExecutedContext executed) =>
        (executed.Result as IStatusCodeActionResult)?.StatusCode
        ?? (HttpResultInside(executed.Result) as IStatusCodeHttpResult)?.StatusCode
        ?? executed.HttpContext.Response.StatusCode;

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "A trimmed wrapper gives no HTTP result, and the status of the response is read instead.")]
    private static object? HttpResultInside(IActionResult? result) =>
        result?.GetType().GetProperty("Result")?.GetValue(result);
}
