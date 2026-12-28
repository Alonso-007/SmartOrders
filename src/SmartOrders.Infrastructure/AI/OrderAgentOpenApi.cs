using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Responses;
using SmartOrders.Application.Abstractions;

namespace SmartOrders.Infrastructure.AI;

public sealed class OrderAgentOpenApi : IOrderAgent
{

    private readonly AIAgent _agent;
    private readonly OrderAgentCapabilities _capabilities;

    public OrderAgentOpenApi(IConfiguration configuration, OrderAgentCapabilities capabilities)
    {
        var apiKey = configuration["OPEN_API_KEY"] ?? throw new InvalidOperationException("Chave not configured");

        var model = configuration["AI_MODEL"] ?? throw new InvalidOperationException("AI_MODEL not configured");

        _capabilities = capabilities;

        var client = new OpenAIClient(apiKey);

#pragma warning disable OPENAI001 // The Responses API is still marked as experimental in the OpenAI SDK.
        _agent = client.GetResponsesClient()
                    .AsAIAgent(
                        model: model,
                        name: OrderAgentCapabilities.AgentName,
                        instructions: OrderAgentCapabilities.Instructions,
                        tools: capabilities.LocalTools);
#pragma warning restore OPENAI001
    }


    public Task<AgentReply> AskAsync(string message, string? conversationId, CancellationToken ct) =>
        _capabilities.AskAsync(_agent, "openai", message, conversationId, ct);
}
