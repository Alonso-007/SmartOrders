using Anthropic;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using SmartOrders.Application.Abstractions;

namespace SmartOrders.Infrastructure.AI;

public sealed class OrderAgentAnthropic : IOrderAgent
{

    private readonly AIAgent _agent;
    private readonly OrderAgentCapabilities _capabilities;

    public OrderAgentAnthropic(IConfiguration configuration, OrderAgentCapabilities capabilities)
    {
        var apiKey = configuration["ANTHROPIC_API_KEY"] ?? throw new InvalidOperationException("ANTHROPIC_API_KEY not configured");

        var model = configuration["ANTHROPIC_MODEL"] ?? throw new InvalidOperationException("ANTHROPIC_MODEL not configured");

        _capabilities = capabilities;

        var client = new AnthropicClient { ApiKey = apiKey };

        _agent = client.AsAIAgent(
                        model: model,
                        name: OrderAgentCapabilities.AgentName,
                        instructions: OrderAgentCapabilities.Instructions,
                        tools: capabilities.LocalTools,
                        // The limit also covers the model's thinking tokens; the default (4096) can cut answers short.
                        defaultMaxTokens: 16000);
    }


    public Task<AgentReply> AskAsync(string message, string? conversationId, CancellationToken ct) =>
        _capabilities.AskAsync(_agent, "anthropic", message, conversationId, ct);
}
