using SmartOrders.Domain.Orders;

namespace SmartOrders.Infrastructure.Persistence;

public class OderRepository : IOderRepository
{
    // Simulates a database. Static so the data survives across requests, whatever the DI lifetime.
    private static readonly List<Order> Orders = Seed();

    public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Orders.FirstOrDefault(x => x.Id == id));

    public Task<IReadOnlyList<Order>> ListAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Order>>(Orders.ToList());

    // Queries return the same instances held in the list, so changes are already stored.
    public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;

    private static List<Order> Seed()
    {
        var now = DateTimeOffset.UtcNow;

        return
        [
            Order.Create(Guid.Parse("00000000-0000-0000-0000-00000000000a"), "Pedido A", 1200m, "01001-000", now.AddDays(-10), now.AddDays(-2)),
            Order.Create(Guid.Parse("00000000-0000-0000-0000-00000000000b"), "Pedido B", 8900m, "20040-002", now.AddDays(-15), now.AddDays(-5)),
            Order.Create(Guid.Parse("00000000-0000-0000-0000-00000000000c"), "Pedido C", 450m, "30130-010", now.AddDays(-1), now.AddDays(5))
        ];
    }
}
