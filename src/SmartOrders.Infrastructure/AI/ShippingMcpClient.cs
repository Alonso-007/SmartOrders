using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;

namespace SmartOrders.Infrastructure.AI;

/// <summary>
/// Cliente do servidor MCP de entregas: conecta, descobre as ferramentas publicadas e as entrega ao agente.
/// </summary>
/// <remarks>
/// O SmartOrders não conhece a implementação do servidor, só o endereço e o nome das ferramentas liberadas.
/// É Singleton para reaproveitar a conexão e a lista de ferramentas entre as requisições.
/// </remarks>
public sealed class ShippingMcpClient(IConfiguration configuration, ILogger<ShippingMcpClient> logger) : IAsyncDisposable
{
    // Descoberta não é acesso irrestrito (seção 9.6): mesmo que o servidor publique outras ferramentas,
    // como cancelar um envio, o agente só recebe as que estão nesta lista.
    private static readonly HashSet<string> AllowedTools = ["calculate_delivery_estimate"];

    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private McpClient? _client;
    private IReadOnlyList<AITool>? _tools;

    /// <summary>
    /// Devolve as ferramentas liberadas, ou uma lista vazia se o servidor estiver fora do ar.
    /// </summary>
    public async Task<IReadOnlyList<AITool>> GetToolsAsync(CancellationToken ct)
    {
        if (_tools is not null)
            return _tools;

        await _lock.WaitAsync(ct);
        try
        {
            return _tools ??= await DiscoverToolsAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Sem o servidor de entregas, o agente continua respondendo sobre pedidos e políticas.
            // Como nada foi guardado em _tools, a próxima mensagem tenta conectar de novo.
            logger.LogWarning("Servidor MCP de entregas indisponível: {Error}", ex.Message);
            return [];
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IReadOnlyList<AITool>> DiscoverToolsAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ConnectionTimeout);

        if (_client is null)
        {
            var transport = new HttpClientTransport(new HttpClientTransportOptions
            {
                Endpoint = new Uri(configuration["SHIPPING_MCP_URL"] ?? "http://localhost:3001")
            });

            _client = await McpClient.CreateAsync(transport, cancellationToken: timeout.Token);
        }

        // Cada McpClientTool já é uma AITool, então pode ir direto para o agente, como as ferramentas locais.
        var published = await _client.ListToolsAsync(cancellationToken: timeout.Token);

        return SelectAllowed(published);
    }

    public static IReadOnlyList<AITool> SelectAllowed(IEnumerable<AITool> published) =>
        published.Where(x => AllowedTools.Contains(x.Name)).ToList();

    public async ValueTask DisposeAsync()
    {
        if (_client is not null)
            await _client.DisposeAsync();
    }
}
