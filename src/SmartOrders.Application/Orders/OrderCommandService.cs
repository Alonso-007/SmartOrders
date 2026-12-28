using SmartOrders.Domain.Orders;

namespace SmartOrders.Application.Orders;

public sealed class OrderCommandService(IOderRepository repository)
{
    public async Task RequestReviewAsync(Guid orderId, string reason, CancellationToken ct)
    {
        var order = await repository.GetByIdAsync(orderId, ct) ?? throw new KeyNotFoundException("Order not found.");

        order.RequestReview(reason);
        await repository.SaveChangesAsync(ct);
    }
}
