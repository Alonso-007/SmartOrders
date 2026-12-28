using System.ComponentModel;
using SmartOrders.Application.Abstractions;
using SmartOrders.Application.Orders;

namespace SmartOrders.Infrastructure.AI;

public static class Permissions
{
    public const string ReadOrders = "orders:read";
    public const string ReviewOrders = "orders:review";
    public const string CancelOrders = "orders:cancel";
}

public sealed class SecureOrderActionTools(OrderCommandService commandService, ICurrentUser currentUser)
{
    [Description("Solicita revisão manual de um pedido.")]
    public async Task<ToolCommandResult> RequestOrderReview(Guid orderId, string reason, CancellationToken ct)
    {
        if (!currentUser.HasPermission(Permissions.ReviewOrders))
        {
            return new (false, "proibido", "O usuário atual não pode solicitar a revisão do pedido.");
        }

        await commandService.RequestReviewAsync(orderId, reason, ct);

        return new (true, "revisao_solicitada", "Revisão solicitada.");
    }
}

public sealed record ToolCommandResult(
    bool Success,
    string Code,
    string Message
);
