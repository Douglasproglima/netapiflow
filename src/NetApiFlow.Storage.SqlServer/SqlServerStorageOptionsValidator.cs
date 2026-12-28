using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace NetApiFlow.Storage.SqlServer;

internal sealed partial class SqlServerStorageOptionsValidator : IValidateOptions<SqlServerStorageOptions>
{
    public ValidateOptionsResult Validate(string? name, SqlServerStorageOptions options) =>
        options.TablePrefix is { } prefix && ValidPrefix().IsMatch(prefix)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"NetApiFlow.Storage.SqlServer: TablePrefix must start with a letter or an underscore and use only letters, digits and underscores (was '{options.TablePrefix}').");

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex ValidPrefix();
}
