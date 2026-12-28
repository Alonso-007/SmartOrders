using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace SmartOrders.ShippingMcp;

[McpServerToolType]
public sealed class ShippingTools(TimeProvider timeProvider)
{
    // O nome publicado vem do método, em snake_case: calculate_delivery_estimate.
    // Os [Description] são enviados ao cliente na descoberta, e é por eles que o modelo entende a ferramenta.
    [McpServerTool(ReadOnly = true)]
    [Description("Calcula a data estimada de entrega para um CEP de destino e uma prioridade de envio.")]
    public DeliveryEstimate CalculateDeliveryEstimate(
        [Description("CEP de destino, com 8 dígitos. Exemplo: 01001-000.")] string postalCode,
        [Description("Prioridade do envio: standard (padrão) ou express (expressa).")] string priority)
    {
        // A mensagem da McpException chega ao modelo, que pode corrigir o valor e tentar de novo.
        if (postalCode.Count(char.IsAsciiDigit) != 8)
            throw new McpException("CEP inválido. Informe 8 dígitos.");

        // Lógica fictícia, como no livro. Em uma aplicação real, aqui seria consultado o serviço de logística.
        var (normalizedPriority, days) = priority.Trim().ToLowerInvariant() switch
        {
            "express" or "expressa" => ("express", 2),
            "standard" or "padrão" or "padrao" => ("standard", 5),
            _ => throw new McpException("Prioridade inválida. Use standard ou express.")
        };

        var estimatedDate = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime.AddDays(days));

        return new DeliveryEstimate(estimatedDate, normalizedPriority);
    }
}

public sealed record DeliveryEstimate(DateOnly EstimatedDate, string Priority);
