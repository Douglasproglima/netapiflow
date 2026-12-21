using System.Reflection;

namespace NetApiFlow.Storage;

internal static class SchemaScript
{
    private const string DefaultTablePrefix = "netapiflow_";
    private const string CommentMarker = "--";

    public static string With(Assembly assembly, string resourceName, string tablePrefix)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"{assembly.GetName().Name}: the schema script '{resourceName}' is not embedded in the package.");
        using var reader = new StreamReader(stream);
        var script = reader.ReadToEnd();

        return tablePrefix == DefaultTablePrefix
            ? script
            : string.Join('\n', script.Split('\n').Select(line => InPrefixedName(line, tablePrefix)));
    }

    private static string InPrefixedName(string line, string tablePrefix) =>
        line.TrimStart().StartsWith(CommentMarker, StringComparison.Ordinal)
            ? line
            : line.Replace(DefaultTablePrefix, tablePrefix, StringComparison.Ordinal);
}
