using Microsoft.AspNetCore.Mvc;
using SampleApi.Controllers.Application;

namespace SampleApi.Controllers.Controllers;

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(IOrderService orderService) : ControllerBase
{
    /// <summary>Success scenario: fetches an existing order.</summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
    {
        var order = await orderService.GetAsync(id, cancellationToken);
        return order is null ? NotFound() : Ok(order);
    }

    /// <summary>Business-error scenario: fails mid-flow when the order is not Pending.</summary>
    [HttpGet("{id:int}/confirm")]
    public async Task<IActionResult> Confirm(int id, CancellationToken cancellationToken)
    {
        var order = await orderService.GetWithBusinessRuleAsync(id, cancellationToken);
        return Ok(order);
    }

    /// <summary>Slow scenario: takes longer than the configured SlowThreshold.</summary>
    [HttpGet("{id:int}/slow")]
    public async Task<IActionResult> GetSlowly(int id, CancellationToken cancellationToken)
    {
        var order = await orderService.GetSlowlyAsync(id, cancellationToken);
        return order is null ? NotFound() : Ok(order);
    }

    /// <summary>Parallel scenario: fetches several orders concurrently via <see cref="Task.WhenAll"/>.</summary>
    [HttpGet("parallel")]
    public async Task<IActionResult> GetParallel([FromQuery] int[] ids, CancellationToken cancellationToken)
    {
        var orders = await orderService.GetManyInParallelAsync(ids, cancellationToken);
        return Ok(orders);
    }

    /// <summary>Sequential scenario: demonstrates the N+1 anti-pattern by querying each order one by one in the same request.</summary>
    [HttpGet("sequential")]
    public async Task<IActionResult> GetSequential([FromQuery] int[] ids, CancellationToken cancellationToken)
    {
        var orders = await orderService.GetManySequentiallyAsync(ids, cancellationToken);
        return Ok(orders);
    }

    /// <summary>Early-return scenario: with <c>cached=true</c> the summary comes back before the repository is asked.</summary>
    [HttpGet("{id:int}/summary")]
    public async Task<IActionResult> GetSummary(int id, [FromQuery] bool cached, CancellationToken cancellationToken)
    {
        var summary = await orderService.GetSummaryAsync(id, cached, cancellationToken);
        return Ok(summary);
    }

    /// <summary>Abort scenario: with <c>holdMs</c> the export waits, so a client that gives up cancels the step.</summary>
    [HttpGet("{id:int}/export")]
    public async Task<IActionResult> Export(int id, [FromQuery] int holdMs, CancellationToken cancellationToken)
    {
        var export = await orderService.ExportAsync(id, holdMs, cancellationToken);
        return Ok(export);
    }

    /// <summary>External call scenario: calls an outbound HTTP service, observed via <c>ExternalSources.HttpClient</c>.</summary>
    [HttpGet("{id:int}/shipping-status")]
    public async Task<IActionResult> GetShippingStatus(int id, CancellationToken cancellationToken)
    {
        var status = await orderService.GetShippingStatusAsync(id, cancellationToken);
        return Ok(status);
    }
}
