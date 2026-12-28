using System;

namespace SmartOrders.Domain.Orders;

public class Order
{
    private Order() {}

    public Guid Id { get; private set;}

    public string CustomerName {get; private set;} = string.Empty;

    public decimal TotalAmount {get; private set;}

    // CEP de destino, usado para estimar a entrega.
    public string PostalCode {get; private set;} = string.Empty;

    public OrderStatus Status {get; private set;}

    public DateTimeOffset CreatedAt {get; private set;}

    public DateTimeOffset ExpectedDeliveryAt {get; private set;}

    public string? ReviewReason {get; private set;}

    public static Order Create(
        Guid id,
        string customerName,
        decimal totalAmount,
        string postalCode,
        DateTimeOffset createdAt,
        DateTimeOffset expectedDeliveryAt) => new()
    {
        Id = id,
        CustomerName = customerName,
        TotalAmount = totalAmount,
        PostalCode = postalCode,
        Status = OrderStatus.Created,
        CreatedAt = createdAt,
        ExpectedDeliveryAt = expectedDeliveryAt
    };

    public bool IsDelayed(DateTimeOffset now) => Status is not OrderStatus.Delivered and not OrderStatus.Cancelled && ExpectedDeliveryAt < now;

    public void RequestReview(string reason)
    {
        if (Status == OrderStatus.Cancelled)
            throw new DomainException("A cancelled order canno be reviewed");

        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("A cancelled order canno be reviewed");

        Status = OrderStatus.UnderReview;
        ReviewReason = reason.Trim();
    }

}
