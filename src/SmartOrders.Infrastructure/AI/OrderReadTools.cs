using System.ComponentModel;
using SmartOrders.Application.Abstractions;
using SmartOrders.Application.Orders;
using SmartOrders.Domain.Orders;

namespace SmartOrders.Infrastructure.AI;

public sealed class OrderReadTools(OrderQueryService service, IOderRepository repository)
{
    [Description("Retorna os pedidos atualmente em atraso, ordenados pelo maior valor total.")]
    public Task<IReadOnlyList<OrderSummaryDto>> GetDelayedOrders(CancellationToken ct)
    {
        return service.GetDelayedAsync(DateTimeOffset.UtcNow, ct);
    }

    [Description("Obtém os detalhes de um pedido por meio de seu identificador.")]
    public async Task<OrderDetailsDto?> GetOrderDetails(
        [Description("O indentificador do pedido")] Guid orderId,
        CancellationToken ct
    )
    {
        var order = await repository.GetByIdAsync(orderId, ct);

        return order is null ? null : ToDetails(order);
    }

    // O modelo lê o texto dos [Description] para decidir quando usar a ferramenta e o que passar em cada parâmetro.
    // Devolve uma lista porque mais de um pedido pode ter o nome procurado.
    [Description("Busca pedidos pelo nome e retorna seus detalhes. Utilize quando o usuário citar o nome, como 'Pedido A', e não o identificador.")]
    public async Task<IReadOnlyList<OrderDetailsDto>> FindOrdersByName(
        [Description("O nome do pedido, como o usuário escreveu.")] string name,
        CancellationToken ct
    )
    {
        // Todo texto "contém" uma string vazia, então sem esta verificação todos os pedidos seriam devolvidos.
        if (string.IsNullOrWhiteSpace(name))
            return [];

        var orders = await repository.ListAsync(ct);

        return orders
            .Where(x => x.CustomerName.Contains(name.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(ToDetails)
            .ToList();
    }

    // Conversão usada pelas duas buscas: por id e por nome.
    private static OrderDetailsDto ToDetails(Order order) =>
        new(
            order.Id,
            order.CustomerName,
            order.TotalAmount,
            order.PostalCode,
            order.Status.ToString(),
            order.CreatedAt,
            order.ExpectedDeliveryAt,
            order.ReviewReason
        );
}
