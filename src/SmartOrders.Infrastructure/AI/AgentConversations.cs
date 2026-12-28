using System.Collections.Concurrent;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using SmartOrders.Application.Abstractions;

namespace SmartOrders.Infrastructure.AI;

/// <summary>
/// Guarda o histórico das conversas em memória e o entrega ao agente a cada nova mensagem.
/// </summary>
/// <remarks>
/// O modelo não lembra de nada entre as chamadas: para ele "lembrar", o histórico precisa ser reenviado sempre.
/// Esta classe é Singleton porque os agentes são Scoped, ou seja, recriados a cada requisição.
/// Se o histórico ficasse dentro do agente, ele se perderia ao final de cada chamada.
/// </remarks>
public sealed class AgentConversations(TimeProvider timeProvider)
{
    // Quantidade de perguntas lembradas, contando a atual. O modelo tem um limite de texto por chamada
    // (janela de contexto), então as perguntas mais antigas são descartadas.
    public const int MaxTurns = 6;

    // Conversas sem uso por esse tempo são apagadas, para a memória não crescer sem parar.
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);

    // A chave inclui o provedor porque a sessão de um não serve para outro (ex.: ollama e anthropic).
    // É um ConcurrentDictionary porque várias requisições podem acessá-lo ao mesmo tempo.
    private readonly ConcurrentDictionary<(string Provider, string Id), Conversation> _conversations = new();

    /// <summary>
    /// Envia a mensagem ao agente, continuando a conversa informada ou começando uma nova.
    /// </summary>
    /// <param name="conversationId">
    /// Id devolvido na resposta anterior. Se for nulo, desconhecido ou expirado, uma nova conversa é criada
    /// e a resposta traz o novo id.
    /// </param>
    public async Task<AgentReply> AskAsync(
        AIAgent agent, string provider, string message, string? conversationId, CancellationToken ct,
        AgentRunOptions? options = null)
    {
        RemoveIdleConversations();

        // 1. Localiza a conversa ou cria uma nova. A AgentSession é o objeto do framework que guarda o histórico:
        //    perguntas, respostas, chamadas de ferramentas e seus resultados.
        if (conversationId is null || !_conversations.TryGetValue((provider, conversationId), out var conversation))
        {
            conversationId = Guid.NewGuid().ToString("N");
            conversation = new Conversation(await agent.CreateSessionAsync(ct));
        }

        // 2. Processa uma mensagem por vez em cada conversa. Sem isso, duas mensagens simultâneas
        //    poderiam misturar a ordem do histórico. Conversas diferentes não esperam umas pelas outras.
        await conversation.Lock.WaitAsync(ct);
        try
        {
            PrepareHistory(conversation.Session);

            // 3. Ao receber a sessão, o framework envia o histórico junto com a mensagem e, no final,
            //    acrescenta a ela a pergunta e a resposta. É isso que permite entender "o segundo pedido".
            var response = await agent.RunAsync(message, conversation.Session, options, ct);

            // 4. Só guarda a conversa depois que o agente respondeu. Se a primeira chamada falhar, nada fica salvo.
            conversation.LastUsedAt = timeProvider.GetUtcNow();
            _conversations[(provider, conversationId)] = conversation;

            return new AgentReply(response.Text, conversationId);
        }
        finally
        {
            // O finally garante a liberação mesmo em caso de erro; senão, a conversa ficaria travada.
            conversation.Lock.Release();
        }
    }

    // Ajusta o histórico antes de enviá-lo: mantém só as perguntas recentes e remove o raciocínio das respostas antigas.
    private static void PrepareHistory(AgentSession session)
    {
        // Alguns provedores guardam o histórico nos próprios servidores. Nesse caso não há nada para ajustar aqui.
        if (!session.TryGetInMemoryChatHistory(out var history))
            return;

        // Posições das mensagens do usuário: cada uma marca o início de uma pergunta com sua resposta.
        var userMessages = history.Index().Where(x => x.Item.Role == ChatRole.User).Select(x => x.Index).ToList();

        // Corta sempre no início de uma pergunta, para nunca separar a chamada de uma ferramenta do seu
        // resultado, o que causaria erro no modelo. O "- 1" reserva espaço para a pergunta que vai entrar agora.
        var firstMessage = userMessages.Count >= MaxTurns ? userMessages[^(MaxTurns - 1)] : 0;

        session.SetInMemoryChatHistory(history.Skip(firstMessage).Select(WithoutReasoning).ToList());
    }

    // Nos modelos recentes da Anthropic, cada bloco de raciocínio só vale enquanto as mensagens anteriores e a lista
    // de ferramentas não mudam. Como cortamos perguntas antigas e as ferramentas MCP podem sair do ar, enviá-los
    // de novo causaria erro 400. Remover todos é permitido. O raciocínio da pergunta atual não passa por aqui.
    private static ChatMessage WithoutReasoning(ChatMessage message)
    {
        if (!message.Contents.Any(x => x is TextReasoningContent))
            return message;

        return new ChatMessage(message.Role, message.Contents.Where(x => x is not TextReasoningContent).ToList())
        {
            AuthorName = message.AuthorName,
            MessageId = message.MessageId
        };
    }

    // Executado a cada mensagem, o que dispensa um processo separado de limpeza.
    private void RemoveIdleConversations()
    {
        var limit = timeProvider.GetUtcNow() - IdleTimeout;

        foreach (var (key, conversation) in _conversations)
        {
            if (conversation.LastUsedAt < limit)
                _conversations.TryRemove(key, out _);
        }
    }

    // Agrupa o que é preciso saber sobre cada conversa: o histórico, a trava e o último uso.
    private sealed class Conversation(AgentSession session)
    {
        public AgentSession Session { get; } = session;

        // SemaphoreSlim em vez de lock, porque o lock do C# não permite usar await dentro dele.
        public SemaphoreSlim Lock { get; } = new(1, 1);

        public DateTimeOffset LastUsedAt { get; set; }
    }
}
