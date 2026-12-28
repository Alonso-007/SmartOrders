using SmartOrders.Application.Abstractions;

namespace SmartOrders.Infrastructure.Knowledge;

public sealed class PolicyCatalog(IReadOnlyList<KnowledgeChunk> chunks) : IPolicyCatalog
{
    public IReadOnlyList<KnowledgeChunk> Chunks => chunks;

    public IReadOnlyList<PolicyDocumentDto> List() =>
        chunks
            .GroupBy(x => (x.Source, x.Title, x.UpdatedAt))
            .Select(document => new PolicyDocumentDto(
                document.Key.Source,
                document.Key.Title,
                document.Key.UpdatedAt,
                document.Select(x => new PolicySectionDto(x.Section, x.Content)).ToList()))
            .ToList();
}
