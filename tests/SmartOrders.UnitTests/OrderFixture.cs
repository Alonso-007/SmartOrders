using SmartOrders.Domain.Orders;

namespace SmartOrders.UnitTests;

internal static class OrderFixture
{
    public static Order CreateProcessing()
    {
        // Order has a private constructor and private setters, so it is built via reflection.
        var order = (Order)Activator.CreateInstance(typeof(Order), nonPublic: true)!;

        Set(order, nameof(Order.Id), Guid.NewGuid());
        Set(order, nameof(Order.CustomerName), "Test Customer");
        Set(order, nameof(Order.TotalAmount), 100m);
        Set(order, nameof(Order.Status), OrderStatus.Processing);
        Set(order, nameof(Order.CreatedAt), DateTimeOffset.UtcNow.AddDays(-5));
        Set(order, nameof(Order.ExpectedDeliveryAt), DateTimeOffset.UtcNow.AddDays(-1));

        return order;
    }

    private static void Set(Order order, string propertyName, object value) =>
        typeof(Order).GetProperty(propertyName)!.SetValue(order, value);
}
