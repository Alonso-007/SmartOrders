#!/usr/bin/env bash
#
# Sobe e encerra as aplicações do SmartOrders.
#
#   ./smartorders.sh start   compila e sobe: servidor MCP, API e MCP Inspector
#   ./smartorders.sh stop    encerra o que foi iniciado por este script
#
# Os logs e os números dos processos ficam na pasta .run/

set -uo pipefail

# Permite executar o script a partir de qualquer pasta.
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
RUN_DIR="$ROOT/.run"

MCP_PORT=3001
INSPECTOR_PORT=6274
API_PORT=5229

port_in_use() {
    (exec 3<>"/dev/tcp/127.0.0.1/$1") 2>/dev/null
}

# Confirma que o processo ainda existe e é deste projeto, pois o sistema reaproveita os números (PIDs).
is_running() {
    local pid="$1"
    [[ -n "$pid" && "$(readlink "/proc/$pid/cwd" 2>/dev/null)" == "$ROOT" ]]
}

# Uso: launch <nome> <porta> <segundos de espera> <comando...>
launch() {
    local name="$1" port="$2" timeout="$3"
    shift 3

    # setsid cria um grupo de processos próprio. Assim o stop encerra também os processos filhos,
    # já que "dotnet run" e "npx" iniciam outro processo para a aplicação em si.
    setsid "$@" >"$RUN_DIR/$name.log" 2>&1 </dev/null &
    local pid=$!
    echo "$pid" >"$RUN_DIR/$name.pid"

    for ((i = 0; i < timeout * 2; i++)); do
        if port_in_use "$port"; then
            echo "  [ok] $name"
            return 0
        fi
        kill -0 "$pid" 2>/dev/null || break
        sleep 0.5
    done

    echo "  [erro] $name não iniciou. Últimas linhas de .run/$name.log:"
    tail -n 10 "$RUN_DIR/$name.log" | sed 's/^/      /'
    return 1
}

stop_one() {
    local name="$1" pid_file="$RUN_DIR/$1.pid" pid
    [[ -f "$pid_file" ]] || return 0
    pid="$(<"$pid_file")"

    if is_running "$pid"; then
        # O sinal de menos envia o encerramento ao grupo inteiro, não só ao processo principal.
        kill -TERM -- "-$pid" 2>/dev/null

        for ((i = 0; i < 20; i++)); do
            kill -0 -- "-$pid" 2>/dev/null || break
            sleep 0.5
        done

        # Se não encerrou em 10 segundos, força.
        kill -KILL -- "-$pid" 2>/dev/null
        echo "  [ok] $name encerrado"
    fi

    rm -f "$pid_file"
}

start_apps() {
    cd "$ROOT" || exit 1

    local port
    for port in "$MCP_PORT" "$INSPECTOR_PORT" "$API_PORT"; do
        if port_in_use "$port"; then
            echo "A porta $port já está em uso. Execute '$0 stop' ou encerre o programa que a está usando."
            exit 1
        fi
    done

    # Só o seu usuário acessa a pasta, porque o log do Inspector contém o token de acesso.
    mkdir -p "$RUN_DIR" && chmod 700 "$RUN_DIR"

    echo "Compilando..."
    if ! dotnet build SmartOrders.slnx >"$RUN_DIR/build.log" 2>&1; then
        grep -E 'error' "$RUN_DIR/build.log" | sort -u
        echo "A compilação falhou. Detalhes em .run/build.log"
        exit 1
    fi

    echo "Iniciando..."

    # O MCP e a API são essenciais: se um deles falhar, encerra tudo.
    launch mcp "$MCP_PORT" 30 \
        dotnet run --project src/SmartOrders.ShippingMcp || { stop_apps; exit 1; }

    launch api "$API_PORT" 30 \
        dotnet run --project src/SmartOrders.Api || { stop_apps; exit 1; }

    # O Inspector é só uma tela de apoio: se falhar, o restante continua. A primeira execução baixa o pacote.
    local inspector_url=""
    if ! command -v npx >/dev/null; then
        echo "  [aviso] inspector não iniciado: instale o Node.js para usá-lo"
    elif launch inspector "$INSPECTOR_PORT" 90 \
        env MCP_AUTO_OPEN_ENABLED=false npx -y @modelcontextprotocol/inspector \
        --transport http --server-url "http://localhost:$MCP_PORT"; then
        # O endereço com o token pode aparecer no log logo depois de a porta abrir.
        for ((i = 0; i < 10; i++)); do
            inspector_url="$(grep -oE 'http://[^ ]+MCP_INSPECTOR_API_TOKEN=[^ ]+' "$RUN_DIR/inspector.log" | head -n 1)"
            [[ -n "$inspector_url" ]] && break
            sleep 0.5
        done
    else
        stop_one inspector
    fi

    port_in_use 11434 || echo "  [aviso] Ollama não encontrado na porta 11434: o /agentOllama/chat não vai responder"

    echo
    echo "API (Swagger):  http://localhost:$API_PORT/swagger/index.html"
    echo "Servidor MCP:   http://localhost:$MCP_PORT"
    [[ -n "$inspector_url" ]] && echo "MCP Inspector:  $inspector_url"
    echo
    echo "Logs em .run/   Para encerrar: $0 stop"
}

stop_apps() {
    echo "Encerrando..."
    # Ordem inversa: primeiro quem usa o servidor MCP, depois o próprio servidor.
    stop_one inspector
    stop_one api
    stop_one mcp
    echo "Pronto."
}

case "${1:-}" in
    start) start_apps ;;
    stop) stop_apps ;;
    *)
        echo "Uso: $0 {start|stop}"
        exit 1
        ;;
esac
