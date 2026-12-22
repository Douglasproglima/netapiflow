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
