namespace SmartOrders.Application.Abstractions;

public interface IOrderAgent
{
    /// <summary>Envia uma mensagem ao agente e devolve a resposta.</summary>
    /// <param name="conversationId">
    /// Id recebido na resposta anterior, para continuar a conversa, ou nulo para começar uma nova.
    /// </param>
    Task<AgentReply> AskAsync(string message, string? conversationId, CancellationToken ct);
}

// O ConversationId volta em toda resposta, para o cliente enviá-lo na próxima mensagem.
public sealed record AgentReply(
    string Response,
    string ConversationId
);
