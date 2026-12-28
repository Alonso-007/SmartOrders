using SmartOrders.Domain.Orders;

namespace SmartOrders.UnitTests;

internal sealed class FakeOrderRepository(params Order[] orders) : IOderRepository
{
    public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(orders.FirstOrDefault(x => x.Id == id));

    public Task<IReadOnlyList<Order>> ListAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Order>>(orders);

    public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;
}
