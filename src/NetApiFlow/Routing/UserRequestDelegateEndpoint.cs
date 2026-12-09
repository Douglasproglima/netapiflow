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

        var assemblyName = endpoint.RequestDelegate?.Method.DeclaringType?.Assembly.GetName().Name;
        return assemblyName is not null && !assemblyName.StartsWith(FrameworkAssemblyPrefix, StringComparison.Ordinal);
    }
}
