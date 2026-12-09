using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace NetApiFlow.Routing;

internal static class UserRequestDelegateEndpoint
{
    private const string FrameworkAssemblyPrefix = "Microsoft.AspNetCore.";

    public static bool IsMappedWithAnHttpMethod(RouteEndpoint endpoint)
    {
        if (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>() is not { HttpMethods.Count: > 0 })
        {
            return false;
        }

        var assemblyFullName = endpoint.RequestDelegate?.Method.DeclaringType?.Assembly.FullName;
        return assemblyFullName is not null && !assemblyFullName.StartsWith(FrameworkAssemblyPrefix, StringComparison.Ordinal);
    }
}
