using System.ClientModel;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Chat;
using SmartOrders.Application.Abstractions;

namespace SmartOrders.Infrastructure.AI;

public sealed class OrderAgentOllama : IOrderAgent
{

    private readonly AIAgent _agent;
    private readonly OrderAgentCapabilities _capabilities;

    public OrderAgentOllama(IConfiguration configuration, OrderAgentCapabilities capabilities)
    {
        var endpoint = configuration["OLLAMA_ENDPOINT"] ?? throw new InvalidOperationException("OLLAMA_ENDPOINT not configured");

        var model = configuration["OLLAMA_MODEL"] ?? throw new InvalidOperationException("OLLAMA_MODEL not configured");

        _capabilities = capabilities;

        // Ollama exposes an OpenAI-compatible API. It ignores the key, but the client requires one.
        var client = new OpenAIClient(
            new ApiKeyCredential("ollama"),
            new OpenAIClientOptions { Endpoint = new Uri(endpoint) });

        _agent = client.GetChatClient(model)
                    .AsAIAgent(
                        name: OrderAgentCapabilities.AgentName,
                        instructions: OrderAgentCapabilities.Instructions,
                        tools: capabilities.LocalTools);
    }


    public Task<AgentReply> AskAsync(string message, string? conversationId, CancellationToken ct) =>
        _capabilities.AskAsync(_agent, "ollama", message, conversationId, ct);
}
