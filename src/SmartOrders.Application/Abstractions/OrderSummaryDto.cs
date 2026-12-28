namespace SmartOrders.Application.Abstractions;

public sealed record OrderSummaryDto(
    Guid id,
    string CustomerName,
    decimal TotalAmount,
    string Status,
    DateTimeOffset ExpectedDeliveryAt,
    bool IsDelayed);