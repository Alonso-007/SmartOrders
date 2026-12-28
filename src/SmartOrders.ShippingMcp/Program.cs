using ModelContextProtocol.AspNetCore;

// Servidor MCP de entregas (capítulo 9). Representa um sistema externo, por isso é um projeto separado
// e não referencia nenhum outro projeto do SmartOrders: a única ligação entre eles é o protocolo MCP.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);

builder.Services
    .AddMcpServer()
    // Stateless: o servidor não guarda sessão entre as chamadas. Por isso pode ser reiniciado
    // ou ter várias cópias atrás de um balanceador sem afetar os clientes.
    .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    // Publica todas as classes marcadas com [McpServerToolType].
    .WithToolsFromAssembly();

var app = builder.Build();

app.MapMcp();

// O endereço (Urls) e os hosts aceitos (AllowedHosts) estão no appsettings.json.
// AllowedHosts não usa "*" para evitar DNS rebinding, em que um site malicioso acessa serviços locais.
app.Run();
