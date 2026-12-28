using Microsoft.Extensions.AI;
using SmartOrders.Infrastructure.Knowledge;

namespace SmartOrders.UnitTests;

public class KnowledgeSearchTests
{
    private const string Policy = """
        # Política de Cancelamento
        Atualizado em: 2026-08-10

        ## Pedidos criados
        Podem ser cancelados.

        ## Pedidos enviados
        Use a devolução.
        """;

    [Fact]
    public void Parse_ShouldCreateOneChunkPerSection_WithSourceMetadata()
    {
        var chunks = PolicyDocumentReader.Parse("Politica.md", Policy);

        Assert.Equal(["Pedidos criados", "Pedidos enviados"], chunks.Select(x => x.Section));
        Assert.All(chunks, x => Assert.Equal("2026-08-10", x.UpdatedAt));
        Assert.Equal("Política de Cancelamento - Pedidos criados\nPodem ser cancelados.", chunks[0].Text);
    }

    [Fact]
    public void List_ShouldGroupSectionsByDocument()
    {
        var chunks = PolicyDocumentReader.Parse("A.md", Policy).Concat(PolicyDocumentReader.Parse("B.md", Policy)).ToList();

        var documents = new PolicyCatalog(chunks).List();

        Assert.Equal(["A.md", "B.md"], documents.Select(x => x.Source));
        Assert.Equal("Política de Cancelamento", documents[0].Title);
        Assert.Equal("2026-08-10", documents[0].UpdatedAt);
        Assert.Equal(["Podem ser cancelados.", "Use a devolução."], documents[0].Sections.Select(x => x.Text));
    }

    [Theory]
    [InlineData(new float[] { 1, 0 }, new float[] { 2, 0 }, 1f)]
    [InlineData(new float[] { 1, 0 }, new float[] { 0, 1 }, 0f)]
    [InlineData(new float[] { 0, 0 }, new float[] { 1, 1 }, 0f)]
    public void CosineSimilarity_ShouldCompareDirections(float[] a, float[] b, float expected)
    {
        Assert.Equal(expected, InMemoryKnowledgeSearchService.CosineSimilarity(a, b), precision: 5);
    }

    [Fact]
    public async Task SearchAsync_ShouldReturnOnlyRelevantChunks_AndIndexOnce()
    {
        var embeddings = new FakeEmbeddingGenerator();
        var service = new InMemoryKnowledgeSearchService(embeddings, PolicyDocumentReader.Parse("Politica.md", Policy), 0.5f);

        var results = await service.SearchAsync("enviados", 4, CancellationToken.None);
        await service.SearchAsync("enviados", 4, CancellationToken.None);

        var result = Assert.Single(results);
        Assert.Contains("Pedidos enviados", result.Text);
        Assert.Contains("Politica.md", result.Source);
        Assert.Equal(3, embeddings.Calls); // 1 for the index + 1 for each search
    }

    // Texts about "enviados" point in one direction and all others in another.
    private sealed class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        public int Calls { get; private set; }

        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(
                values.Select(x => new Embedding<float>(x.Contains("enviados") ? new float[] { 1, 0 } : new float[] { 0, 1 }))));
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
