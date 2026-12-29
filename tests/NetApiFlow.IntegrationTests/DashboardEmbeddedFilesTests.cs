using NetApiFlow.Dashboard.StaticFiles;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class DashboardEmbeddedFilesTests
{
    [Fact]
    public void CreateFileProvider_ForAnAssemblyBuiltWithoutTheAngularClient_SaysTheFolderAndTheTwoCommandsThatBuildIt()
    {
        var exception = Should.Throw<InvalidOperationException>(() => DashboardEmbeddedFiles.CreateFileProvider(typeof(DashboardEmbeddedFilesTests).Assembly));

        exception.Message.ShouldContain("src/NetApiFlow.Dashboard/ClientApp");
        exception.Message.ShouldContain("npm ci");
        exception.Message.ShouldContain("npm run build");
    }
}
