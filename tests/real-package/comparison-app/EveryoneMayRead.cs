using Microsoft.AspNetCore.Http;

internal sealed class EveryoneMayRead : NetApiFlow.IFlowAccessFilter
{
    public ValueTask<bool> AuthorizeAsync(HttpContext context) => ValueTask.FromResult(true);
}
