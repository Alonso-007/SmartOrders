using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using SmartOrders.Application.Abstractions;

namespace SmartOrders.Infrastructure.AI;

/// <summary>
/// Reúne o que é igual em todos os agentes: instruções, ferramentas locais, ferramentas MCP e histórico.
/// </summary>
/// <remarks>
/// Cada agente (Ollama, OpenAI e Anthropic) só precisa saber como se conectar ao seu provedor.
/// Uma ferramenta ou instrução adicionada aqui passa a valer para todos.
/// </remarks>
public sealed class OrderAgentCapabilities(
    OrderReadTools orderReadTools,
    KnowledgeTools knowledgeTools,
    ShippingMcpClient shippingMcp,
    AgentConversations conversations)
{
    public const string AgentName = "SmartOrdersAgent";

    public const string Instructions = """
        Você é o assistente operacional do SmartOrders.
        Seja conciso e transparente quanto às suas limitações.
        Nunca invente dados sobre pedidos atuais.
        Caso não disponha de uma ferramenta capaz de obter uma informação,
        explique que, no momento, não tem acesso a esse dado.
        Nunca invente o identificador de um pedido: use um que já apareceu na conversa
        ou busque o pedido pelo nome.
        Para estimar uma entrega, use o CEP que consta nas informações do pedido.
        Uma estimativa não altera o pedido.
        Para perguntas sobre regras ou políticas, consulte as políticas internas,
        responda somente com base nos trechos encontrados e cite o documento de origem.
        Se nenhum trecho responder à pergunta, diga que não encontrou essa regra.
        """;

    public IList<AITool> LocalTools { get; } =
    [
        AIFunctionFactory.Create(
            orderReadTools.GetDelayedOrders,
            name: "obter_pedidos_atrasados"
        ),
        AIFunctionFactory.Create(
            orderReadTools.GetOrderDetails,
            name: "obter_pedido_informacao"
        ),
        // Permite perguntas como "Me fale mais sobre o Pedido A", em que o usuário não informa o id.
        AIFunctionFactory.Create(
            orderReadTools.FindOrdersByName,
            name: "buscar_pedido_por_nome"
        ),
        AIFunctionFactory.Create(
            knowledgeTools.SearchPolicies,
            name: "buscar_politicas"
        )
    ];

    // O histórico fica em AgentConversations, porque os agentes são recriados a cada requisição.
    // O nome do provedor separa as conversas de cada agente.
    public async Task<AgentReply> AskAsync(
        AIAgent agent, string provider, string message, string? conversationId, CancellationToken ct)
    {
        // As ferramentas MCP são descobertas em tempo de execução e se somam às ferramentas locais do agente.
        var mcpTools = await shippingMcp.GetToolsAsync(ct);
        var options = new ChatClientAgentRunOptions(new ChatOptions { Tools = [.. mcpTools] });

        return await conversations.AskAsync(agent, provider, message, conversationId, ct, options);
    }
}
