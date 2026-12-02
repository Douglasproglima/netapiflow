using ModelContextProtocol;

namespace NetApiFlow.Mcp.Tools;

internal static class StorageSchemaMissing
{
    private const string DataKey = "netapiflow.schema-missing";

    public static async ValueTask<T> ReadAsync<T>(Func<ValueTask<T>> read)
    {
        try
        {
            return await read();
        }
        catch (Exception exception) when (exception.Data.Contains(DataKey))
        {
            throw new McpException(exception.Message, exception);
        }
    }
}
