using System.Text.RegularExpressions;
using Shouldly;

namespace NetApiFlow.Tests.Deprecation;

public sealed partial class ObsoleteMessageTests
{
    private static readonly string[] FoldersThatHoldNoSource = ["bin", "obj", "node_modules"];

    [GeneratedRegex(@"(?<=[\[,]\s*)(?:System\.)?Obsolete(?:Attribute)?\b(?:\s*\(\s*(?<message>""(?:[^""\\]|\\.)*"")?)?", RegexOptions.CultureInvariant)]
    private static partial Regex ObsoleteAttribute();

    [GeneratedRegex(@"\bUse \S+", RegexOptions.CultureInvariant)]
    private static partial Regex NamesTheReplacement();

    [GeneratedRegex(@"\bin \d+\.\d+\.\d+\b", RegexOptions.CultureInvariant)]
    private static partial Regex NamesTheVersionItLeaves();

    [Fact]
    public void EveryObsoleteInSrc_NamesItsReplacementAndTheVersionItLeaves()
    {
        AllObsoleteMessagesInSrc()
            .Where(obsolete => !IsComplete(obsolete.Message))
            .Select(obsolete => $"{obsolete.FileName}: {obsolete.Message}")
            .ShouldBeEmpty(
                "Each [Obsolete] needs a message that says what to use instead (\"Use X.\") and the version that removes the member "
                + "(\"... in 0.8.0.\"). A message without a string, or built from a constant, cannot be checked and fails here too.");
    }

    [Fact]
    public void EveryFormOfTheObsoleteAttribute_IsReadAndOnlyACompleteMessageIsAccepted()
    {
        const string source = """
            [Obsolete("Use Plain. It is removed in 1.0.0.")]
            [System.Obsolete("Use Qualified. It is removed in 1.0.0.")]
            [ObsoleteAttribute("Use Suffixed. It is removed in 1.0.0.")]
            [EditorBrowsable(EditorBrowsableState.Never), Obsolete("Use Second. It is removed in 1.0.0.")]
            [Obsolete]
            [Obsolete(Messages.Gone)]
            """;

        var messages = ObsoleteMessagesIn(source).ToList();

        messages.ShouldBe([
            "Use Plain. It is removed in 1.0.0.",
            "Use Qualified. It is removed in 1.0.0.",
            "Use Suffixed. It is removed in 1.0.0.",
            "Use Second. It is removed in 1.0.0.",
            string.Empty,
            string.Empty,
        ]);
        messages.Select(IsComplete).ShouldBe([true, true, true, true, false, false]);
    }

    private static bool IsComplete(string message) =>
        NamesTheReplacement().IsMatch(message) && NamesTheVersionItLeaves().IsMatch(message);

    private static IEnumerable<string> ObsoleteMessagesIn(string source) =>
        ObsoleteAttribute().Matches(source).Select(attribute => attribute.Groups["message"].Value.Trim('"'));

    private static List<(string FileName, string Message)> AllObsoleteMessagesInSrc()
    {
        var sourceFolder = Path.Combine(RepositoryFolder.Root(), "src");
        var messages = new List<(string FileName, string Message)>();

        foreach (var path in Directory.EnumerateFiles(sourceFolder, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceFolder, path)
                .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (relative.Any(folder => FoldersThatHoldNoSource.Contains(folder, StringComparer.OrdinalIgnoreCase)))
            {
                continue;
            }

            messages.AddRange(ObsoleteMessagesIn(File.ReadAllText(path)).Select(message => (Path.GetFileName(path), message)));
        }

        return messages;
    }
}
