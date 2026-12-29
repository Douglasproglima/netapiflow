using System.Reflection;
using Microsoft.Extensions.FileProviders;

namespace NetApiFlow.Dashboard.StaticFiles;

internal static class DashboardEmbeddedFiles
{
    private const string EmbeddedFilesManifest = "Microsoft.Extensions.FileProviders.Embedded.Manifest.xml";

    private const string AngularClientNotBuilt =
        "NetApiFlow.Dashboard was built without its Angular client, so the dashboard has no files to serve. "
        + "Run 'npm ci' and then 'npm run build' in src/NetApiFlow.Dashboard/ClientApp, and build again.";

    public static IFileProvider CreateFileProvider() => CreateFileProvider(typeof(DashboardEmbeddedFiles).Assembly);

    internal static IFileProvider CreateFileProvider(Assembly assembly) =>
        assembly.GetManifestResourceInfo(EmbeddedFilesManifest) is null
            ? throw new InvalidOperationException(AngularClientNotBuilt)
            : new ManifestEmbeddedFileProvider(assembly, "wwwroot");
}
