using System.Reflection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace NetApiFlow.Versioning;

internal sealed record CoreVersions(string? Core, string? Satellite);

internal sealed partial class CoreVersionCheck(ILogger<CoreVersionCheck> logger, CoreVersions? versions = null) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var (core, satellite) = versions ?? ReadTheVersionsOfTheLoadedAssemblies();
        if (core is not null && satellite is not null && !string.Equals(core, satellite, StringComparison.Ordinal))
        {
            Log.CoreVersionDiffers(logger, PackageName(), satellite, core, TheNewerOf(core, satellite));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static string TheNewerOf(string first, string second) =>
        CompareVersions(first, second) >= 0 ? first : second;

    private static int CompareVersions(string first, string second)
    {
        var (firstNumbers, firstPreRelease) = SplitPreRelease(first);
        var (secondNumbers, secondPreRelease) = SplitPreRelease(second);
        if (!Version.TryParse(firstNumbers, out var firstVersion) || !Version.TryParse(secondNumbers, out var secondVersion))
        {
            return string.CompareOrdinal(first, second);
        }

        var byNumbers = firstVersion.CompareTo(secondVersion);
        return byNumbers != 0 ? byNumbers : ComparePreReleases(firstPreRelease, secondPreRelease);
    }

    private static (string Numbers, string? PreRelease) SplitPreRelease(string version)
    {
        var separator = version.IndexOf('-', StringComparison.Ordinal);
        return separator < 0 ? (version, null) : (version[..separator], version[(separator + 1)..]);
    }

    private static int ComparePreReleases(string? first, string? second)
    {
        if (first is null || second is null)
        {
            return first is null ? (second is null ? 0 : 1) : -1;
        }

        var firstParts = first.Split('.');
        var secondParts = second.Split('.');
        for (var index = 0; index < Math.Min(firstParts.Length, secondParts.Length); index++)
        {
            var comparison = ComparePreReleasePart(firstParts[index], secondParts[index]);
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return firstParts.Length.CompareTo(secondParts.Length);
    }

    private static int ComparePreReleasePart(string first, string second)
    {
        var firstIsNumber = long.TryParse(first, out var firstNumber);
        var secondIsNumber = long.TryParse(second, out var secondNumber);
        if (firstIsNumber && secondIsNumber)
        {
            return firstNumber.CompareTo(secondNumber);
        }

        if (firstIsNumber != secondIsNumber)
        {
            return firstIsNumber ? -1 : 1;
        }

        return string.CompareOrdinal(first, second);
    }

    private static string PackageName() => typeof(CoreVersionCheck).Assembly.GetName().Name ?? nameof(CoreVersionCheck);

    private static CoreVersions ReadTheVersionsOfTheLoadedAssemblies()
    {
        try
        {
            return new CoreVersions(
                VersionWithoutTheCommit(typeof(NetApiFlowOptions).Assembly),
                VersionWithoutTheCommit(typeof(CoreVersionCheck).Assembly));
        }
        catch (Exception)
        {
            return new CoreVersions(null, null);
        }
    }

    private static string? VersionWithoutTheCommit(Assembly assembly)
    {
        var informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var commitSeparator = informationalVersion?.IndexOf('+') ?? -1;
        return commitSeparator < 0 ? informationalVersion : informationalVersion![..commitSeparator];
    }

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 1432906631,
            EventName = "CoreVersionDiffers",
            Level = LogLevel.Warning,
            Message = "{Package} {PackageVersion} needs NetApiFlow {PackageVersion}, but NetApiFlow {CoreVersion} is loaded. The NetApiFlow packages are released together and must have the same version. Update every NetApiFlow package of the app to {NewestVersion} (run \"dotnet list package\" to see them).")]
        public static partial void CoreVersionDiffers(ILogger logger, string package, string packageVersion, string coreVersion, string newestVersion);
    }
}
