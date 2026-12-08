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
        var obsoletes = AllObsoleteMessagesInSrc();

        obsoletes.ShouldNotBeEmpty();
        obsoletes
            .Where(obsolete => !NamesTheReplacement().IsMatch(obsolete.Message) || !NamesTheVersionItLeaves().IsMatch(obsolete.Message))
            .Select(obsolete => $"{obsolete.FileName}: {obsolete.Message}")
            .ShouldBeEmpty(
                "Each [Obsolete] needs a message that says what to use instead (\"Use X.\") and the version that removes the member "
                + "(\"... in 0.8.0.\"). A message without a string, or built from a constant, cannot be checked and fails here too.");
    }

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

            foreach (Match attribute in ObsoleteAttribute().Matches(File.ReadAllText(path)))
            {
                messages.Add((Path.GetFileName(path), attribute.Groups["message"].Value.Trim('"')));
            }
        }

        return messages;
    }
}
