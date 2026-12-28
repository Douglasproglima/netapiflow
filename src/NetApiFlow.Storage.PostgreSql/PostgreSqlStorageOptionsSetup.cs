using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace NetApiFlow.Storage.PostgreSql;

internal sealed class PostgreSqlStorageOptionsSetup(IConfiguration? configuration = null) : IConfigureOptions<PostgreSqlStorageOptions>
{
    public const string SectionPath = "NetApiFlow:Storage:PostgreSql";

    public void Configure(PostgreSqlStorageOptions options) => configuration?.GetSection(SectionPath).Bind(options);
}
