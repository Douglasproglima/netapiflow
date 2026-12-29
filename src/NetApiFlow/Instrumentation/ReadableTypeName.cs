using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace NetApiFlow.Instrumentation;

internal static class ReadableTypeName
{
    private const char GenericArityMark = '`';

    private static readonly ConditionalWeakTable<Type, string> NamesOfNestedOrGenericTypes = new();

    private static readonly ConditionalWeakTable<Type, string>.CreateValueCallback Build = BuildName;

    public static string Of(Type type) =>
        type.IsNested || type.IsGenericType || type.HasElementType
            ? NamesOfNestedOrGenericTypes.GetValue(type, Build)
            : type.Name;

    private static string BuildName(Type type)
    {
        var name = new StringBuilder();
        Append(name, type);
        return name.ToString();
    }

    private static void Append(StringBuilder name, Type type)
    {
        if (type.HasElementType && type.GetElementType() is { } elementType)
        {
            Append(name, elementType);
            name.Append(type.Name.AsSpan(elementType.Name.Length));
            return;
        }

        AppendWithOuterTypes(name, type, type.IsGenericType ? type.GetGenericArguments() : Type.EmptyTypes);
    }

    private static int AppendWithOuterTypes(StringBuilder name, Type type, Type[] typeArguments)
    {
        var argumentsOfOuterTypes = 0;
        if (type.IsNested && !type.IsGenericParameter && type.DeclaringType is { } outerType)
        {
            argumentsOfOuterTypes = AppendWithOuterTypes(name, outerType, typeArguments);
            name.Append('.');
        }

        var arityMark = type.Name.IndexOf(GenericArityMark, StringComparison.Ordinal);
        if (arityMark < 0
            || !int.TryParse(type.Name.AsSpan(arityMark + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var arity)
            || argumentsOfOuterTypes + arity > typeArguments.Length)
        {
            name.Append(type.Name);
            return argumentsOfOuterTypes;
        }

        name.Append(type.Name, 0, arityMark).Append('<');
        for (var index = 0; index < arity; index++)
        {
            if (index > 0)
            {
                name.Append(", ");
            }

            Append(name, typeArguments[argumentsOfOuterTypes + index]);
        }

        name.Append('>');
        return argumentsOfOuterTypes + arity;
    }
}
