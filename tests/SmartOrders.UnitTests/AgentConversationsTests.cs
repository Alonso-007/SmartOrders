using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using SmartOrders.Infrastructure.AI;

namespace SmartOrders.UnitTests;

// Testa o histórico com um modelo falso, que registra as mensagens recebidas. Assim não é preciso ter o Ollama rodando.
public class AgentConversationsTests
{
    private readonly FakeClock _clock = new();
    private readonly FakeChatClient _model = new();
    private readonly AgentConversations _conversations;

    public AgentConversationsTests() => _conversations = new AgentConversations(_clock);

    [Fact]
    public async Task AskAsync_ShouldSendPreviousMessages_WhenConversationContinues()
    {
        var first = await Ask("primeira", null);
        var second = await Ask("segunda", first.ConversationId);

        Assert.Equal(first.ConversationId, second.ConversationId);
        Assert.Equal(["primeira", "ok", "segunda"], _model.LastMessages);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("desconhecido")]
    public async Task AskAsync_ShouldStartNewConversation_WhenIdIsMissingOrUnknown(string? id)
    {
        var first = await Ask("primeira", null);
        var second = await Ask("segunda", id);

        Assert.NotEqual(first.ConversationId, second.ConversationId);
        Assert.NotEqual(id, second.ConversationId);
        Assert.Equal(["segunda"], _model.LastMessages);
    }

    [Fact]
    public async Task AskAsync_ShouldNotShareConversationsBetweenProviders()
    {
        var first = await Ask("primeira", null, "ollama");
        await Ask("segunda", first.ConversationId, "anthropic");

        Assert.Equal(["segunda"], _model.LastMessages);
    }

    [Fact]
    public async Task AskAsync_ShouldForgetIdleConversations()
    {
        var first = await Ask("primeira", null);
        _clock.Now += AgentConversations.IdleTimeout + TimeSpan.FromMinutes(1);
        await Ask("segunda", first.ConversationId);

        Assert.Equal(["segunda"], _model.LastMessages);
    }

    [Fact]
    public async Task AskAsync_ShouldKeepOnlyTheLastTurns()
    {
        string? id = null;
        for (var i = 1; i <= AgentConversations.MaxTurns + 3; i++)
            id = (await Ask($"pergunta {i}", id)).ConversationId;

        var questions = _model.LastMessages.Where(x => x.StartsWith("pergunta")).ToList();

        Assert.Equal(AgentConversations.MaxTurns, questions.Count);
        Assert.Equal("pergunta 4", _model.LastMessages[0]);
    }

    [Fact]
    public async Task AskAsync_ShouldRemoveReasoningOfPreviousAnswers()
    {
        var first = await Ask("primeira", null);
        await Ask("segunda", first.ConversationId);

        Assert.Equal(["primeira", "ok", "segunda"], _model.LastMessages);
        Assert.False(_model.ReceivedReasoning);
    }

    // Cria um agente novo a cada pergunta, como acontece em cada requisição à API.
    private Task<SmartOrders.Application.Abstractions.AgentReply> Ask(string message, string? id, string provider = "ollama") =>
        _conversations.AskAsync(new ChatClientAgent(_model), provider, message, id, CancellationToken.None);

    // Relógio falso: permite "avançar" 30 minutos sem esperar de verdade.
    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeChatClient : IChatClient
    {
        public List<string> LastMessages { get; private set; } = [];

        public bool ReceivedReasoning { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            LastMessages = messages.Select(x => x.Text).ToList();
            ReceivedReasoning = messages.SelectMany(x => x.Contents).Any(x => x is TextReasoningContent);
            return Task.FromResult(new ChatResponse(new ChatMessage(
                ChatRole.Assistant, [new TextReasoningContent("pensando"), new TextContent("ok")])));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
