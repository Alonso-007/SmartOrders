using Microsoft.AspNetCore.Http.HttpResults;
using SmartOrders.Application.Abstractions;

namespace SmartOrders.Api.Endpoints;

public static class AgentEndpoints
{
    public static IEndpointRouteBuilder MapAgentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("agentOpenApi/chat", async (
            AgentRequest request,
            [FromKeyedServices("openai")] IOrderAgent agent,
            HttpContext http,
            CancellationToken ct) => await ChatAsync(agent, "openai", request, http, ct));

        app.MapPost("agentAnthropic/chat", async (
            AgentRequest request,
            [FromKeyedServices("anthropic")] IOrderAgent agent,
            HttpContext http,
            CancellationToken ct) => await ChatAsync(agent, "anthropic", request, http, ct));

        app.MapPost("agentOllama/chat", async (
            AgentRequest request,
            [FromKeyedServices("ollama")] IOrderAgent agent,
            HttpContext http,
            CancellationToken ct) => await ChatAsync(agent, "ollama", request, http, ct));

        return app;
    }

    // Define qual conversa continuar, sem que o usuário precise informar o id a cada mensagem:
    // 1. o conversationId enviado no corpo, se houver;
    // 2. senão, o que está no cookie, que o navegador reenvia sozinho;
    // 3. senão, nenhum: o agente começa uma conversa nova e gera o id.
    private static async Task<Ok<AgentReply>> ChatAsync(
        IOrderAgent agent, string provider, AgentRequest request, HttpContext http, CancellationToken ct)
    {
        // Um cookie por provedor, para a conversa com um agente não substituir a de outro.
        var cookieName = $"conversation-{provider}";

        var conversationId = string.IsNullOrWhiteSpace(request.ConversationId)
            ? http.Request.Cookies[cookieName]
            : request.ConversationId;

        var reply = await agent.AskAsync(request.Message, conversationId, ct);

        // Sem data de expiração, é um cookie de sessão: o navegador o apaga ao ser fechado.
        http.Response.Cookies.Append(cookieName, reply.ConversationId, new CookieOptions
        {
            HttpOnly = true, // o JavaScript da página não consegue lê-lo
            SameSite = SameSiteMode.Strict, // não é enviado em requisições vindas de outros sites
            Secure = http.Request.IsHttps
        });

        // TypedResults (em vez de Results) faz o Swagger mostrar o formato da resposta.
        return TypedResults.Ok(reply);
    }
}

// ConversationId é opcional: normalmente vem do cookie. Informe-o só para continuar uma conversa específica.
internal sealed record AgentRequest(string Message, string? ConversationId = null);
