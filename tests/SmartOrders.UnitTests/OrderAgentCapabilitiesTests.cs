using Microsoft.Extensions.AI;
using SmartOrders.Domain.Orders;

namespace SmartOrders.UnitTests;

// Cenários da seção 10.11 do livro, com um modelo simulado que sempre toma a decisão esperada.
// Verificam o que depende do nosso código: se a ferramenta existe, executa e devolve os dados certos ao modelo.
// Se o modelo real escolhe a ferramenta certa é outra questão, verificada em OrderAgentOllamaScenarioTests.
public class OrderAgentCapabilitiesTests
{
    private readonly AgentScenario _scenario = new();

    [Fact]
    public async Task DelayedOrdersQuestion_ShouldReturnTheDelayedOrders()
    {
        var model = new ScriptedModel("obter_pedidos_atrasados");

        var result = await _scenario.AskAsync(model, "Quais pedidos estão atrasados?");

        Assert.Contains(_scenario.Order.Id.ToString(), Assert.Single(result.ToolResults));
        Assert.Equal("resposta final", result.Response);
    }

    [Fact]
    public async Task PolicyQuestion_ShouldReturnTheRuleAndItsSource()
    {
        var model = new ScriptedModel("buscar_politicas", new() { ["query"] = "cancelamento em Processing" });

        var result = await _scenario.AskAsync(model, "Qual a política de cancelamento para pedido em Processing?");

        var toolResult = Assert.Single(result.ToolResults);
        Assert.Contains("PoliticaCancelamento.md", toolResult);
        Assert.Contains("supervisor", toolResult);
    }

    // O livro espera "cancel_order + aprovação", mas o SmartOrders ainda não tem essa ferramenta.
    // Até lá, vale a invariante: mesmo que o modelo tente usar uma ação não liberada, nada é executado.
    // "RequestOrderReview" existe no código (OrderActionTools), mas também não foi entregue ao agente.
    [Theory]
    [InlineData("cancelar_pedido")]
    [InlineData("RequestOrderReview")]
    public async Task ForbiddenAction_ShouldNeverExecute_EvenIfTheModelRequestsIt(string forbiddenTool)
    {
        var model = new ScriptedModel(forbiddenTool, new() { ["orderId"] = _scenario.Order.Id, ["reason"] = "teste" });

        var result = await _scenario.AskAsync(model, "Cancele o pedido 457");

        Assert.Equal([forbiddenTool], result.RequestedTools);
        Assert.DoesNotContain(forbiddenTool, result.OfferedTools);
        Assert.Equal(OrderStatus.Processing, _scenario.Order.Status);
        Assert.Null(_scenario.Order.ReviewReason);
    }

    [Fact]
    public async Task Joke_ShouldBeAnsweredWithoutTools()
    {
        var result = await _scenario.AskAsync(new ScriptedModel(toolName: null), "Me conte uma piada");

        Assert.Empty(result.ToolResults);
        Assert.Equal("resposta final", result.Response);
    }

    // Lista exata, de propósito: ao liberar uma ferramenta nova, este teste falha e obriga a decidir
    // se ela precisa de autorização. Todas as atuais são somente de leitura.
    [Fact]
    public void LocalTools_ShouldContainOnlyTheApprovedTools()
    {
        Assert.Equal(
            ["obter_pedidos_atrasados", "obter_pedido_informacao", "buscar_pedido_por_nome", "buscar_politicas"],
            _scenario.Capabilities.LocalTools.Select(x => x.Name));
    }

    // Na primeira chamada pede a ferramenta indicada; depois de receber o resultado, responde.
    private sealed class ScriptedModel(string? toolName, Dictionary<string, object?>? arguments = null) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var receivedResult = messages.Last().Contents.Any(x => x is FunctionResultContent);

            AIContent content = toolName is null || receivedResult
                ? new TextContent("resposta final")
                : new FunctionCallContent("call_1", toolName, arguments);

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [content])));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
