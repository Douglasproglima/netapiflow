using Microsoft.AspNetCore.Mvc;

public interface IOrderService
{
    OrderView Find(int id);
}

public sealed class OrderService : IOrderService
{
    public OrderView Find(int id) => new(id, $"Order {id}");
}

public sealed record OrderView(int Id, string Name);

[ApiController]
[Route("orders")]
public sealed class OrdersController(IOrderService orders) : ControllerBase
{
    [HttpGet("{id:int}")]
    public OrderView Get(int id) => orders.Find(id);
}
