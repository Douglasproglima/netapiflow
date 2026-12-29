using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace NetApiFlow.Marking;

internal static class FlowProxySupport
{
    private const int AllowByRefLikeAttribute = 0x20;

    [RequiresDynamicCode("The probe builds the tracking proxy, which DispatchProxy emits at run time.")]
    [RequiresUnreferencedCode("The members of the interface are read by reflection.")]
    public static string? MemberTheProxyCannotCall(Type interfaceType)
    {
        var methods = interfaceType.GetInterfaces().Prepend(interfaceType).SelectMany(type => type.GetMethods()).ToList();
        var unsupported = methods.FirstOrDefault(method => !method.IsStatic && HasSignatureTheProxyCannotPass(method));
        if (unsupported is not null)
        {
            return $"{unsupported.DeclaringType!.Name}.{unsupported.Name}";
        }

        var staticAbstract = methods.FirstOrDefault(method => method.IsStatic && method.IsAbstract);
        return staticAbstract is not null && !CanBeEmitted(interfaceType)
            ? $"{staticAbstract.DeclaringType!.Name}.{staticAbstract.Name}"
            : null;
    }

    private static bool HasSignatureTheProxyCannotPass(MethodInfo method) =>
        method.ReturnType.IsByRef
        || CannotBeBoxed(method.ReturnType)
        || method.GetParameters().Any(parameter => CannotBeBoxed(parameter.ParameterType));

    private static bool CannotBeBoxed(Type type)
    {
        var value = type.IsByRef ? type.GetElementType()! : type;
        return value.IsByRefLike || value.IsPointer || value.IsFunctionPointer || AcceptsARefStruct(value);
    }

    private static bool AcceptsARefStruct(Type type) =>
        type.IsGenericParameter && ((int)type.GenericParameterAttributes & AllowByRefLikeAttribute) != 0;

    [RequiresDynamicCode("DispatchProxy emits a new type at run time.")]
    [RequiresUnreferencedCode("The proxy type is closed over an interface only known at run time.")]
    private static bool CanBeEmitted(Type interfaceType)
    {
        try
        {
            typeof(DispatchProxy)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method => method.Name == nameof(DispatchProxy.Create) && method.IsGenericMethodDefinition)
                .MakeGenericMethod(interfaceType, typeof(FlowInterceptorProxy))
                .Invoke(null, null);
            return true;
        }
        catch (TargetInvocationException)
        {
            return false;
        }
    }
}
