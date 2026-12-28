namespace SmartOrders.Domain.Orders;

public enum OrderStatus
{
    Created,
    Processing,
    Shipped,
    Delivered,
    Cancelled,
    UnderReview
}
