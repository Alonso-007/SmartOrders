using System.Text.Json.Nodes;
using SmartOrders.Api.Endpoints;
using SmartOrders.Application.Abstractions;
using SmartOrders.Application.Orders;
using SmartOrders.Domain.Orders;
using SmartOrders.Infrastructure.AI;
using SmartOrders.Infrastructure.Knowledge;
using SmartOrders.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi(options => options.AddSchemaTransformer((schema, context, _) =>
{
    // Exemplo do Swagger sem o conversationId, que é opcional. Senão, ele viria preenchido com "string".
    if (context.JsonTypeInfo.Type == typeof(AgentRequest))
        schema.Examples = [new JsonObject { ["message"] = "Quais pedidos estão atrasados hoje?" }];

    return Task.CompletedTask;
}));

builder.Services.AddScoped<IOderRepository, OderRepository>();
builder.Services.AddScoped<OrderQueryService>();
builder.Services.AddScoped<OrderCommandService>();
builder.Services.AddScoped<OrderReadTools>();
builder.Services.AddKnowledgeSearch();

// Histórico das conversas. É Singleton para existir uma única instância, que sobrevive entre as requisições.
// O TimeProvider fornece a hora atual e pode ser trocado nos testes para simular a passagem do tempo.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AgentConversations>();

// Cliente do servidor MCP de entregas (projeto SmartOrders.ShippingMcp).
builder.Services.AddSingleton<ShippingMcpClient>();

// Instruções, ferramentas e histórico compartilhados pelos três agentes.
builder.Services.AddScoped<OrderAgentCapabilities>();

builder.Services.AddKeyedScoped<IOrderAgent, OrderAgentOpenApi>("openai");
builder.Services.AddKeyedScoped<IOrderAgent, OrderAgentAnthropic>("anthropic");
builder.Services.AddKeyedScoped<IOrderAgent, OrderAgentOllama>("ollama");

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "SmartOrders API v1"));
}

app.UseHttpsRedirection();

app.MapOrderEndpoints();
app.MapAgentEndpoints();
app.MapPolicyEndpoints();

app.Run();
