using SmartOrders.Application.Abstractions;
using SmartOrders.Domain.Orders;

namespace SmartOrders.Application.Orders;

public sealed class OrderQueryService(IOderRepository repository)
{
    public async Task<IReadOnlyList<OrderSummaryDto>> GetDelayedAsync(DateTimeOffset now, CancellationToken ct)
    {
        var orders = await repository.ListAsync(ct);

        return orders
                .Where(x => x.IsDelayed(now))
                .OrderByDescending(x => x.TotalAmount)
                .Select(x => new OrderSummaryDto(
                    x.Id,
                    x.CustomerName,
                    x.TotalAmount,
                    x.Status.ToString(),
                    x.ExpectedDeliveryAt,
                    true))
                .ToList();
    }
}
