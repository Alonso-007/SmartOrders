using System;
using System.ComponentModel;
using SmartOrders.Application.Orders;

namespace SmartOrders.Infrastructure.AI;

public sealed class OrderActionTools(OrderCommandService commandService)
{

    [Description("Solicita a análise manual de um pedido. Utilize quando o usuário solicitar explicitamente uma análise e apresentar um motivo, ou quando o motivo estiver claro a partir da solicitação.")]
    public async Task<RequestReviewResult> RequestOrderReview(
        [Description("O identificador do pedido.")] Guid orderId,
        [Description("O motivo pelo qual o pedido requer análise manual.")] string reason,
        CancellationToken cancellationToken
    )
    {
        await commandService.RequestReviewAsync(orderId, reason, cancellationToken);

        return new RequestReviewResult(true, orderId, "Revisão de pedido solicitada com sucesso.");
    }

}

public sealed record RequestReviewResult(
    bool Success,
    Guid OrderId,
    string Message
);
