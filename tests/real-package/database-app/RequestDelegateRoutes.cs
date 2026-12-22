using Microsoft.Data.SqlClient;

public static class RequestDelegateRoutes
{
    public static async Task WaitsAsync(HttpContext context)
    {
        var settings = context.RequestServices.GetRequiredService<DatabaseSettings>();
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync(context.RequestAborted);
        await using var command = new SqlCommand("WAITFOR DELAY '00:00:30'; SELECT 1", connection);
        context.RequestServices.GetRequiredService<CommandGate>().MarkCommandSent();
        await command.ExecuteScalarAsync(context.RequestAborted);
    }

    public static async Task UntilTheCommandIsSentAsync(HttpContext context)
    {
        await context.RequestServices.GetRequiredService<CommandGate>().CommandSent.WaitAsync(TimeSpan.FromSeconds(20));
        await context.Response.WriteAsync("sent");
    }
}
