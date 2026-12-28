namespace SmartOrders.Infrastructure.AI;

public sealed record OrderDetailsDto(
    Guid id,
    string CustomerName,
    decimal TotalAmount,
    string PostalCode,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpectedDeliveryAt,
    string? ReviewReason
);
