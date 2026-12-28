using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SmartOrders.Application.Abstractions;
using SmartOrders.Application.Orders;
using SmartOrders.Domain.Orders;
using SmartOrders.Infrastructure.AI;

namespace SmartOrders.UnitTests;

// Monta o OrderAgentCapabilities com dados falsos e registra o que o agente fez em uma pergunta.
// O modelo é informado por quem testa: simulado (testes de unidade) ou real (testes com o Ollama).
internal sealed class AgentScenario
{
    // Pedido em processamento e com o prazo vencido desde ontem.
    public Order Order { get; } = OrderFixture.CreateProcessing();

    public OrderAgentCapabilities Capabilities { get; }

    public AgentScenario()
    {
        var repository = new FakeOrderRepository(Order);

        // Endereço sem servidor: os cenários usam só as ferramentas locais.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SHIPPING_MCP_URL"] = "http://127.0.0.1:1" })
            .Build();

        Capabilities = new OrderAgentCapabilities(
            new OrderReadTools(new OrderQueryService(repository), repository),
            new KnowledgeTools(new FakeKnowledgeSearch()),
            new ShippingMcpClient(configuration, NullLogger<ShippingMcpClient>.Instance),
            new AgentConversations(TimeProvider.System));
    }

    public async Task<ScenarioResult> AskAsync(IChatClient model, string message)
    {
        var recorder = new RecordingChatClient(model);
        var agent = new ChatClientAgent(
            recorder,
            OrderAgentCapabilities.Instructions,
            OrderAgentCapabilities.AgentName,
            tools: Capabilities.LocalTools);

        var reply = await Capabilities.AskAsync(agent, "test", message, null, CancellationToken.None);

        return new ScenarioResult(reply.Response, recorder.OfferedTools, recorder.RequestedTools, recorder.ToolResults);
    }

    private sealed class FakeKnowledgeSearch : IKnowledgeSearchService
    {
        public Task<IReadOnlyList<KnowledgeResult>> SearchAsync(string query, int limit, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<KnowledgeResult>>(
                [new("PoliticaCancelamento.md", "Pedidos em Processing exigem aprovação de um supervisor.", 0.9f)]);
    }

    // Fica entre o agente e o modelo, anotando as ferramentas oferecidas, pedidas e seus resultados.
    private sealed class RecordingChatClient(IChatClient inner) : DelegatingChatClient(inner)
    {
        public List<string> OfferedTools { get; private set; } = [];
        public List<string> RequestedTools { get; } = [];
        public List<string> ToolResults { get; } = [];

        public override async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var history = messages.ToList();
            OfferedTools = options?.Tools?.Select(x => x.Name).ToList() ?? [];
            ToolResults.AddRange(history[^1].Contents.OfType<FunctionResultContent>().Select(x => $"{x.Result}"));

            var response = await base.GetResponseAsync(history, options, cancellationToken);

            RequestedTools.AddRange(response.Messages.SelectMany(x => x.Contents).OfType<FunctionCallContent>().Select(x => x.Name));
            return response;
        }
    }
}

internal sealed record ScenarioResult(
    string Response,
    IReadOnlyList<string> OfferedTools,
    IReadOnlyList<string> RequestedTools,
    IReadOnlyList<string> ToolResults
);
