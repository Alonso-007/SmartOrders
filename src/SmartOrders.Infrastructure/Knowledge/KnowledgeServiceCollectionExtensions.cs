using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenAI;
using SmartOrders.Application.Abstractions;
using SmartOrders.Infrastructure.AI;

namespace SmartOrders.Infrastructure.Knowledge;

public static class KnowledgeServiceCollectionExtensions
{
    // Tuned for nomic-embed-text with the current policies. Review it when changing the model or the documents.
    private const float MinimumScore = 0.62f;

    public static IServiceCollection AddKnowledgeSearch(this IServiceCollection services)
    {
        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(provider =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var endpoint = configuration["OLLAMA_ENDPOINT"] ?? throw new InvalidOperationException("OLLAMA_ENDPOINT not configured");
            var model = configuration["OLLAMA_EMBEDDING_MODEL"] ?? "nomic-embed-text";

            var client = new OpenAIClient(
                new ApiKeyCredential("ollama"),
                new OpenAIClientOptions { Endpoint = new Uri(endpoint) });

            return client.GetEmbeddingClient(model).AsIEmbeddingGenerator();
        });

        // The policies are read once, at the first use, and shared by the search and the /policies endpoint.
        services.AddSingleton(_ => new PolicyCatalog(
            PolicyDocumentReader.ReadDirectory(Path.Combine(AppContext.BaseDirectory, "Knowledge"))));
        services.AddSingleton<IPolicyCatalog>(provider => provider.GetRequiredService<PolicyCatalog>());

        // Singleton: the index is kept in memory and shared by all requests.
        services.AddSingleton<IKnowledgeSearchService>(provider => new InMemoryKnowledgeSearchService(
            provider.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>(),
            provider.GetRequiredService<PolicyCatalog>().Chunks,
            MinimumScore));

        services.AddScoped<KnowledgeTools>();

        return services;
    }
}
