using SmartOrders.Application.Orders;

namespace SmartOrders.Api.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/orders/delayed", async (OrderQueryService service, CancellationToken ct) =>
        {
            var result = await service.GetDelayedAsync(DateTimeOffset.UtcNow, ct);
            return Results.Ok(result);
        });

        app.MapPost("/orders/{id:guid}/review", async (
            Guid id,
            RequestReviewRequest request,
            OrderCommandService service,
            CancellationToken ct) =>
        {
            await service.RequestReviewAsync(id, request.Reason, ct);
            return Results.NoContent();
        });

        return app;
    }
}

internal sealed record RequestReviewRequest(string Reason);
