using System.Text.RegularExpressions;

namespace NetApiFlow.Tests.Logging;

internal sealed record LoggerMessageDeclaration(string FileName, string MethodName, int? EventId, string? EventName)
{
    private static readonly Regex AttributeName = new(
        @"\[\s*(?:Microsoft\.Extensions\.Logging\.)?LoggerMessage(?:Attribute)?\b\s*",
        RegexOptions.CultureInvariant);

    private static readonly Regex PartialMethodAfterAttribute = new(
        @"\G\s*\]\s*(?:\w+\s+)*?partial\s+void\s+(?<method>\w+)\s*\(",
        RegexOptions.CultureInvariant);

    private static readonly Regex NamedArgument = new(
        @"^\s*(?<name>\w+)\s*=\s*(?<value>.*?)\s*$",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static readonly Regex IntegerLiteral = new(@"^\d+$", RegexOptions.CultureInvariant);

    private static readonly Regex PlainStringLiteral = new(@"^""(?<text>[^""\\]*)""$", RegexOptions.CultureInvariant);

    private static readonly string[] FoldersThatHoldNoSource = ["bin", "obj", "node_modules"];

    public static IReadOnlyList<LoggerMessageDeclaration> FindAllIn(string sourceFolder) =>
        Directory.EnumerateFiles(sourceFolder, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(sourceFolder, path)
                .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(folder => FoldersThatHoldNoSource.Contains(folder, StringComparer.OrdinalIgnoreCase)))
            .SelectMany(path => FindAllInFile(Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();

    private static IEnumerable<LoggerMessageDeclaration> FindAllInFile(string fileName, string source)
    {
        foreach (Match attribute in AttributeName.Matches(source))
        {
            var afterName = attribute.Index + attribute.Length;
            var arguments = new List<string>();
            var afterArguments = afterName;
            if (afterName < source.Length && source[afterName] == '(')
            {
                var closingParenthesis = IndexOfClosingParenthesis(source, afterName + 1);
                arguments = SplitAtTopLevelCommas(source[(afterName + 1)..closingParenthesis]);
                afterArguments = closingParenthesis + 1;
            }

            var method = PartialMethodAfterAttribute.Match(source, afterArguments);
            if (!method.Success)
            {
                throw new InvalidOperationException($"{fileName}: no partial method follows the [LoggerMessage] at character {attribute.Index}.");
            }

            yield return new LoggerMessageDeclaration(
                fileName,
                method.Groups["method"].Value,
                IntegerArgument(arguments, "EventId"),
                StringArgument(arguments, "EventName"));
        }
    }

    private static int? IntegerArgument(List<string> arguments, string name)
    {
        var value = ValueOf(arguments, name);
        return value is not null && IntegerLiteral.IsMatch(value) ? int.Parse(value, System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    private static string? StringArgument(List<string> arguments, string name)
    {
        var value = ValueOf(arguments, name);
        var literal = value is null ? null : PlainStringLiteral.Match(value);
        return literal is { Success: true } ? literal.Groups["text"].Value : null;
    }

    private static string? ValueOf(List<string> arguments, string name) =>
        arguments
            .Select(argument => NamedArgument.Match(argument))
            .Where(match => match.Success && match.Groups["name"].Value == name)
            .Select(match => match.Groups["value"].Value)
            .FirstOrDefault();

    private static int IndexOfClosingParenthesis(string source, int start)
    {
        var depth = 1;
        for (var index = start; index < source.Length; index++)
        {
            index = EndOfLiteralStartingAt(source, index);
            if (source[index] == '(')
            {
                depth++;
            }
            else if (source[index] == ')' && --depth == 0)
            {
                return index;
            }
        }

        throw new InvalidOperationException("A [LoggerMessage] attribute has no closing parenthesis.");
    }

    private static List<string> SplitAtTopLevelCommas(string arguments)
    {
        var parts = new List<string>();
        var depth = 0;
        var partStart = 0;
        for (var index = 0; index < arguments.Length; index++)
        {
            index = EndOfLiteralStartingAt(arguments, index);
            if (arguments[index] == '(')
            {
                depth++;
            }
            else if (arguments[index] == ')')
            {
                depth--;
            }
            else if (arguments[index] == ',' && depth == 0)
            {
                parts.Add(arguments[partStart..index]);
                partStart = index + 1;
            }
        }

        parts.Add(arguments[partStart..]);
        return parts;
    }

    private static int EndOfLiteralStartingAt(string text, int index)
    {
        var character = text[index];
        if (character == '"' && index > 0 && text[index - 1] == '@')
        {
            return EndOfVerbatimString(text, index);
        }

        return character is '"' or '\'' ? EndOfQuotedLiteral(text, index, character) : index;
    }

    private static int EndOfQuotedLiteral(string text, int openingQuote, char quote)
    {
        for (var index = openingQuote + 1; index < text.Length; index++)
        {
            if (text[index] == '\\')
            {
                index++;
            }
            else if (text[index] == quote)
            {
                return index;
            }
        }

        throw new InvalidOperationException("A literal inside a [LoggerMessage] attribute is not closed.");
    }

    private static int EndOfVerbatimString(string text, int openingQuote)
    {
        for (var index = openingQuote + 1; index < text.Length; index++)
        {
            if (text[index] != '"')
            {
                continue;
            }

            if (index + 1 < text.Length && text[index + 1] == '"')
            {
                index++;
                continue;
            }

            return index;
        }

        throw new InvalidOperationException("A verbatim string inside a [LoggerMessage] attribute is not closed.");
    }
}
