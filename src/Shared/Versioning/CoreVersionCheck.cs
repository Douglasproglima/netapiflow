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
            Log.CoreVersionDiffers(logger, PackageName(), satellite, core);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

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
            Message = "{Package} {PackageVersion} needs NetApiFlow {PackageVersion}, but NetApiFlow {CoreVersion} is loaded. The NetApiFlow packages are released together and must have the same version. Update every NetApiFlow package of the app to {PackageVersion} (run \"dotnet list package\" to see them).")]
        public static partial void CoreVersionDiffers(ILogger logger, string package, string packageVersion, string coreVersion);
    }
}
