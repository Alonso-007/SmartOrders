using System.ComponentModel;
using SmartOrders.Application.Abstractions;

namespace SmartOrders.Infrastructure.AI;

public sealed class KnowledgeTools(IKnowledgeSearchService searchService)
{
    [Description("Pesquisa as políticas internas do SmartOrders. Utilize para perguntas sobre regras de cancelamento, entrega, devolução e reembolso.")]
    public Task<IReadOnlyList<KnowledgeResult>> SearchPolicies(
        [Description("A pergunta do usuário, copiada com as mesmas palavras, sem resumir nem reescrever.")] string query,
        CancellationToken ct)
    {
        return searchService.SearchAsync(query, limit: 4, ct);
    }
}
