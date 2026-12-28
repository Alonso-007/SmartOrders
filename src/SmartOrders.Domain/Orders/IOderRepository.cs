using System;

namespace SmartOrders.Domain.Orders;

public interface IOderRepository
{
    Task<Order?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Order>> ListAsync(CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
