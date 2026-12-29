using System.Text.RegularExpressions;

namespace NetApiFlow.Instrumentation;

internal static class SqlCommandDescriber
{
    private static readonly Regex CommandTypeRegex = new(@"^\s*(SELECT|INSERT|UPDATE|DELETE)\b", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
    private static readonly Regex MainTableRegex = new(@"\b(?:FROM|INTO|UPDATE)\s+(?:[`""\[]?\w+[`""\]]?\s*\.\s*)*[`""\[]?(\w+)[`""\]]?", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);

    public static string Describe(string commandText)
    {
        var typeMatch = CommandTypeRegex.Match(commandText);
        var commandType = typeMatch.Success ? typeMatch.Groups[1].Value.ToUpperInvariant() : "SQL";

        var tableMatch = MainTableRegex.Match(commandText);
        var table = tableMatch.Success ? tableMatch.Groups[1].Value : "Unknown";

        return $"{commandType} {table}";
    }
}
