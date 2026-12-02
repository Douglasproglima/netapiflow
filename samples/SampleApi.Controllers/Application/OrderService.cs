using Microsoft.Extensions.DependencyInjection;
using SampleApi.Controllers.Data;

namespace SampleApi.Controllers.Application;

public sealed class OrderService(IOrderRepository repository, IServiceScopeFactory scopeFactory, IHttpClientFactory httpClientFactory) : IOrderService
{
    public Task<Order?> GetAsync(int id, CancellationToken cancellationToken) =>
        repository.FindAsync(id, cancellationToken);

    public async Task<Order> GetWithBusinessRuleAsync(int id, CancellationToken cancellationToken)
    {
        var order = await repository.FindAsync(id, cancellationToken)
            ?? throw new InvalidOperationException($"Order {id} does not exist.");

        if (order.Status != "Pending")
        {
            throw new InvalidOperationException($"Order {id} is not Pending (current status: {order.Status}).");
        }

        return order;
    }

    public async Task<Order?> GetSlowlyAsync(int id, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(300), cancellationToken);
        return await repository.FindAsync(id, cancellationToken);
    }

    public async Task<IReadOnlyList<Order>> GetManyInParallelAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken)
    {
        // EF Core's DbContext isn't thread-safe; each parallel branch needs its own DI scope
        // (and therefore its own DbContext) to query concurrently without throwing.
        var tasks = ids.Select(async id =>
        {
            using var scope = scopeFactory.CreateScope();
            var scopedRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            return await scopedRepository.FindAsync(id, cancellationToken);
        });
        var results = await Task.WhenAll(tasks);
        return [.. results.Where(o => o is not null).Select(o => o!)];
    }

    public Task<IReadOnlyList<Order>> GetManySequentiallyAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken) =>
        repository.FindManyAsync(ids, cancellationToken);

    public async Task<string> GetSummaryAsync(int id, bool fromCache, CancellationToken cancellationToken)
    {
        if (fromCache)
        {
            return $"Order {id}: summary served from the cache.";
        }

        var order = await repository.FindAsync(id, cancellationToken)
            ?? throw new InvalidOperationException($"Order {id} does not exist.");
        return $"Order {id}: {order.CustomerName}, {order.Status}.";
    }

    public async Task<string> ExportAsync(int id, int holdMilliseconds, CancellationToken cancellationToken)
    {
        await Task.Delay(holdMilliseconds, cancellationToken);
        var order = await repository.FindAsync(id, cancellationToken)
            ?? throw new InvalidOperationException($"Order {id} does not exist.");
        return $"{order.Id};{order.CustomerName};{order.Amount}";
    }

    public async Task<string> GetShippingStatusAsync(int id, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/zen");
        request.Headers.UserAgent.ParseAdd("NetApiFlow-Sample");
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}
