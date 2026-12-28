namespace SmartOrders.Application.Abstractions;

public interface IKnowledgeSearchService
{
    Task<IReadOnlyList<KnowledgeResult>> SearchAsync(
        string query,
        int limit,
        CancellationToken ct
    );
}

public sealed record KnowledgeResult(
    string Source,
    string Text,
    float Score
);