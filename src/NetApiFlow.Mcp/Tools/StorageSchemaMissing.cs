using ModelContextProtocol;

namespace NetApiFlow.Mcp.Tools;

internal static class StorageSchemaMissing
{
    public static async ValueTask<T> ReadAsync<T>(Func<ValueTask<T>> read)
    {
        try
        {
            return await read();
        }
        catch (Exception exception) when (exception.Data.Contains(TraceStoreSchemaMissingException.DataKey))
        {
            throw new McpException(exception.Message, exception);
        }
    }
}
