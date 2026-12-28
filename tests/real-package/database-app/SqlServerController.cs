using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using NetApiFlow;

[ApiController]
[Route("db/sqlserver")]
public sealed class SqlServerController(DatabaseSettings settings, CommandGate commandGate) : ControllerBase
{
    [HttpGet("several-commands")]
    public async Task<IActionResult> SeveralCommands()
    {
        var seen = new List<CurrentActivityEntry> { CurrentActivityEntry.Snapshot("before") };
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        foreach (var table in new[] { "users", "orders", "users" })
        {
            await using var command = new SqlCommand($"SELECT count(*) FROM dbo.{table}", connection);
            await command.ExecuteScalarAsync();
            seen.Add(CurrentActivityEntry.Snapshot(table));
        }

        using (Flow.Step("Service", "Work", ComponentType.Service))
        {
        }

        return Ok(seen);
    }

    [HttpGet("waits")]
    public async Task<IActionResult> Waits(CancellationToken requestAborted)
    {
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync(requestAborted);
        await using var command = new SqlCommand("WAITFOR DELAY '00:00:30'; SELECT 1", connection);
        commandGate.MarkCommandSent();
        return Ok(await command.ExecuteScalarAsync(requestAborted));
    }

    [HttpGet("waits-until-the-command-is-sent")]
    public async Task<IActionResult> WaitsUntilTheCommandIsSent()
    {
        await commandGate.CommandSent.WaitAsync(TimeSpan.FromSeconds(20));
        return Ok();
    }

    [HttpGet("saves")]
    public async Task<IActionResult> Saves([FromServices] SlowOrdersDbContext orders, CancellationToken requestAborted)
    {
        orders.Orders.Add(new SlowOrder { Total = 1 });
        return Ok(await orders.SaveChangesAsync(requestAborted));
    }

    [HttpGet("saves-until-the-command-is-sent")]
    public async Task<IActionResult> SavesUntilTheCommandIsSent()
    {
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync(patience.Token);
        while (true)
        {
            await using var command = new SqlCommand(
                "SELECT count(*) FROM sys.dm_exec_requests AS r JOIN sys.dm_exec_sessions AS s ON s.session_id = r.session_id WHERE s.is_user_process = 1 AND r.wait_type = 'WAITFOR' AND r.database_id = DB_ID()",
                connection);
            if ((int)(await command.ExecuteScalarAsync(patience.Token))! > 0)
            {
                return Ok();
            }

            await Task.Delay(50, patience.Token);
        }
    }

    [HttpGet("fails/{id:int}")]
    public async Task<IActionResult> Fails(int id)
    {
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand("SELECT count(*) FROM dbo.users", connection);
        await command.ExecuteScalarAsync();
        throw new InvalidOperationException("The command above ran, and then the request failed on purpose.");
    }
}
