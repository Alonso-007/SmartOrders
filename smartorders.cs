#!/usr/bin/env dotnet
#:property PublishAot=false

// Sobe e encerra as aplicações do SmartOrders em Windows, Linux e macOS. Só precisa do SDK do .NET 10.
//
//   dotnet run smartorders.cs start   compila e sobe: servidor MCP, API e MCP Inspector
//   dotnet run smartorders.cs stop    encerra tudo a partir de outro terminal
//
// Diferente do smartorders.sh, o start mantém o terminal ocupado: Ctrl+C encerra tudo.
// Os logs ficam na pasta .run/

using System.ComponentModel;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

const int McpPort = 3001;
const int InspectorPort = 6274;
const int ApiPort = 5229;
const int OllamaPort = 11434;

// Pasta deste arquivo, para funcionar a partir de qualquer lugar.
var root = (string)AppContext.GetData("EntryPointFileDirectoryPath")!;
var runDir = Path.Combine(root, ".run");
var processFile = Path.Combine(runDir, "processes.txt");

Console.OutputEncoding = Encoding.UTF8;

switch (args)
{
    case ["start"]:
        return await StartAsync();
    case ["stop"]:
        Stop();
        return 0;
    default:
        Console.WriteLine("Uso: dotnet run smartorders.cs {start|stop}");
        return 1;
}

async Task<int> StartAsync()
{
    foreach (var port in new[] { McpPort, InspectorPort, ApiPort })
    {
        if (!PortInUse(port))
            continue;

        Console.WriteLine($"A porta {port} já está em uso. Encerre o SmartOrders (stop) ou o programa que a está usando.");
        return 1;
    }

    Directory.CreateDirectory(runDir);

    // Só o seu usuário acessa a pasta, porque o log do Inspector contém o token de acesso.
    if (!OperatingSystem.IsWindows())
        File.SetUnixFileMode(runDir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

    File.Delete(processFile);

    // Ctrl+C, encerramento do processo ou fechamento do terminal: em vez de sair na hora, encerra as aplicações antes.
    using var cancellation = new CancellationTokenSource();
    void OnSignal(PosixSignalContext context)
    {
        context.Cancel = true;
        cancellation.Cancel();
    }
    using var sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnSignal);
    using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal);
    using var sighup = PosixSignalRegistration.Create(PosixSignal.SIGHUP, OnSignal);
    var ct = cancellation.Token;

    var started = new List<App>();
    try
    {
        Console.WriteLine("Compilando...");
        var build = Launch("build", "dotnet", "build", "SmartOrders.slnx");
        started.Add(build);
        await build.Process.WaitForExitAsync(ct);
        if (build.Process.ExitCode != 0)
        {
            foreach (var line in ReadLog("build").Where(x => x.Contains("error")).Distinct())
                Console.WriteLine(line);
            Console.WriteLine("A compilação falhou. Detalhes em .run/build.log");
            return 1;
        }
        started.Remove(build);

        Console.WriteLine("Iniciando...");

        // O MCP e a API são essenciais: se um deles falhar, encerra tudo.
        // A espera é longa porque a primeira execução pode demorar, principalmente no Windows.
        var mcp = Launch("mcp", "dotnet", "run", "--project", "src/SmartOrders.ShippingMcp");
        started.Add(mcp);
        if (!await WaitForPortAsync(mcp, McpPort, 120, ct))
            return 1;

        var api = Launch("api", "dotnet", "run", "--project", "src/SmartOrders.Api");
        started.Add(api);
        if (!await WaitForPortAsync(api, ApiPort, 120, ct))
            return 1;

        // O Inspector é só uma tela de apoio: se falhar, o restante continua. A primeira execução baixa o pacote.
        string? inspectorUrl = null;
        if (FindNpx() is not { } npx)
        {
            Console.WriteLine("  [aviso] inspector não iniciado: instale o Node.js para usá-lo");
        }
        else
        {
            var inspector = Launch("inspector", npx, "-y", "@modelcontextprotocol/inspector",
                "--transport", "http", "--server-url", $"http://localhost:{McpPort}");
            started.Add(inspector);

            if (await WaitForPortAsync(inspector, InspectorPort, 90, ct))
                inspectorUrl = await FindInspectorUrlAsync(ct);
            else
                Kill(inspector.Process);
        }

        if (!PortInUse(OllamaPort))
            Console.WriteLine($"  [aviso] Ollama não encontrado na porta {OllamaPort}: o /agentOllama/chat não vai responder");

        Console.WriteLine();
        Console.WriteLine($"API (Swagger):  http://localhost:{ApiPort}/swagger/index.html");
        Console.WriteLine($"Servidor MCP:   http://localhost:{McpPort}");
        if (inspectorUrl is not null)
            Console.WriteLine($"MCP Inspector:  {inspectorUrl}");
        Console.WriteLine();
        Console.WriteLine("Logs em .run/   Para encerrar: Ctrl+C");

        // Espera até o Ctrl+C, o stop ou uma das aplicações essenciais encerrar sozinha.
        await Task.WhenAny(mcp.Process.WaitForExitAsync(ct), api.Process.WaitForExitAsync(ct));
        return 0;
    }
    catch (OperationCanceledException)
    {
        return 0;
    }
    finally
    {
        Console.WriteLine();
        Console.WriteLine("Encerrando...");
        // Ordem inversa: primeiro quem usa o servidor MCP, depois o próprio servidor.
        foreach (var app in Enumerable.Reverse(started))
            Kill(app.Process);
        File.Delete(processFile);
        Console.WriteLine("Pronto.");
    }
}

