using Microsoft.Extensions.AI;
using SmartOrders.Application.Abstractions;

namespace SmartOrders.Infrastructure.Knowledge;

public sealed class InMemoryKnowledgeSearchService(
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    IReadOnlyList<KnowledgeChunk> documents,
    float minimumScore) : IKnowledgeSearchService
{
    private readonly SemaphoreSlim _indexLock = new(1, 1);
    private IReadOnlyList<KnowledgeChunk>? _index;

    public async Task<IReadOnlyList<KnowledgeResult>> SearchAsync(string query, int limit, CancellationToken ct)
    {
        var index = await GetIndexAsync(ct);
        var queryVector = await embeddings.GenerateVectorAsync(query, cancellationToken: ct);

        return index
            .Select(x => new KnowledgeResult(
                $"{x.Source}, seção \"{x.Section}\", atualizado em {x.UpdatedAt}",
                x.Text,
                CosineSimilarity(queryVector.Span, x.Vector)))
            .Where(x => x.Score >= minimumScore)
            .OrderByDescending(x => x.Score)
            .Take(limit)
            .ToList();
    }

    // Built on the first search and then reused. If it fails (e.g. Ollama is off), the next search tries again.
    private async Task<IReadOnlyList<KnowledgeChunk>> GetIndexAsync(CancellationToken ct)
    {
        if (_index is not null)
            return _index;

        await _indexLock.WaitAsync(ct);
        try
        {
            if (_index is null)
            {
                var vectors = await embeddings.GenerateAsync(documents.Select(x => x.Text), cancellationToken: ct);
                _index = documents.Zip(vectors, (chunk, e) => chunk with { Vector = e.Vector.ToArray() }).ToList();
            }

            return _index;
        }
        finally
        {
            _indexLock.Release();
        }
    }

    public static float CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        float dot = 0;
        float normA = 0;
        float normB = 0;

        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        if (normA == 0 || normB == 0)
            return 0;

        return dot / (MathF.Sqrt(normA) * MathF.Sqrt(normB));
    }
}
