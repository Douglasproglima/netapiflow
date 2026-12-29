using System.Diagnostics.CodeAnalysis;

namespace NetApiFlow.Storage.PostgreSql;

internal static class PostgreSqlText
{
    private const char Nul = '\0';
    private const char ReplacementCharacter = '\uFFFD';

    [return: NotNullIfNotNull(nameof(value))]
    public static string? WithoutNul(string? value) => value?.Replace(Nul, ReplacementCharacter);

    public static IReadOnlyDictionary<string, string> WithoutNul(IReadOnlyDictionary<string, string> tags)
    {
        if (!tags.Any(tag => HasNul(tag.Key) || HasNul(tag.Value)))
        {
            return tags;
        }

        var withoutNul = new Dictionary<string, string>(tags.Count);
        foreach (var (name, value) in tags)
        {
            withoutNul[WithoutNul(name)] = WithoutNul(value);
        }

        return withoutNul;
    }

    public static IReadOnlyList<LogEntry> WithoutNul(IReadOnlyList<LogEntry> logs) =>
        logs.Any(log => HasNul(log.Level) || HasNul(log.Message) || HasNul(log.ExceptionType) || HasNul(log.ExceptionMessage))
            ? [.. logs.Select(log => log with
            {
                Level = WithoutNul(log.Level),
                Message = WithoutNul(log.Message),
                ExceptionType = WithoutNul(log.ExceptionType),
                ExceptionMessage = WithoutNul(log.ExceptionMessage),
            })]
            : logs;

    private static bool HasNul(string? value) => value?.Contains(Nul, StringComparison.Ordinal) == true;
}