void Stop()
{
    var stopped = false;

    if (File.Exists(processFile))
    {
        foreach (var line in File.ReadAllLines(processFile).Reverse())
        {
            if (line.Split(' ') is not [var name, var id, var ticks])
                continue;

            try
            {
                using var process = Process.GetProcessById(int.Parse(id));

                // O sistema reaproveita os números dos processos. A hora de início confirma que é o mesmo.
                var difference = process.StartTime.ToUniversalTime() - new DateTime(long.Parse(ticks), DateTimeKind.Utc);
                if (difference.Duration() > TimeSpan.FromSeconds(5))
                    continue;

                Kill(process);
                Console.WriteLine($"  [ok] {name} encerrado");
                stopped = true;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
            {
                // O processo já não existe ou pertence a outro usuário.
            }
        }

        File.Delete(processFile);
    }

    Console.WriteLine(stopped ? "Pronto." : "Nada para encerrar.");
}

App Launch(string name, string command, params string[] arguments)
{
    var info = new ProcessStartInfo(command, arguments)
    {
        WorkingDirectory = root,
        UseShellExecute = false,
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };
    info.Environment["MCP_AUTO_OPEN_ENABLED"] = "false"; // o Inspector não abre o navegador sozinho

    var log = TextWriter.Synchronized(new StreamWriter(
        new FileStream(LogPath(name), FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true });

    var process = new Process { StartInfo = info };
    process.OutputDataReceived += (_, e) => log.WriteLine(e.Data);
    process.ErrorDataReceived += (_, e) => log.WriteLine(e.Data);
    process.Start();
    process.StandardInput.Close();
    process.BeginOutputReadLine();
    process.BeginErrorReadLine();

    // Guardado para o stop, que é executado em outro terminal.
    if (name != "build")
        File.AppendAllText(processFile, $"{name} {process.Id} {process.StartTime.ToUniversalTime().Ticks}\n");

    return new App(name, process);
}

async Task<bool> WaitForPortAsync(App app, int port, int seconds, CancellationToken ct)
{
    var elapsed = Stopwatch.StartNew();
    while (elapsed.Elapsed.TotalSeconds < seconds && !app.Process.HasExited)
    {
        if (PortInUse(port))
        {
            Console.WriteLine($"  [ok] {app.Name}");
            return true;
        }

        await Task.Delay(500, ct);
    }

    Console.WriteLine($"  [erro] {app.Name} não iniciou. Últimas linhas de .run/{app.Name}.log:");
    foreach (var line in ReadLog(app.Name).TakeLast(10))
        Console.WriteLine($"      {line}");
    return false;
}

// O endereço com o token pode aparecer no log logo depois de a porta abrir.
async Task<string?> FindInspectorUrlAsync(CancellationToken ct)
{
    for (var i = 0; i < 10; i++)
    {
        var match = Regex.Match(string.Join('\n', ReadLog("inspector")), @"http://\S+MCP_INSPECTOR_API_TOKEN=\S+");
        if (match.Success)
            return match.Value;

        await Task.Delay(500, ct);
    }

    return null;
}

string LogPath(string name) => Path.Combine(runDir, $"{name}.log");

// FileShare.ReadWrite permite ler o log enquanto a aplicação ainda escreve nele.
string[] ReadLog(string name)
{
    using var reader = new StreamReader(new FileStream(LogPath(name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
    return reader.ReadToEnd().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
}

static bool PortInUse(int port) =>
    IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x => x.Port == port);

// No Windows, o npx é um arquivo .cmd, que precisa ser informado com a extensão.
static string? FindNpx() =>
    (Environment.GetEnvironmentVariable("PATH") ?? "")
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .Select(x => Path.Combine(x.Trim('"'), OperatingSystem.IsWindows() ? "npx.cmd" : "npx"))
        .FirstOrDefault(File.Exists);

// Encerra também os processos filhos, já que "dotnet run" e "npx" iniciam outro processo para a aplicação em si.
static void Kill(Process process)
{
    try
    {
        process.Kill(entireProcessTree: true);
        process.WaitForExit(10_000);
    }
    catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
    {
        // Já tinha encerrado.
    }
}

internal sealed record App(string Name, Process Process);
