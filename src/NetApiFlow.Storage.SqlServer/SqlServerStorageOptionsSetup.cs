using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace NetApiFlow.Storage.SqlServer;

internal sealed class SqlServerStorageOptionsSetup(IConfiguration? configuration = null) : IConfigureOptions<SqlServerStorageOptions>
{
    public const string SectionPath = "NetApiFlow:Storage:SqlServer";

    public void Configure(SqlServerStorageOptions options) => configuration?.GetSection(SectionPath).Bind(options);
}
